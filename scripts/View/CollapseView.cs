using System;
using Godot;

namespace RTSWorld.View
{
    // 무너지는 건물의 먼지 구름과, 식을 때까지 잔해에서 나는 불과 연기.
    public sealed class CollapseView
    {
        private const float CellSize = 6.5f;
        private const int MaxCells = 40;
        private const float SmolderTime = 30.0f;

        private static readonly Color DustColor = new Color(2.9f, 2.5f, 2.0f, 0.95f);
        private static readonly Color SmolderColor = new Color(0.9f, 0.85f, 0.8f, 0.6f);

        private static readonly VfxSheet[] DustSheets = { VfxSheet.CloudDense, VfxSheet.CloudSoft, VfxSheet.CloudThin, VfxSheet.CloudHaze };
        private static readonly VfxSheet[] FlameSheets = { VfxSheet.FlameSmall, VfxSheet.CampFlame, VfxSheet.FlameWild };

        private readonly Random random = new Random(3);
        private readonly VfxPlayer player;
        private readonly BlastView blasts;

        public CollapseView(VfxPlayer vfx, BlastView blastView)
        {
            player = vfx;
            blasts = blastView;
        }

        // bounds는 건물 중심에서 잰 상자, facing은 건물의 방향이다.
        public void Show(Vector3 center, Basis facing, Aabb bounds)
        {
            float height = bounds.Size.Y;
            float size = Mathf.Clamp(height * 0.9f, 8.0f, 22.0f);
            // 큰 건물은 칸을 넓혀 연기 수를 제한한다.
            float cell = Math.Max(CellSize, MathF.Sqrt(bounds.Size.X * bounds.Size.Z / MaxCells));
            Vector3 middle = bounds.GetCenter();
            for (float x = cell * 0.5f; x < bounds.Size.X + cell * 0.5f; x += cell)
            {
                for (float z = cell * 0.5f; z < bounds.Size.Z + cell * 0.5f; z += cell)
                {
                    Vector3 local = new Vector3(bounds.Position.X + x, 0.0f, bounds.Position.Z + z);
                    Vector3 outward = new Vector3(local.X - middle.X, 0.0f, local.Z - middle.Z);
                    if (outward.LengthSquared() > 0.01f)
                    {
                        outward = facing * outward.Normalized();
                    }
                    AddCell(center + facing * local, outward, size, height);
                }
            }
            AddSmolder(center, facing, bounds, size);
        }

        private void AddCell(Vector3 at, Vector3 outward, float size, float height)
        {
            // 층이 내려앉으며 터져 나오는 먼지
            VfxPuff burst = CreatePuff(VfxSheet.BurstDust, at + Vector3.Up * height * 0.4f * random.NextSingle(), 2.4f, size * 0.6f, size * 1.2f);
            burst.Age = -0.25f * random.NextSingle();
            burst.Velocity = outward * 5.0f + Vector3.Up * 2.0f;
            player.Add(burst);
            // 길을 따라 밀려 나가 오래 남는 구름
            VfxPuff cloud = CreatePuff(DustSheets[random.Next(DustSheets.Length)], at + Vector3.Up * size * 0.25f, 6.0f + 4.0f * random.NextSingle(), size * 0.5f, size * 1.5f);
            cloud.Age = -0.3f * random.NextSingle();
            cloud.Velocity = outward * (6.0f + height * 0.3f) + Vector3.Up * 1.2f;
            cloud.Drag = 0.9f;
            cloud.FrameRate = 14.0f;
            cloud.FirstFrame = random.Next(64);
            cloud.FadeIn = 0.25f;
            cloud.FadeOut = cloud.Life * 0.75f;
            player.Add(cloud);
        }

        private void AddSmolder(Vector3 center, Basis facing, Aabb bounds, float size)
        {
            VfxPuff column = CreatePuff(VfxSheet.DiscSmoke, center, 9.0f, size * 1.6f, size * 2.4f);
            column.FrameRate = 16.0f;
            column.FadeIn = 1.0f;
            column.FadeOut = 5.0f;
            player.Add(column);
            for (int i = 0; i < FlameSheets.Length; i++)
            {
                Vector3 local = new Vector3(
                    bounds.Position.X + bounds.Size.X * (0.2f + 0.6f * random.NextSingle()), 0.6f,
                    bounds.Position.Z + bounds.Size.Z * (0.2f + 0.6f * random.NextSingle()));
                Vector3 at = center + facing * local;
                blasts.AddFlame(FlameSheets[i], at, 6.0f, SmolderTime);
                VfxPuff thread = CreatePuff(VfxSheet.CandleSmoke, at + Vector3.Up * 1.5f, SmolderTime, 9.0f, 9.0f);
                thread.Color = SmolderColor;
                thread.FrameRate = 14.0f;
                thread.FadeIn = 2.0f;
                thread.FadeOut = 8.0f;
                player.Add(thread);
            }
            blasts.AddSmokeColumn(center + Vector3.Up * 2.0f, SmolderColor, size * 0.35f, size, SmolderTime);
        }

        private VfxPuff CreatePuff(VfxSheet sheet, Vector3 at, float life, float startSize, float endSize)
        {
            VfxPuff puff = new VfxPuff();
            puff.Sheet = sheet;
            puff.Position = at;
            puff.Life = life;
            puff.StartSize = startSize;
            puff.EndSize = endSize;
            puff.Spin = random.NextSingle();
            puff.Color = DustColor;
            return puff;
        }
    }
}
