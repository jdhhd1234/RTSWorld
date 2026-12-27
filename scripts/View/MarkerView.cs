using System;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 고른 병사 발밑의 고리와 명령을 내린 자리의 표시.
    public sealed partial class MarkerView : Node3D
    {
        private const int Capacity = 1000;
        private const float Radius = 0.9f;
        private const float MaxGrowth = 3.0f;
        private const float GoalTime = 0.8f;

        private static readonly Color SelectedColor = new Color(0.25f, 0.85f, 1.0f);
        private static readonly Color GoalColor = new Color(0.35f, 1.0f, 0.4f);

        private EffectLayer rings;
        private Vector3 goal;
        private float goalAge = GoalTime;

        public void Setup()
        {
            StandardMaterial3D material = EffectMaterials.Create(BaseMaterial3D.BlendModeEnum.Mix);
            TorusMesh torus = new TorusMesh();
            torus.InnerRadius = Radius - 0.14f;
            torus.OuterRadius = Radius;
            torus.Rings = 16;
            torus.RingSegments = 4;
            torus.Material = material;
            rings = new EffectLayer(this, torus, Capacity);
        }

        public void ShowGoal(Vector3 at)
        {
            goal = at;
            goalAge = 0.0f;
        }

        public void Refresh(FighterData[] fighters, double eyeDistance, float delta)
        {
            // 멀리서도 고른 병사가 보이게 고리를 키운다.
            float growth = Mathf.Clamp((float)eyeDistance / 90.0f, 1.0f, MaxGrowth);
            Basis size = Basis.FromScale(new Vector3(growth, 1.0f, growth));
            rings.Begin();
            foreach (FighterData fighter in fighters)
            {
                if (fighter.IsSelected && fighter.IsAlive)
                {
                    rings.Add(new Transform3D(size, new Vector3(fighter.X, 0.15f, fighter.Z)), SelectedColor, Colors.Black);
                }
            }
            goalAge += delta;
            if (goalAge < GoalTime)
            {
                float left = 1.0f - goalAge / GoalTime;
                Color color = GoalColor;
                color.A = left;
                Basis shrink = Basis.FromScale(new Vector3(growth * 2.5f * left, 1.0f, growth * 2.5f * left));
                rings.Add(new Transform3D(shrink, goal + Vector3.Up * 0.2f), color, Colors.Black);
            }
            rings.End();
        }
    }
}
