using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 전장의 화면 표시를 묶는다. 이 노드의 위치가 전장 좌표의 원점이다.
    public sealed partial class BattleView : Node3D
    {
        private const int BlastFields = 5;

        private readonly CrowdView crowd = new CrowdView();
        private readonly VehicleView vehicles = new VehicleView();
        private readonly GunfireView gunfire = new GunfireView();
        private readonly BlastView blasts = new BlastView();
        private readonly SmokeView smokes = new SmokeView();
        private readonly VfxPlayer player = new VfxPlayer();
        private readonly CorpseView corpses = new CorpseView();
        private readonly BattleSound sound = new BattleSound();
        private CollapseView collapses;
        private BattleSimulation battle;

        public MarkerView Markers { get; } = new MarkerView();

        public VfxPlayer Effects
        {
            get { return player; }
        }

        public float[][] Clips
        {
            get { return crowd.Clips; }
        }

        public void Setup(ModelLibrary library)
        {
            foreach (Node3D child in new Node3D[] { crowd, vehicles, gunfire, blasts, smokes, player, corpses, sound, Markers })
            {
                AddChild(child);
            }
            crowd.Setup(library);
            vehicles.Setup(library);
            player.Setup();
            gunfire.Setup(player);
            blasts.Setup(player);
            smokes.Setup(player);
            collapses = new CollapseView(player, blasts);
            corpses.Setup(library);
            sound.Setup();
            Markers.Setup();
        }

        public void Connect(BattleSimulation simulation)
        {
            battle = simulation;
            battle.Stepped += ShowStep;
        }

        // 전장 좌표의 원점이 바뀌었다. offset은 옛 좌표에 더하면 새 좌표가 되는 값이다.
        public void ShiftOrigin(Vector3 offset)
        {
            corpses.Shift(offset);
            blasts.Shift(offset);
            player.Shift(offset);
            gunfire.Clear();
        }

        public void Refresh(MapCamera camera, float delta)
        {
            BattleFrame frame = battle.Ground.Frame;
            Position = new Vector3(
                (float)((frame.ToWorldX(0.0f) - camera.FocusX) * frame.MetersPerUnit), 0.0f,
                (float)((frame.ToWorldZ(0.0f) - camera.FocusZ) * frame.MetersPerUnit));
            // GunfireView와 같은 크기 기준을 쓰도록 실제 렌더 해상도를 넘긴다.
            float screenHeight = GetViewport().GetTexture().GetSize().Y;
            crowd.Refresh(battle.Ground.Crowd, camera, screenHeight, Position, delta);
            vehicles.Refresh(battle.Vehicles);
            gunfire.Refresh(delta);
            smokes.Refresh(battle.Smokes.Grenades, battle.Smokes.Landed);
            player.Refresh(-camera.GlobalBasis.Z, delta);
            sound.Refresh(delta);
            Markers.Refresh(battle.Fighters, camera.EyeDistance, delta);
        }

        public void ShowCollapses()
        {
            foreach (int id in battle.Ruins.Collapsed)
            {
                RuinData site = battle.Ruins.Sites[id];
                Vector3 center = battle.Ruins.GetFieldPosition(site, battle.Ground.Frame);
                collapses.Show(center, new Basis(Vector3.Up, site.Heading), site.Bounds);
                sound.Play(SoundKind.Collapse, center);
            }
        }

        private void ShowStep()
        {
            if (!IsVisibleInTree())
            {
                return;
            }
            GodotObject source = battle.Ground.Crowd;
            float[] shots = source.Call("get_shot_events").AsFloat32Array();
            gunfire.AddRifleShots(shots);
            if (shots.Length > 0)
            {
                int first = (int)(GD.Randi() % (shots.Length / BattleSimulation.ShotFields)) * BattleSimulation.ShotFields;
                sound.Play(SoundKind.Rifle, new Vector3(shots[first], 1.0f, shots[first + 1]));
            }
            corpses.AddDeaths(source.Call("get_death_events").AsFloat32Array());
            ShowBoomers(source.Call("get_blast_events").AsFloat32Array());
            ShowVehicles(battle.Gunner);
        }

        // 부머가 아닌 폭발은 쏜 쪽(차량)이 그린다.
        private void ShowBoomers(float[] events)
        {
            for (int i = 0; i + BlastFields <= events.Length; i += BlastFields)
            {
                if (events[i + 4] > 0.5f)
                {
                    Vector3 at = new Vector3(events[i], 0.0f, events[i + 1]);
                    blasts.ExplodeBoomer(at);
                    sound.Play(SoundKind.Blast, at);
                }
            }
        }

        private void ShowVehicles(VehicleGunner gunner)
        {
            for (int i = 0; i < gunner.GunShots.Count; i += 2)
            {
                gunfire.AddShot(gunner.GunShots[i], gunner.GunShots[i + 1], true);
                sound.Play(SoundKind.Autocannon, gunner.GunShots[i]);
            }
            for (int i = 0; i < gunner.CannonShots.Count; i += 2)
            {
                Vector3 muzzle = gunner.CannonShots[i];
                gunfire.AddShot(muzzle, gunner.CannonShots[i + 1], false);
                blasts.Muzzle(muzzle, (gunner.CannonShots[i + 1] - muzzle).Normalized());
                sound.Play(SoundKind.Cannon, muzzle);
            }
            foreach (Vector3 at in gunner.Explosions)
            {
                blasts.Explode(at);
                sound.Play(SoundKind.Blast, at);
            }
            foreach (Vector3 at in gunner.Wrecks)
            {
                blasts.ExplodeVehicle(at);
                sound.Play(SoundKind.Blast, at);
            }
        }
    }
}
