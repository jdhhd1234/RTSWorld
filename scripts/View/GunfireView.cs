using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 사격 기록을 총구 화염, 날아가는 탄, 맞은 곳의 피와 흙먼지(플립북)로 그린다.
    public sealed partial class GunfireView : Node3D
    {
        private const string FlashTexture = "res://assets/vfx/muzzle_flash_sheet.png";
        private const int FlashFrames = 4;
        private const int MaxShots = 384;
        private const float MuzzleHeight = 1.35f;
        private const float MuzzleForward = 1.0f;
        private const float HitHeight = 1.1f;
        private const float MissHeight = 0.05f;
        private const float FlashTime = 0.07f;
        private const float FlashSize = 1.7f;
        private const float TracerLength = 4.0f;
        private const float TracerWidth = 0.06f;
        private const float ImpactTime = 0.45f;

        private static readonly Color FlashColor = new Color(1.0f, 0.72f, 0.32f);
        private static readonly Color TracerColor = new Color(1.0f, 0.66f, 0.2f, 0.9f);
        private static readonly Color BloodColor = new Color(0.5f, 0.04f, 0.02f, 0.9f);
        private static readonly Color DustColor = new Color(3.0f, 2.6f, 2.0f, 1.0f); // 어두운 회색 그림에 곱한다

        private readonly List<ShotEffect> shots = new List<ShotEffect>();
        private readonly Random random = new Random(7);
        private EffectLayer flashes;
        private EffectLayer tracers;
        private EffectLayer impacts;
        private VfxPlayer player;

        public void Setup(VfxPlayer vfx)
        {
            player = vfx;
            StandardMaterial3D flash = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Add);
            flash.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles;
            flash.ParticlesAnimHFrames = 1;
            if (ResourceLoader.Exists(FlashTexture))
            {
                flash.AlbedoTexture = GD.Load<Texture2D>(FlashTexture);
                flash.ParticlesAnimHFrames = FlashFrames;
            }
            flash.ParticlesAnimVFrames = 1;
            flash.ParticlesAnimLoop = false;
            flashes = new EffectLayer(this, CreateQuad(flash), MaxShots);

            // 더하기 혼합은 밝은 땅 위에서 하얗게 날아가므로 일반 혼합으로 칠한다.
            BoxMesh box = new BoxMesh();
            box.Material = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Mix);
            tracers = new EffectLayer(this, box, MaxShots);

            StandardMaterial3D impact = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Mix);
            impact.AlbedoTexture = EffectMaterials.CreateSoftDisc();
            impact.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles;
            impacts = new EffectLayer(this, CreateQuad(impact), MaxShots);
        }

        // events: 쏜 x, z, 맞은 x, z, 명중 여부, 표적 높이
        public void AddRifleShots(float[] events)
        {
            for (int i = 0; i + BattleSimulation.ShotFields <= events.Length; i += BattleSimulation.ShotFields)
            {
                Vector3 from = new Vector3(events[i], MuzzleHeight, events[i + 1]);
                Vector3 to = new Vector3(events[i + 2], MuzzleHeight, events[i + 3]);
                Vector3 start = from + (to - from).Normalized() * MuzzleForward;
                bool isHit = events[i + 4] > 0.5f;
                to.Y = events[i + 5] + MissHeight;
                if (isHit)
                {
                    to.Y = events[i + 5] + HitHeight;
                }
                AddShot(start, to, isHit);
            }
        }

        public void AddShot(Vector3 start, Vector3 end, bool isHit)
        {
            if (shots.Count >= MaxShots)
            {
                shots.RemoveAt(0);
            }
            ShotEffect shot = new ShotEffect();
            shot.Start = start;
            shot.End = end;
            shot.IsHit = isHit;
            shot.TravelTime = start.DistanceTo(end) / VehicleGunner.ShellSpeed;
            shot.FlashFrame = random.Next(FlashFrames);
            shot.Spin = (float)random.NextDouble() * MathF.Tau;
            shots.Add(shot);
            if (!isHit)
            {
                AddDust(end, shot.TravelTime);
            }
        }

        // 빗나간 탄이 땅에서 튀기는 흙먼지. delay초 뒤 탄이 닿을 때 나온다.
        private void AddDust(Vector3 at, float delay)
        {
            VfxPuff dust = new VfxPuff();
            dust.Sheet = VfxSheet.WispFaint;
            dust.Position = at + Vector3.Up * 0.5f;
            dust.Velocity = Vector3.Up * 1.2f;
            dust.Drag = 1.5f;
            dust.Age = -delay;
            dust.Life = 1.1f;
            dust.StartSize = 0.8f;
            dust.EndSize = 2.6f;
            dust.Spin = random.NextSingle();
            dust.FadeOut = 0.8f;
            dust.Color = DustColor;
            player.Add(dust);
        }

        public void Clear()
        {
            shots.Clear();
        }

        public void Refresh(float delta)
        {
            flashes.Begin();
            tracers.Begin();
            impacts.Begin();
            int kept = 0;
            for (int i = 0; i < shots.Count; i++)
            {
                ShotEffect shot = shots[i];
                shot.Age += delta;
                if (shot.Age >= shot.TravelTime + ImpactTime)
                {
                    continue;
                }
                shots[kept] = shot;
                kept++;
                DrawFlash(shot);
                DrawTracer(shot);
                DrawImpact(shot);
            }
            shots.RemoveRange(kept, shots.Count - kept);
            flashes.End();
            tracers.End();
            impacts.End();
        }

        private void DrawFlash(ShotEffect shot)
        {
            float fade = 1.0f - shot.Age / FlashTime;
            if (fade <= 0.0f)
            {
                return;
            }
            Basis size = Basis.FromScale(Vector3.One * FlashSize * (0.7f + 0.3f * fade));
            float frame = (shot.FlashFrame + 0.5f) / FlashFrames;
            flashes.Add(new Transform3D(size, shot.Start), FlashColor * fade, new Color(shot.Spin, 0.0f, frame, 0.0f));
        }

        private void DrawTracer(ShotEffect shot)
        {
            Vector3 path = shot.End - shot.Start;
            float total = path.Length();
            if (shot.Age >= shot.TravelTime || total < 0.01f)
            {
                return;
            }
            float head = Math.Min(total, shot.Age * VehicleGunner.ShellSpeed + TracerLength);
            float tail = Math.Max(0.0f, head - TracerLength);
            Vector3 direction = path / total;
            Vector3 up = Vector3.Up;
            if (Math.Abs(direction.Y) > 0.99f)
            {
                up = Vector3.Right;
            }
            Basis basis = Basis.LookingAt(direction, up) * Basis.FromScale(new Vector3(TracerWidth, TracerWidth, head - tail));
            tracers.Add(new Transform3D(basis, shot.Start + direction * (head + tail) * 0.5f), TracerColor, Colors.Black);
        }

        private void DrawImpact(ShotEffect shot)
        {
            float life = (shot.Age - shot.TravelTime) / ImpactTime;
            if (life < 0.0f || !shot.IsHit)
            {
                return;
            }
            Color color = BloodColor;
            float size = 0.9f * (0.5f + 0.5f * life);
            color.A *= 1.0f - life;
            Vector3 position = shot.End + Vector3.Up * life * 0.4f;
            impacts.Add(new Transform3D(Basis.FromScale(Vector3.One * size), position), color, new Color(shot.Spin, 0.0f, 0.0f, 0.0f));
        }

        private QuadMesh CreateQuad(Material material)
        {
            QuadMesh quad = new QuadMesh();
            quad.Material = material;
            return quad;
        }
    }
}
