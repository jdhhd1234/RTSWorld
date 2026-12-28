using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.View
{
    // 플립북을 틀고 움직인다. 같은 그림은 MultiMesh 하나로 한 번에 그린다.
    public sealed partial class VfxPlayer : Node3D
    {
        private const string SheetRoot = "res://assets/vfx/flipbooks/";
        private const int Capacity = 700; // 그림 한 장마다
        private const int MaxPuffs = 3000;
        private const int FirstPriority = 1;

        private readonly List<VfxPuff> puffs = new List<VfxPuff>();
        private readonly List<VfxEmitter> emitters = new List<VfxEmitter>();
        private readonly List<EffectLayer> layers = new List<EffectLayer>();
        private readonly Random random = new Random(11);
        private List<VfxSheetData> sheets;
        private Comparison<VfxPuff> farFirst;
        private Vector3 sight;

        public int Count
        {
            get { return puffs.Count; }
        }

        public void Setup()
        {
            sheets = new VfxCatalog().Sheets;
            farFirst = CompareDepth;
            for (int i = 0; i < sheets.Count; i++)
            {
                QuadMesh quad = new QuadMesh();
                quad.Material = CreateMaterial(sheets[i], FirstPriority + i);
                layers.Add(new EffectLayer(this, quad, Capacity));
            }
        }

        public void Add(VfxPuff puff)
        {
            if (puffs.Count < MaxPuffs)
            {
                puffs.Add(puff);
            }
        }

        public void AddEmitter(VfxEmitter emitter)
        {
            emitters.Add(emitter);
        }

        // 전장 좌표의 원점이 바뀌었다.
        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < puffs.Count; i++)
            {
                VfxPuff puff = puffs[i];
                puff.Position += offset;
                puffs[i] = puff;
            }
            for (int i = 0; i < emitters.Count; i++)
            {
                VfxEmitter emitter = emitters[i];
                emitter.Puff.Position += offset;
                emitters[i] = emitter;
            }
        }

        public void Refresh(Vector3 cameraForward, float delta)
        {
            Emit(delta);
            Move(delta);
            sight = cameraForward;
            puffs.Sort(farFirst);
            foreach (EffectLayer layer in layers)
            {
                layer.Begin();
            }
            foreach (VfxPuff puff in puffs)
            {
                if (puff.Age >= 0.0f)
                {
                    Draw(puff);
                }
            }
            foreach (EffectLayer layer in layers)
            {
                layer.End();
            }
        }

        // 반투명한 연기는 먼 것부터 그려야 겹친 곳이 맞다.
        private int CompareDepth(VfxPuff a, VfxPuff b)
        {
            return b.Position.Dot(sight).CompareTo(a.Position.Dot(sight));
        }

        private void Emit(float delta)
        {
            int kept = 0;
            for (int i = 0; i < emitters.Count; i++)
            {
                VfxEmitter emitter = emitters[i];
                emitter.TimeLeft -= delta;
                emitter.Wait -= delta;
                while (emitter.Wait <= 0.0f)
                {
                    emitter.Wait += emitter.Interval;
                    VfxPuff puff = emitter.Puff;
                    float angle = random.NextSingle() * MathF.Tau;
                    float reach = emitter.Jitter * MathF.Sqrt(random.NextSingle());
                    puff.Position += new Vector3(MathF.Cos(angle) * reach, 0.0f, MathF.Sin(angle) * reach);
                    puff.Spin = random.NextSingle();
                    puff.FirstFrame = random.Next(64);
                    Add(puff);
                }
                if (emitter.TimeLeft > 0.0f)
                {
                    emitters[kept] = emitter;
                    kept++;
                }
            }
            emitters.RemoveRange(kept, emitters.Count - kept);
        }

        private void Move(float delta)
        {
            int kept = 0;
            for (int i = 0; i < puffs.Count; i++)
            {
                VfxPuff puff = puffs[i];
                puff.Age += delta;
                if (puff.Age >= puff.Life)
                {
                    continue;
                }
                if (puff.Age > 0.0f)
                {
                    puff.Position += puff.Velocity * delta;
                    puff.Velocity *= MathF.Exp(-puff.Drag * delta);
                }
                puffs[kept] = puff;
                kept++;
            }
            puffs.RemoveRange(kept, puffs.Count - kept);
        }

        private void Draw(VfxPuff puff)
        {
            VfxSheetData sheet = sheets[(int)puff.Sheet];
            float life = puff.Age / puff.Life;
            // 처음에 빠르게 부풀고 점점 느려진다.
            float size = Mathf.Lerp(puff.StartSize, puff.EndSize, 1.0f - (1.0f - life) * (1.0f - life));
            float frame = life * (sheet.Columns * sheet.Rows - 1);
            if (puff.FrameRate > 0.0f)
            {
                frame = puff.FirstFrame + puff.Age * puff.FrameRate;
            }
            float opacity = puff.Color.A;
            if (puff.FadeIn > 0.0f)
            {
                opacity *= Math.Min(1.0f, puff.Age / puff.FadeIn);
            }
            if (puff.FadeOut > 0.0f)
            {
                opacity *= Math.Min(1.0f, (puff.Life - puff.Age) / puff.FadeOut);
            }
            Basis basis = Basis.FromScale(new Vector3(size * sheet.Aspect, size, size));
            layers[(int)puff.Sheet].Add(new Transform3D(basis, puff.Position), puff.Color, new Color(frame, puff.Spin, puff.Heat, opacity));
        }

        private ShaderMaterial CreateMaterial(VfxSheetData sheet, int priority)
        {
            ShaderMaterial material = new ShaderMaterial();
            material.Shader = GD.Load<Shader>("res://shaders/flipbook.gdshader");
            material.RenderPriority = priority;
            material.SetShaderParameter("is_rooted", sheet.IsRooted);
            string path = $"{SheetRoot}{sheet.File}.tga";
            if (!ResourceLoader.Exists(path))
            {
                // assets가 없는 저장소에서는 둥근 얼룩으로 대신한다.
                material.SetShaderParameter("sheet", EffectMaterials.CreateSoftDisc());
                return material;
            }
            material.SetShaderParameter("sheet", GD.Load<Texture2D>(path));
            material.SetShaderParameter("grid", new Vector2(sheet.Columns, sheet.Rows));
            material.SetShaderParameter("frame_count", (float)(sheet.Columns * sheet.Rows));
            material.SetShaderParameter("has_alpha", sheet.HasAlpha);
            return material;
        }
    }
}
