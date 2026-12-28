using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 날아가는 연막탄과 그 자리에서 피어오르는 연막.
    public sealed partial class SmokeView : Node3D
    {
        private const int Capacity = 64;
        private const float PuffLife = 6.0f;
        private const float ThrowHeight = 1.6f;
        private const float ArcHeight = 7.0f;

        private static readonly Color ScreenColor = new Color(4.2f, 4.2f, 4.3f, 0.9f);
        private static readonly Color CanisterColor = new Color(0.25f, 0.3f, 0.22f);

        private EffectLayer canisters;
        private VfxPlayer player;

        public void Setup(VfxPlayer vfx)
        {
            player = vfx;
            CylinderMesh can = new CylinderMesh();
            can.TopRadius = 0.12f;
            can.BottomRadius = 0.12f;
            can.Height = 0.4f;
            can.RadialSegments = 8;
            can.Rings = 1;
            can.Material = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Mix);
            canisters = new EffectLayer(this, can, Capacity);
        }

        public void Refresh(List<SmokeData> grenades, List<Vector3> landed)
        {
            canisters.Begin();
            foreach (SmokeData grenade in grenades)
            {
                float flown = 1.0f - Math.Max(0.0f, grenade.FlightLeft) / SmokeScreen.FlightTime;
                Vector3 at = new Vector3(
                    Mathf.Lerp(grenade.FromX, grenade.X, flown),
                    ThrowHeight * (1.0f - flown) + ArcHeight * 4.0f * flown * (1.0f - flown) + 0.15f,
                    Mathf.Lerp(grenade.FromZ, grenade.Z, flown));
                Basis tumble = new Basis(Vector3.Right, flown * 14.0f);
                canisters.Add(new Transform3D(tumble, at), CanisterColor, Colors.Black);
            }
            canisters.End();
            foreach (Vector3 at in landed)
            {
                Spread(at);
            }
        }

        private void Spread(Vector3 at)
        {
            // 터지는 순간 사방으로 퍼져 바로 원을 채운다.
            const int BurstCount = 12;
            for (int i = 0; i < BurstCount; i++)
            {
                float angle = i * MathF.Tau / BurstCount;
                VfxPuff burst = CreatePuff(VfxSheet.CloudDense, at);
                burst.Velocity = new Vector3(MathF.Cos(angle), 0.1f, MathF.Sin(angle)) * SmokeScreen.Radius * 1.2f;
                burst.Drag = 1.8f;
                burst.Spin = i * 0.37f % 1.0f;
                burst.FirstFrame = i * 5;
                player.Add(burst);
            }
            // 마지막 연기가 흩어질 때 연막의 효력도 끝난다.
            float seconds = SmokeScreen.Duration - PuffLife * 0.6f;
            AddEmitter(VfxSheet.CloudDense, at, 0.28f, seconds, SmokeScreen.Radius * 0.75f);
            AddEmitter(VfxSheet.CloudSoft, at, 0.4f, seconds, SmokeScreen.Radius * 0.85f);
            AddEmitter(VfxSheet.WispFaint, at + Vector3.Up * 3.0f, 0.6f, seconds, SmokeScreen.Radius);
            VfxPuff jet = CreatePuff(VfxSheet.DiscSmoke, at);
            jet.Life = seconds;
            jet.StartSize = 6.0f;
            jet.EndSize = 6.0f;
            jet.FadeOut = 3.0f;
            player.Add(jet);
        }

        private void AddEmitter(VfxSheet sheet, Vector3 at, float interval, float seconds, float jitter)
        {
            VfxEmitter emitter = new VfxEmitter();
            emitter.Puff = CreatePuff(sheet, at);
            emitter.Puff.Velocity = new Vector3(0.35f, 0.3f, -0.1f);
            emitter.Interval = interval;
            emitter.TimeLeft = seconds;
            emitter.Jitter = jitter;
            player.AddEmitter(emitter);
        }

        private VfxPuff CreatePuff(VfxSheet sheet, Vector3 at)
        {
            VfxPuff puff = new VfxPuff();
            puff.Sheet = sheet;
            puff.Position = at + Vector3.Up * 1.8f;
            puff.Life = PuffLife;
            puff.StartSize = 3.5f;
            puff.EndSize = 9.5f;
            puff.FrameRate = 12.0f;
            puff.FadeIn = 0.6f;
            puff.FadeOut = 3.0f;
            puff.Color = ScreenColor;
            return puff;
        }
    }
}
