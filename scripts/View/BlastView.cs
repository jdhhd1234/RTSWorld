using Godot;

namespace RTSWorld.View
{
    // 포탄과 부머의 폭발, 포구 화염, 무너지는 건물의 먼지. 한 번 터지고 스스로 사라지는 입자로 그린다.
    public sealed partial class BlastView : Node3D
    {
        private const float LightTime = 0.18f;
        private const float LightEnergy = 6.0f;
        private const float BurnTime = 25.0f;

        private static readonly Color FireColor = new Color(1.0f, 0.45f, 0.08f);
        private static readonly Color CoreColor = new Color(1.0f, 0.92f, 0.6f);
        private static readonly Color SmokeColor = new Color(0.6f, 0.57f, 0.52f, 0.55f);
        private static readonly Color DustColor = new Color(0.62f, 0.54f, 0.42f, 0.7f);
        private static readonly Color DirtColor = new Color(0.24f, 0.19f, 0.14f);
        private static readonly Color BlackSmoke = new Color(0.13f, 0.12f, 0.115f, 0.6f);
        private static readonly Color GoreColor = new Color(0.5f, 0.05f, 0.03f);

        private GradientTexture2D softDisc;

        public void Setup()
        {
            softDisc = EffectMaterials.CreateSoftDisc();
        }

        public void Muzzle(Vector3 at, Vector3 direction)
        {
            CpuParticles3D smoke = AddPuff(at, SmokeColor, 18, 1.4f, 1.8f, 0);
            Aim(smoke, direction, 22.0f, 2.0f, 9.0f);
            CpuParticles3D fire = AddPuff(at, FireColor, 18, 0.2f, 1.5f, 2);
            Aim(fire, direction, 12.0f, 6.0f, 24.0f);
            AddFlash(at + direction, 14.0f);
        }

        public void Explode(Vector3 at)
        {
            Vector3 center = at + Vector3.Up * 0.6f;
            AddFireball(center, 0.9f);
            Aim(AddPuff(center, SmokeColor, 30, 2.8f, 4.2f, 0), Vector3.Up, 55.0f, 2.0f, 8.0f);
            Aim(AddChunks(center, DirtColor, 24, 0.22f), Vector3.Up, 50.0f, 8.0f, 18.0f);
            AddFlash(center + Vector3.Up, 26.0f);
        }

        public void ExplodeBoomer(Vector3 at)
        {
            Vector3 center = at + Vector3.Up * 1.2f;
            AddFireball(center, 1.8f);
            Aim(AddChunks(center, GoreColor, 46, 0.3f), Vector3.Up, 75.0f, 8.0f, 22.0f);
            Aim(AddPuff(center, BlackSmoke, 40, 4.0f, 7.0f, 0), Vector3.Up, 45.0f, 3.0f, 12.0f);
            AddFlash(center + Vector3.Up * 2.0f, 55.0f);
        }

        // 차량이 부서질 때. 한동안 불과 검은 연기가 난다.
        public void ExplodeVehicle(Vector3 at)
        {
            ExplodeBoomer(at);
            Burn(AddPuff(at + Vector3.Up, FireColor, 12, 0.7f, 1.8f, 2), 20.0f, 3.5f);
            Burn(AddPuff(at + Vector3.Up * 2.0f, BlackSmoke, 16, 4.0f, 3.6f, 0), 12.0f, 4.5f);
        }

        // height는 무너지는 건물의 높이다.
        public void Dust(Vector3 at, float height)
        {
            float size = Mathf.Clamp(height * 0.55f, 5.0f, 18.0f);
            CpuParticles3D cloud = AddPuff(at, DustColor, 16, 5.5f, size, 0);
            Aim(cloud, Vector3.Up, 80.0f, 2.0f, 4.0f + height * 0.18f);
            cloud.Explosiveness = 0.35f;
        }

        private void AddFireball(Vector3 center, float size)
        {
            Aim(AddPuff(center, FireColor, 40, 0.6f, 4.0f * size, 2), Vector3.Up, 85.0f, 5.0f * size, 14.0f * size);
            Aim(AddPuff(center, CoreColor, 16, 0.3f, 3.4f * size, 3), Vector3.Up, 85.0f, 2.0f * size, 8.0f * size);
        }

        private void Burn(CpuParticles3D flame, float spread, float speed)
        {
            Aim(flame, Vector3.Up, spread, speed * 0.5f, speed);
            flame.OneShot = false;
            flame.Explosiveness = 0.0f;
            Tween tween = flame.CreateTween();
            tween.TweenInterval(BurnTime);
            tween.TweenProperty(flame, "emitting", false, 0.0);
            tween.TweenInterval(flame.Lifetime);
            tween.TweenCallback(Callable.From(flame.QueueFree));
        }

        private void Aim(CpuParticles3D particles, Vector3 direction, float spread, float slow, float fast)
        {
            particles.Direction = direction;
            particles.Spread = spread;
            particles.InitialVelocityMin = slow;
            particles.InitialVelocityMax = fast;
        }

        private CpuParticles3D AddPuff(Vector3 at, Color color, int amount, float lifetime, float size, int priority)
        {
            StandardMaterial3D material = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Mix);
            material.RenderPriority = priority; // 불꽃이 연기에 가려지지 않게 한다
            material.AlbedoTexture = softDisc;
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles;
            material.BillboardKeepScale = true; // 끄면 아직 나오지 않은 입자가 검은 원으로 보인다
            QuadMesh quad = new QuadMesh();
            quad.Size = Vector2.One * size;
            quad.Material = material;
            CpuParticles3D particles = AddBurst(at, quad, amount, lifetime);
            Gradient fade = new Gradient();
            fade.SetColor(0, color);
            fade.SetColor(1, new Color(color, 0.0f));
            particles.ColorRamp = fade;
            particles.Gravity = Vector3.Up * 0.6f;
            particles.DampingMin = 2.0f;
            particles.DampingMax = 5.0f;
            Curve growth = new Curve();
            growth.AddPoint(new Vector2(0.0f, 0.4f));
            growth.AddPoint(new Vector2(1.0f, 1.0f));
            particles.ScaleAmountCurve = growth;
            return particles;
        }

        // 튀어 올랐다가 떨어지는 덩어리
        private CpuParticles3D AddChunks(Vector3 at, Color color, int amount, float size)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = color;
            BoxMesh box = new BoxMesh();
            box.Size = Vector3.One * size;
            box.Material = material;
            CpuParticles3D particles = AddBurst(at, box, amount, 1.6f + size * 0.7f);
            particles.Gravity = Vector3.Down * 18.0f;
            particles.ScaleAmountMin = 0.5f;
            particles.ScaleAmountMax = 1.5f;
            return particles;
        }

        private CpuParticles3D AddBurst(Vector3 at, Mesh mesh, int amount, float lifetime)
        {
            CpuParticles3D particles = new CpuParticles3D();
            particles.Mesh = mesh;
            particles.Amount = amount;
            particles.Lifetime = lifetime;
            particles.OneShot = true;
            particles.Explosiveness = 0.95f;
            particles.LocalCoords = true; // 카메라가 움직이면 전장 전체가 옮겨지므로 함께 따라가야 한다
            particles.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            particles.Position = at;
            particles.Finished += particles.QueueFree;
            AddChild(particles);
            particles.Emitting = true;
            return particles;
        }

        private void AddFlash(Vector3 at, float reach)
        {
            OmniLight3D light = new OmniLight3D();
            light.LightColor = FireColor;
            light.LightEnergy = LightEnergy;
            light.OmniRange = reach;
            light.Position = at;
            AddChild(light);
            Tween tween = light.CreateTween();
            tween.TweenProperty(light, "light_energy", 0.0f, LightTime);
            tween.TweenCallback(Callable.From(light.QueueFree));
        }
    }
}
