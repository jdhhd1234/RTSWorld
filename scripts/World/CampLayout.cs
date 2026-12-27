using System;
using System.Collections.Generic;

namespace RTSWorld.World
{
    // 소품 배치 하나. 좌표는 배치 중심에서 잰 미터이고 forward는 적 쪽이다.
    public sealed class CampLayout
    {
        private readonly List<int> kinds = new List<int>();
        private readonly List<float> values = new List<float>();

        public int Count
        {
            get { return kinds.Count; }
        }

        public int[] GetKinds()
        {
            return kinds.ToArray();
        }

        // 소품마다 side, forward, 방향(라디안) 세 값
        public float[] GetValues()
        {
            return values.ToArray();
        }

        public void Add(PropKind kind, double side, double forward, double yawDegrees)
        {
            kinds.Add((int)kind);
            values.Add((float)side);
            values.Add((float)forward);
            values.Add((float)(yawDegrees * Math.PI / 180.0));
        }

        // 두 점 사이를 폭이 width인 소품으로 채운다.
        public void AddRow(PropKind kind, double fromSide, double fromForward, double toSide, double toForward, double width)
        {
            double side = toSide - fromSide;
            double forward = toForward - fromForward;
            int count = (int)Math.Round(Math.Sqrt(side * side + forward * forward) / width);
            double yaw = Math.Atan2(-forward, side) * 180.0 / Math.PI;
            for (int i = 0; i < count; i++)
            {
                double weight = (i + 0.5) / count;
                Add(kind, fromSide + side * weight, fromForward + forward * weight, yaw);
            }
        }

        // step개마다 하나씩 빼고 옮긴다. 무너진 캠프를 만들 때 쓴다.
        public void AddDamaged(CampLayout source, int step)
        {
            for (int i = 0; i < source.kinds.Count; i++)
            {
                if (i % step == 0)
                {
                    continue;
                }
                kinds.Add(source.kinds[i]);
                values.Add(source.values[i * 3]);
                values.Add(source.values[i * 3 + 1]);
                // 조금씩 비뚤어지게 놓는다.
                values.Add(source.values[i * 3 + 2] + 0.25f * MathF.Sin(i * 2.7f));
            }
        }
    }
}
