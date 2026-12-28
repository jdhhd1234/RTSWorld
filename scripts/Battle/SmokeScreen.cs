using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.Battle
{
    // 병사가 던지는 연막탄. 시야를 가리는 계산은 C++ CrowdSystem이 한다.
    public sealed class SmokeScreen
    {
        public const float Radius = 9.0f;
        public const float Duration = 22.0f;
        public const float FlightTime = 1.3f;

        private const float ThrowRange = 45.0f;
        private const float Reload = 15.0f; // 병사마다

        private readonly List<SmokeData> grenades = new List<SmokeData>();

        public List<SmokeData> Grenades
        {
            get { return grenades; }
        }

        // 지난 프레임에 떨어진 곳
        public List<Vector3> Landed { get; } = new List<Vector3>();

        // 고른 병사 가운데 준비된 가장 가까운 병사가 던진다. 없으면 false
        public bool Throw(FighterData[] fighters, Vector3 at)
        {
            int best = -1;
            float bestDistance = ThrowRange;
            for (int i = 0; i < fighters.Length; i++)
            {
                float distance = new Vector2(at.X - fighters[i].X, at.Z - fighters[i].Z).Length();
                bool isReady = fighters[i].IsSelected && fighters[i].IsAlive && fighters[i].SmokeWait <= 0.0f;
                if (isReady && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            if (best < 0)
            {
                return false;
            }
            fighters[best].SmokeWait = Reload;
            SmokeData grenade = new SmokeData();
            grenade.FromX = fighters[best].X;
            grenade.FromZ = fighters[best].Z;
            grenade.X = at.X;
            grenade.Z = at.Z;
            grenade.FlightLeft = FlightTime;
            grenade.TimeLeft = Duration;
            grenades.Add(grenade);
            return true;
        }

        public void Advance(GodotObject crowd, FighterData[] fighters, float delta)
        {
            Landed.Clear();
            for (int i = 0; i < fighters.Length; i++)
            {
                fighters[i].SmokeWait = Math.Max(0.0f, fighters[i].SmokeWait - delta);
            }
            for (int i = grenades.Count - 1; i >= 0; i--)
            {
                SmokeData grenade = grenades[i];
                if (grenade.FlightLeft > 0.0f)
                {
                    grenade.FlightLeft -= delta;
                    if (grenade.FlightLeft <= 0.0f)
                    {
                        Spread(crowd, grenade);
                        Landed.Add(new Vector3(grenade.X, 0.0f, grenade.Z));
                    }
                }
                else
                {
                    grenade.TimeLeft -= delta;
                }
                grenades[i] = grenade;
                if (grenade.TimeLeft <= 0.0f)
                {
                    grenades.RemoveAt(i);
                }
            }
        }

        // 새 전장으로 옮긴다. 이미 깔린 연막은 새 전장에도 남는다.
        public void Move(BattleFrame from, BattleFrame to, GodotObject crowd)
        {
            for (int i = 0; i < grenades.Count; i++)
            {
                SmokeData grenade = grenades[i];
                grenade.FromX = to.ToFieldX(from.ToWorldX(grenade.FromX));
                grenade.FromZ = to.ToFieldZ(from.ToWorldZ(grenade.FromZ));
                grenade.X = to.ToFieldX(from.ToWorldX(grenade.X));
                grenade.Z = to.ToFieldZ(from.ToWorldZ(grenade.Z));
                grenades[i] = grenade;
                if (grenade.FlightLeft <= 0.0f)
                {
                    Spread(crowd, grenade);
                }
            }
        }

        private void Spread(GodotObject crowd, SmokeData grenade)
        {
            crowd.Call("add_smoke", new Vector3(grenade.X, 0.0f, grenade.Z), Radius, grenade.TimeLeft);
        }
    }
}
