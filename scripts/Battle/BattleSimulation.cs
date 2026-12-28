using System;
using Godot;
using RTSWorld.World;

namespace RTSWorld.Battle
{
    // 전장 하나를 진행한다. 이동과 AI는 C++ CrowdSystem, 건물 붕괴는 RuinSystem이 계산한다.
    public sealed class BattleSimulation
    {
        public const int ShotFields = 6;
        public const int DeathFields = 5;

        private const float StepTime = 0.1f;
        private const float MaxFrameTime = 0.2f; // 한 프레임이 길면 전투를 늦춘다
        private const float WriteInterval = 1.0f;
        private const float SoldierSpeed = 6.0f;
        private const int StateFields = 5;
        private const int BlastFields = 5;
        private const int Seed = 20261227;
        private const float ArrivedDistance = 2.0f;

        private static readonly float[] LodPixels = { 200.0f, 90.0f, 40.0f, 14.0f, 0.0f };
        private static readonly int[] LodCapacities = { 60, 200, 600, 2000, 6000 };

        private readonly BattleRoster roster;
        private readonly float[][] clips;
        private float stepWait;
        private float writeWait;

        public BattleSimulation(UnitData[] units, GodotObject forces, Ruins ruins, float[][] unitClips)
        {
            roster = new BattleRoster(units, forces);
            Ruins = ruins;
            clips = unitClips;
        }

        public BattleGround Ground { get; private set; }

        public Ruins Ruins { get; }

        public VehicleGunner Gunner { get; } = new VehicleGunner();

        public SmokeScreen Smokes { get; } = new SmokeScreen();

        public FighterData[] Fighters
        {
            get { return roster.Fighters; }
        }

        public VehicleData[] Vehicles
        {
            get { return roster.Vehicles; }
        }

        public int KillCount { get; private set; }

        public int LossCount { get; private set; }

        // 전투 단계가 끝날 때마다 부른다. 화면 효과가 그 단계의 결과를 읽는다.
        public event Action Stepped;

        // 새 전장으로 바꾼다. 겹치는 곳의 싸움은 이어진다.
        public void Enter(BattleGround ground)
        {
            BattleFrame previous = null;
            if (Ground != null)
            {
                ReadStates();
                roster.WriteBack(Ground.Frame);
                previous = Ground.Frame;
            }
            Ground = ground;
            Gunner.Clear();
            roster.Enlist(ground.Frame, previous);
            if (previous != null)
            {
                Smokes.Move(previous, ground.Frame, ground.Crowd);
            }
            Ruins.Enter(ground);
            AddFighters(ground.Crowd);
        }

        public void Advance(float delta)
        {
            delta = Math.Min(delta, MaxFrameTime);
            GodotObject crowd = Ground.Crowd;
            Gunner.PlaceBodies(crowd, Vehicles);
            crowd.Call("update", delta);
            Ruins.Advance(Ground, delta);
            Smokes.Advance(crowd, Fighters, delta);
            stepWait += delta;
            while (stepWait >= StepTime)
            {
                stepWait -= StepTime;
                Fight(crowd);
            }
            ReadStates();
            writeWait -= delta;
            if (writeWait <= 0.0f)
            {
                writeWait = WriteInterval;
                roster.WriteBack(Ground.Frame);
            }
        }

        public void OrderMove(int fighter, Vector3 goal)
        {
            Fighters[fighter].HasOrder = true;
            Fighters[fighter].GoalX = goal.X;
            Fighters[fighter].GoalZ = goal.Z;
            Ground.Crowd.Call("set_group_target", fighter, goal);
        }

        private void Fight(GodotObject crowd)
        {
            Gunner.Fire(crowd, Vehicles, StepTime);
            crowd.Call("update_combat", StepTime, true);
            Gunner.TakeDamage(crowd, Vehicles);
            float[] blasts = crowd.Call("get_blast_events").AsFloat32Array();
            for (int i = 0; i + BlastFields <= blasts.Length; i += BlastFields)
            {
                Ruins.Blast(Ground, new Vector3(blasts[i], 0.0f, blasts[i + 1]), blasts[i + 2], blasts[i + 3]);
            }
            Stepped?.Invoke();
        }

        private void AddFighters(GodotObject crowd)
        {
            byte[] kinds = new byte[Fighters.Length];
            float[] values = new float[Fighters.Length * StateFields];
            for (int i = 0; i < Fighters.Length; i++)
            {
                FighterData fighter = Fighters[i];
                kinds[i] = (byte)fighter.Kind;
                values[i * StateFields] = fighter.X;
                values[i * StateFields + 1] = fighter.Z;
                values[i * StateFields + 2] = fighter.Heading;
                values[i * StateFields + 3] = fighter.Health;
                if (!fighter.IsHostile)
                {
                    // 괴생명체는 무언가를 알아챌 때만 움직이므로 걷는 속도가 없다.
                    values[i * StateFields + 4] = SoldierSpeed;
                }
            }
            crowd.Call("configure_lods", LodPixels, LodCapacities);
            for (int kind = 0; kind < clips.Length; kind++)
            {
                if (clips[kind].Length > 0)
                {
                    crowd.Call("set_unit_clips", kind, clips[kind]);
                }
            }
            crowd.Call("set_combat_seed", Seed);
            crowd.Call("add_singles", kinds, values);
            RemoveDead(crowd);
            for (int i = 0; i < Fighters.Length; i++)
            {
                if (Fighters[i].IsAlive && Fighters[i].HasOrder)
                {
                    crowd.Call("set_group_target", i, new Vector3(Fighters[i].GoalX, 0.0f, Fighters[i].GoalZ));
                }
            }
        }

        // 이어지는 조의 죽은 병사는 번호만 지키고 전장에는 세우지 않는다.
        private void RemoveDead(GodotObject crowd)
        {
            for (int i = 0; i < Fighters.Length; i++)
            {
                if (!Fighters[i].IsAlive)
                {
                    crowd.Call("remove_units", i, 1);
                }
            }
        }

        private void ReadStates()
        {
            float[] states = Ground.Crowd.Call("get_unit_states").AsFloat32Array();
            bool[] isPresent = new bool[Fighters.Length];
            for (int i = 0; i < states.Length; i += StateFields)
            {
                int index = (int)states[i];
                ref FighterData fighter = ref Fighters[index];
                isPresent[index] = true;
                fighter.X = states[i + 1];
                fighter.Z = states[i + 2];
                fighter.Heading = states[i + 3];
                fighter.Health = states[i + 4];
                bool isNear = Math.Abs(fighter.GoalX - fighter.X) + Math.Abs(fighter.GoalZ - fighter.Z) < ArrivedDistance;
                fighter.HasOrder = fighter.HasOrder && !isNear;
            }
            for (int i = 0; i < Fighters.Length; i++)
            {
                if (isPresent[i] || !Fighters[i].IsAlive)
                {
                    continue;
                }
                Fighters[i].IsAlive = false;
                Fighters[i].IsSelected = false;
                if (Fighters[i].IsHostile)
                {
                    KillCount++;
                }
                else
                {
                    LossCount++;
                }
            }
        }
    }
}
