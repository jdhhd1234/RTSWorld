using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.View;

namespace RTSWorld.Battle
{
    // 플레이어가 고른 병사와 그들에게 내리는 이동, 공격 명령.
    public sealed class BattleSelection
    {
        private const float SlotSpacing = 2.5f;
        private const int MaxRows = 40;
        private const float EdgeMargin = 15.0f;
        private const float AttackDistance = 50.0f; // 소총 사거리(70m) 안에서 멈춰 쏜다

        private readonly BattleSimulation battle;

        public BattleSelection(BattleSimulation simulation)
        {
            battle = simulation;
        }

        public int CountSelected()
        {
            int count = 0;
            foreach (FighterData fighter in battle.Fighters)
            {
                if (fighter.IsSelected)
                {
                    count++;
                }
            }
            return count;
        }

        public void Clear()
        {
            for (int i = 0; i < battle.Fighters.Length; i++)
            {
                battle.Fighters[i].IsSelected = false;
            }
        }

        // 가장 가까운 병사 하나. 빈 땅을 누르면 모두 해제한다.
        public void PickNearest(Vector3 point, float radius, bool isAdditive)
        {
            if (!isAdditive)
            {
                Clear();
            }
            int nearest = FindNearest(point, radius, false);
            if (nearest >= 0)
            {
                battle.Fighters[nearest].IsSelected = true;
            }
        }

        // 화면에서 상자 안에 보이는 병사를 모두 고른다. origin은 전장 원점의 Godot 좌표다.
        public void PickInRect(Rect2 rect, MapCamera camera, Vector3 origin, bool isAdditive)
        {
            if (!isAdditive)
            {
                Clear();
            }
            for (int i = 0; i < battle.Fighters.Length; i++)
            {
                ref FighterData fighter = ref battle.Fighters[i];
                Vector3 position = origin + new Vector3(fighter.X, 1.0f, fighter.Z);
                if (fighter.IsAlive && !fighter.IsHostile && !camera.IsPositionBehind(position)
                    && rect.HasPoint(camera.UnprojectPosition(position)))
                {
                    fighter.IsSelected = true;
                }
            }
        }

        public int FindNearest(Vector3 point, float radius, bool isHostile)
        {
            int nearest = -1;
            float best = radius * radius;
            for (int i = 0; i < battle.Fighters.Length; i++)
            {
                FighterData fighter = battle.Fighters[i];
                float x = fighter.X - point.X;
                float z = fighter.Z - point.Z;
                if (fighter.IsAlive && fighter.IsHostile == isHostile && x * x + z * z < best)
                {
                    best = x * x + z * z;
                    nearest = i;
                }
            }
            return nearest;
        }

        // 고른 병사를 point로 보낸다. 괴생명체를 가리키면 사거리 안까지만 다가간다. 대형의 중심을 돌려준다.
        public Vector3 Order(Vector3 point, float pickRadius)
        {
            List<int> selected = GetSelected();
            Vector3 centroid = Vector3.Zero;
            foreach (int index in selected)
            {
                centroid += new Vector3(battle.Fighters[index].X, 0.0f, battle.Fighters[index].Z) / selected.Count;
            }
            int target = FindNearest(point, pickRadius, true);
            if (target >= 0)
            {
                Vector3 enemy = new Vector3(battle.Fighters[target].X, 0.0f, battle.Fighters[target].Z);
                point = centroid;
                if (centroid.DistanceTo(enemy) > AttackDistance)
                {
                    point = enemy + (centroid - enemy).Normalized() * AttackDistance;
                }
            }
            Rect2 area = battle.Ground.Frame.Area.Grow(-EdgeMargin);
            point.X = Math.Clamp(point.X, area.Position.X, area.End.X);
            point.Z = Math.Clamp(point.Z, area.Position.Y, area.End.Y);
            SendInFormation(selected, centroid, point);
            return point;
        }

        // 가는 방향에 가로로 줄을 세운다. 왼쪽에 있던 병사가 왼쪽에 서고, 막힌 자리는 건너뛴다.
        private void SendInFormation(List<int> selected, Vector3 centroid, Vector3 point)
        {
            Vector3 forward = point - centroid;
            if (forward.Length() < 0.1f)
            {
                forward = Vector3.Forward;
            }
            forward = forward.Normalized();
            Vector3 right = new Vector3(-forward.Z, 0.0f, forward.X);
            int[] order = selected.ToArray();
            float[] sides = new float[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                sides[i] = battle.Fighters[order[i]].X * right.X + battle.Fighters[order[i]].Z * right.Z;
            }
            Array.Sort(sides, order);

            int columns = (int)Math.Ceiling(Math.Sqrt(order.Length));
            int rows = (order.Length + columns - 1) / Math.Max(columns, 1);
            int next = 0;
            for (int slot = 0; slot < columns * MaxRows && next < order.Length; slot++)
            {
                float lateral = (slot % columns - (columns - 1) * 0.5f) * SlotSpacing;
                float depth = (slot / columns - (rows - 1) * 0.5f) * SlotSpacing;
                Vector3 place = point + right * lateral - forward * depth;
                if (!battle.Ground.Crowd.Call("is_nav_blocked", place).AsBool())
                {
                    battle.OrderMove(order[next], place);
                    next++;
                }
            }
            // 둘레가 모두 막혔으면 남은 병사는 지점으로 곧장 보낸다. 겹친 자리는 AI가 비킨다.
            for (; next < order.Length; next++)
            {
                battle.OrderMove(order[next], point);
            }
        }

        private List<int> GetSelected()
        {
            List<int> selected = new List<int>();
            for (int i = 0; i < battle.Fighters.Length; i++)
            {
                if (battle.Fighters[i].IsSelected)
                {
                    selected.Add(i);
                }
            }
            return selected;
        }
    }
}
