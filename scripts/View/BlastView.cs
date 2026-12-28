using System;
using Godot;

namespace RTSWorld.View
{
    // 포탄과 부머의 폭발, 포구 화염, 불타는 차량. 불과 연기는 플립북, 튀는 덩어리는 입자로 그린다.
    public sealed partial class BlastView : Node3D
    {
        private const float LightTime = 0.25f;
        private const float LightEnergy = 11.0f;
        private const float BurnTime = 25.0f;
        private const float FlameRate = 24.0f;

        // 원본 연기는 어두운 회색이라 1보다 큰 값을 곱해 색을 낸다.
        private static readonly Color DirtSmoke = new Color(2.6f, 2.1f, 1.5f, 0.85f);
        private static readonly Color GraySmoke = new Color(2.2f, 2.1f, 2.0f, 0.55f);
        private static readonly Color BlackSmoke = new Color(0.3f, 0.28f, 0.27f, 0.8f);
        private static readonly Color DirtColor = new Color(0.24f, 0.19f, 0.14f);
        private static readonly Color GoreColor = new Color(0.5f, 0.05f, 0.03f);
        private static readonly Color FireLight = new Color(1.0f, 0.45f, 0.08f);

        private static readonly VfxSheet[] ShellSheets = { VfxSheet.ExplosionDark, VfxSheet.ExplosionMixed, VfxSheet.ExplosionBig };
        private static readonly VfxSheet[] CoreSheets = { VfxSheet.FireBallHot, VfxSheet.FireBallRound };
        private static readonly VfxSheet[] SmallFlames = { VfxSheet.CampFlame, VfxSheet.CampFlameMini, VfxSheet.CampFlameLow, VfxSheet.FlameSmall };
        private static readonly VfxSheet[] Wisps = { VfxSheet.WispA, VfxSheet.WispB, VfxSheet.WispC };

        private readonly Random random = new Random(5);
        private VfxPlayer player;

        public void Setup(VfxPlayer vfx)
        {
            player = vfx;
        }

        public void Shift(Vector3 offset)
        {
            foreach (Node child in GetChildren())
            {
                ((Node3D)child).Position += offset;
            }
        }

        public void Muzzle(Vector3 at, Vector3 direction)
        {
            VfxPuff fire = CreateOnce(VfxSheet.FireBallThin, at + direction * 1.5f, 0.22f, 2.0f, 6.0f);
            fire.Velocity = direction * 14.0f;
            fire.Heat = 2.0f;
            player.Add(fire);
            for (int i = 0; i < 4; i++)
            {
                VfxPuff smoke = CreateSmoke(Wisps[i % Wisps.Length], at, GraySmoke, 1.6f + 0.3f * i, 1.5f, 5.0f);
                smoke.Velocity = direction * (4.0f + 5.0f * i);
                player.Add(smoke);
            }
            AddFlash(at + direction, 14.0f);
        }

        public void Explode(Vector3 at)
        {
            Vector3 center = at + Vector3.Up * 1.5f;
            AddFireball(Pick(ShellSheets), Pick(CoreSheets), center, 13.0f, 1.5f);
            AddDustRing(at, 6, 3.0f, 7.5f);
            AddLingering(center, 3, 9.0f);
            for (int i = 0; i < 2; i++)
            {
                AddFlame(Pick(SmallFlames), at + Scatter(2.5f), 2.4f, 5.0f);
            }
            AddChunks(center, DirtColor, 24, 0.16f, 50.0f, 18.0f);
            AddFlash(center + Vector3.Up, 26.0f);
        }

        public void ExplodeBoomer(Vector3 at)
        {
            Vector3 center = at + Vector3.Up * 2.0f;
            AddFireball(VfxSheet.ExplosionBright, VfxSheet.FireBallHollow, center, 20.0f, 1.7f);
            VfxPuff soot = CreateOnce(VfxSheet.BurstBlack, center + Vector3.Up * 2.0f, 2.8f, 12.0f, 20.0f);
            soot.Age = -0.15f;
            soot.Velocity = Vector3.Up * 2.0f;
            player.Add(soot);
            AddDustRing(at, 8, 4.5f, 10.0f);
            AddLingering(center, 4, 13.0f);
            AddChunks(center, GoreColor, 46, 0.24f, 75.0f, 22.0f);
            AddFlash(center + Vector3.Up * 2.0f, 55.0f);
        }

        // 차량이 부서질 때. 한동안 불과 검은 연기가 난다.
        public void ExplodeVehicle(Vector3 at)
        {
            Vector3 center = at + Vector3.Up * 2.0f;
            AddFireball(VfxSheet.ExplosionBigHd, VfxSheet.FireBallRound, center, 22.0f, 2.0f);
            AddDustRing(at, 8, 4.5f, 10.0f);
            AddChunks(center, DirtColor, 40, 0.24f, 70.0f, 22.0f);
            AddFlash(center + Vector3.Up * 2.0f, 55.0f);
            AddFlame(VfxSheet.FlameTall, at + Vector3.Up * 0.8f, 9.0f, BurnTime);
            AddFlame(VfxSheet.FlameWild, at + new Vector3(1.2f, 0.6f, 0.6f), 6.5f, BurnTime * 0.9f);
            AddFlame(VfxSheet.FlameSmall, at + new Vector3(-1.2f, 0.6f, 0.9f), 5.5f, BurnTime * 0.8f);
            AddSmokeColumn(at + Vector3.Up * 5.0f, BlackSmoke, 3.0f, 11.0f, BurnTime);
            AddGlow(at + Vector3.Up * 2.5f, 16.0f, BurnTime);
        }

        // 불길 하나. 같은 자리에서 seconds초 동안 탄다.
        public void AddFlame(VfxSheet sheet, Vector3 at, float size, float seconds)
        {
            VfxPuff flame = CreateOnce(sheet, at, seconds, size, size * 0.8f);
            flame.FrameRate = FlameRate;
            flame.FirstFrame = random.Next(60);
            flame.Heat = 1.2f;
            flame.FadeIn = 0.4f;
            flame.FadeOut = seconds * 0.3f;
            player.Add(flame);
        }

        // 바람을 타고 오르며 퍼지는 연기 기둥
        public void AddSmokeColumn(Vector3 at, Color color, float startSize, float endSize, float seconds)
        {
            VfxPuff smoke = CreateSmoke(VfxSheet.CloudSoft, at, color, 5.5f, startSize, endSize);
            smoke.Velocity = new Vector3(1.2f, 3.2f, -0.5f);
            smoke.Drag = 0.1f;
            VfxEmitter emitter = new VfxEmitter();
            emitter.Puff = smoke;
            emitter.Interval = 0.35f;
            emitter.TimeLeft = seconds;
            emitter.Jitter = startSize * 0.25f;
            player.AddEmitter(emitter);
        }

        private void AddFireball(VfxSheet blast, VfxSheet core, Vector3 center, float size, float life)
        {
            VfxPuff fire = CreateOnce(blast, center, life, size * 0.75f, size);
            fire.Velocity = Vector3.Up * 2.5f;
            fire.Heat = 1.5f;
            player.Add(fire);
            VfxPuff flash = CreateOnce(core, center, 0.28f, size * 0.35f, size * 0.7f);
            flash.Heat = 2.0f;
            flash.FadeOut = 0.2f;
            player.Add(flash);
        }

        // 땅을 따라 사방으로 밀려나는 흙먼지
        private void AddDustRing(Vector3 at, int count, float startSize, float endSize)
        {
            float turn = random.NextSingle();
            for (int i = 0; i < count; i++)
            {
                float angle = (i + turn) / count * MathF.Tau;
                Vector3 outward = new Vector3(MathF.Cos(angle), 0.12f, MathF.Sin(angle));
                VfxPuff dust = CreateOnce(VfxSheet.BurstDust, at + outward * startSize * 0.4f + Vector3.Up, 2.2f, startSize, endSize);
                dust.Color = DirtSmoke;
                dust.Velocity = outward * endSize * 1.2f;
                dust.Drag = 2.5f;
                player.Add(dust);
            }
        }

        private void AddLingering(Vector3 center, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                VfxPuff smoke = CreateSmoke(Wisps[i % Wisps.Length], center + Scatter(size * 0.25f), GraySmoke, 5.0f + i, size * 0.6f, size * 1.3f);
                smoke.Age = -0.5f;
                smoke.Velocity = new Vector3(0.8f, 1.2f, -0.4f);
                smoke.FadeIn = 0.8f;
                player.Add(smoke);
            }
        }

        // 처음부터 끝까지 한 번 트는 그림
        private VfxPuff CreateOnce(VfxSheet sheet, Vector3 at, float life, float startSize, float endSize)
        {
            VfxPuff puff = new VfxPuff();
            puff.Sheet = sheet;
            puff.Position = at;
            puff.Life = life;
            puff.StartSize = startSize;
            puff.EndSize = endSize;
            puff.Spin = random.NextSingle();
            puff.Color = Colors.White;
            return puff;
        }

        private VfxPuff CreateSmoke(VfxSheet sheet, Vector3 at, Color color, float life, float startSize, float endSize)
        {
            VfxPuff puff = CreateOnce(sheet, at, life, startSize, endSize);
            puff.Color = color;
            puff.FrameRate = 14.0f;
            puff.FirstFrame = random.Next(64);
            puff.Drag = 1.5f;
            puff.FadeIn = 0.15f;
            puff.FadeOut = life * 0.7f;
            return puff;
        }

        private VfxSheet Pick(VfxSheet[] sheets)
        {
            return sheets[random.Next(sheets.Length)];
        }

        private Vector3 Scatter(float radius)
        {
            float angle = random.NextSingle() * MathF.Tau;
            float reach = radius * MathF.Sqrt(random.NextSingle());
            return new Vector3(MathF.Cos(angle) * reach, 0.0f, MathF.Sin(angle) * reach);
        }

        // 튀어 올랐다가 떨어지는 덩어리
        private void AddChunks(Vector3 at, Color color, int amount, float size, float spread, float speed)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = color;
            BoxMesh box = new BoxMesh();
            box.Size = Vector3.One * size;
            box.Material = material;
            CpuParticles3D particles = new CpuParticles3D();
            particles.Mesh = box;
            particles.Amount = amount;
            particles.Lifetime = 1.6f + size * 0.7f;
            particles.OneShot = true;
            particles.Explosiveness = 0.95f;
            particles.LocalCoords = true; // 카메라가 움직이면 전장 전체가 옮겨지므로 함께 따라가야 한다
            particles.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            particles.Position = at;
            particles.Direction = Vector3.Up;
            particles.Spread = spread;
            particles.InitialVelocityMin = 8.0f;
            particles.InitialVelocityMax = speed;
            particles.Gravity = Vector3.Down * 18.0f;
            particles.ScaleAmountMin = 0.5f;
            particles.ScaleAmountMax = 1.5f;
            particles.Finished += particles.QueueFree;
            AddChild(particles);
            particles.Emitting = true;
        }

        private void AddFlash(Vector3 at, float reach)
        {
            OmniLight3D light = CreateLight(at, reach, LightEnergy);
            Tween tween = light.CreateTween();
            tween.TweenProperty(light, "light_energy", 0.0f, LightTime);
            tween.TweenCallback(Callable.From(light.QueueFree));
        }

        // 불길이 땅과 벽을 비추는 빛
        private void AddGlow(Vector3 at, float reach, float seconds)
        {
            OmniLight3D light = CreateLight(at, reach, LightEnergy * 0.4f);
            Tween tween = light.CreateTween();
            tween.TweenInterval(seconds * 0.7f);
            tween.TweenProperty(light, "light_energy", 0.0f, seconds * 0.3f);
            tween.TweenCallback(Callable.From(light.QueueFree));
        }

        private OmniLight3D CreateLight(Vector3 at, float reach, float energy)
        {
            OmniLight3D light = new OmniLight3D();
            light.LightColor = FireLight;
            light.LightEnergy = energy;
            light.OmniRange = reach;
            light.Position = at;
            AddChild(light);
            return light;
        }
    }
}
