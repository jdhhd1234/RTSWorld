using System;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 죽은 자리에 시체를 눕힌다. 종류마다 정해진 수가 넘으면 가장 오래된 것부터 바뀐다.
    // 부머는 산산조각 나므로 시체가 없다.
    public sealed partial class CorpseView : Node3D
    {
        private const int Capacity = 500;
        private const int CorpseLod = 1;
        private const float BodyMiddle = 0.9f;  // 발에서 몸통 가운데까지
        private const float BodyThickness = 0.26f;

        // FighterKind 순서. 빈 이름은 시체를 남기지 않는다.
        private static readonly string[] Models =
            { "infantry", "engineer", "zombie", "civilian", "", "flybat", "fester" };

        private readonly MultiMesh[] piles = new MultiMesh[Models.Length];
        private readonly int[] next = new int[Models.Length];
        private readonly Random random = new Random(42);

        public void Setup(ModelLibrary library)
        {
            InstanceFactory factory = new InstanceFactory();
            for (int kind = 0; kind < Models.Length; kind++)
            {
                if (Models[kind].Length > 0)
                {
                    piles[kind] = factory.Create(this, library.LoadUnit(Models[kind], CorpseLod), Capacity, false);
                }
            }
        }

        // events: x, z, 방향, 종류, 남아돈 피해
        public void AddDeaths(float[] events)
        {
            for (int i = 0; i + BattleSimulation.DeathFields <= events.Length; i += BattleSimulation.DeathFields)
            {
                int kind = (int)events[i + 3];
                if (piles[kind] != null)
                {
                    Lay(kind, new Vector3(events[i], 0.0f, events[i + 1]), events[i + 2]);
                }
            }
        }

        // 전장 좌표의 원점이 바뀌면 시체를 제자리에 둔다.
        public void Shift(Vector3 offset)
        {
            foreach (MultiMesh pile in piles)
            {
                for (int i = 0; pile != null && i < pile.VisibleInstanceCount; i++)
                {
                    pile.SetInstanceTransform(i, pile.GetInstanceTransform(i).Translated(offset));
                }
            }
        }

        private void Lay(int kind, Vector3 at, float heading)
        {
            float fall = MathF.PI * 0.5f;
            if (random.Next(2) == 0)
            {
                fall = -fall;
            }
            float turn = heading + ((float)random.NextDouble() - 0.5f) * 1.8f;
            Basis basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, fall);
            // 모델 원점은 발밑이므로 몸통 가운데가 죽은 자리에 오게 당긴다.
            Vector3 middle = basis * new Vector3(0.0f, BodyMiddle, 0.0f);
            Vector3 position = new Vector3(at.X - middle.X, BodyThickness, at.Z - middle.Z);
            MultiMesh pile = piles[kind];
            int slot = next[kind];
            next[kind] = (slot + 1) % Capacity;
            pile.VisibleInstanceCount = Math.Max(pile.VisibleInstanceCount, slot + 1);
            pile.SetInstanceTransform(slot, new Transform3D(basis, position));
            pile.SetInstanceCustomData(slot, new Color(0.0f, 0.0f, 0.0f, 0.0f));
        }
    }
}
