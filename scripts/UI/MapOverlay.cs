using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.View;
using RTSWorld.World;

namespace RTSWorld.UI
{
    // 지도 위에 지명과 부대 기호를 그린다.
    public sealed partial class MapOverlay : Control
    {
        private const int RegionRank = 100;
        private const int MaxPlaces = 45;
        private const double PlatoonHeight = 1800.0;
        private const double SquadHeight = 550.0;
        private const double TeamHeight = 200.0;

        private const int ArrangeSteps = 16;
        private const float TacticalLift = 58.0f;
        private const double UnitHeight = 3.0; // 미터
        private const float LeaderLength = 10.0f;

        private static readonly Vector2 SymbolBox = new Vector2(48.0f, 64.0f);
        private static readonly Color LeaderColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
        private static readonly string[] EchelonNames =
            { "집단군", "군단", "사단", "여단", "대대", "중대", "소대", "분대", "조" };
        private static readonly Color PlaceColor = new Color(0.16f, 0.15f, 0.13f);
        private static readonly Color RegionColor = new Color(0.30f, 0.26f, 0.24f, 0.75f);
        private static readonly Color HaloColor = new Color(0.93f, 0.91f, 0.82f, 0.8f);

        private readonly SymbolPainter painter = new SymbolPainter();
        private readonly List<Rect2> usedAreas = new List<Rect2>();

        private GodotObject map;
        private GodotObject forces;
        private MapCamera camera;
        private UnitData[] units = Array.Empty<UnitData>();
        private Font font;
        private double metersPerUnit;

        private int placeVersion = -1;
        private string[] placeNames = Array.Empty<string>();
        private double[] placePositions = Array.Empty<double>();
        private int[] placeRanks = Array.Empty<int>();
        private int[] placeOrder = Array.Empty<int>();

        public int VisibleUnitCount { get; private set; }

        public void Setup(GodotObject worldMap, GodotObject forceField, MapCamera mapCamera, UnitData[] allUnits, Font textFont)
        {
            map = worldMap;
            forces = forceField;
            camera = mapCamera;
            units = allUnits;
            font = textFont;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public override void _Draw()
        {
            if (camera == null)
            {
                return;
            }
            metersPerUnit = map.Call("meters_per_unit", camera.FocusZ).AsDouble();
            usedAreas.Clear();
            VisibleUnitCount = 0;

            // 큰 부대의 자리를 먼저 잡고 지명은 남는 자리에 쓴다. 그리는 순서는 반대다.
            List<int> visible = new List<int>();
            foreach (Echelon echelon in GetShownEchelons())
            {
                foreach (int unit in forces.Call("find_visible", (int)echelon).AsInt32Array())
                {
                    if (!units[unit].IsDestroyed)
                    {
                        visible.Add(unit);
                    }
                }
            }
            Vector2[] centers = ArrangeSymbols(visible);
            foreach (Vector2 center in centers)
            {
                usedAreas.Add(new Rect2(center - SymbolBox * 0.5f, SymbolBox));
            }
            DrawPlaces();
            for (int i = visible.Count - 1; i >= 0; i--)
            {
                DrawUnit(units[visible[i]], centers[i]);
            }
            VisibleUnitCount = visible.Count;
        }

        private Echelon[] GetShownEchelons()
        {
            DetailLevel level = camera.GetDetailLevel();
            if (level == DetailLevel.Strategic)
            {
                return new Echelon[] { Echelon.ArmyGroup, Echelon.Corps };
            }
            if (level == DetailLevel.Regional)
            {
                return new Echelon[] { Echelon.Division, Echelon.Brigade };
            }
            if (level == DetailLevel.Local)
            {
                return new Echelon[] { Echelon.Battalion };
            }
            if (camera.ViewHeight > PlatoonHeight)
            {
                return new Echelon[] { Echelon.Company };
            }
            if (camera.ViewHeight > SquadHeight)
            {
                return new Echelon[] { Echelon.Platoon };
            }
            if (camera.ViewHeight > TeamHeight)
            {
                return new Echelon[] { Echelon.Squad };
            }
            return new Echelon[] { Echelon.Team };
        }

        private Vector2 Project(double x, double z)
        {
            double scale = metersPerUnit * camera.RenderScale;
            Vector3 local = new Vector3((float)((x - camera.FocusX) * scale), 0.0f, (float)((z - camera.FocusZ) * scale));
            return camera.UnprojectPosition(local);
        }

        // 겹친 기호를 서로 밀어낸다. 밀려난 기호는 실제 위치와 선으로 잇는다.
        private Vector2[] ArrangeSymbols(List<int> visible)
        {
            Vector2[] centers = new Vector2[visible.Count];
            for (int i = 0; i < centers.Length; i++)
            {
                centers[i] = Project(units[visible[i]].X, units[visible[i]].Z);
                if (camera.GetDetailLevel() == DetailLevel.Tactical)
                {
                    // 3D 유닛을 가리지 않게 유닛 키만큼 더 띄운다.
                    centers[i].Y -= TacticalLift + (float)(UnitHeight * Size.Y / camera.ViewHeight);
                }
            }
            for (int step = 0; step < ArrangeSteps; step++)
            {
                for (int i = 0; i < centers.Length; i++)
                {
                    for (int j = i + 1; j < centers.Length; j++)
                    {
                        PushApart(ref centers[i], ref centers[j]);
                    }
                }
            }
            return centers;
        }

        private void PushApart(ref Vector2 a, ref Vector2 b)
        {
            Vector2 offset = b - a;
            Vector2 overlap = SymbolBox - offset.Abs();
            if (overlap.X <= 0.0f || overlap.Y <= 0.0f)
            {
                return;
            }
            Vector2 push = new Vector2(overlap.X * 0.5f, 0.0f);
            if (offset.X < 0.0f)
            {
                push.X = -push.X;
            }
            if (overlap.Y < overlap.X)
            {
                push = new Vector2(0.0f, overlap.Y * 0.5f);
                if (offset.Y < 0.0f)
                {
                    push.Y = -push.Y;
                }
            }
            a -= push;
            b += push;
        }

        private void DrawUnit(UnitData unit, Vector2 center)
        {
            Vector2 ground = Project(unit.X, unit.Z);
            float scale = 1.0f;
            if (unit.Echelon == Echelon.ArmyGroup)
            {
                scale = 1.25f;
            }
            if (camera.GetDetailLevel() == DetailLevel.Tactical)
            {
                scale = 0.8f;
            }
            if (ground.DistanceTo(center) > LeaderLength)
            {
                DrawLine(ground, center, LeaderColor, 1.5f, true);
                DrawCircle(ground, 2.5f, LeaderColor);
            }
            painter.Draw(this, font, center, unit, scale);
            string label = $"{unit.Number}{EchelonNames[(int)unit.Echelon]}";
            DrawText(center + new Vector2(0.0f, 33.0f * scale), label, 11, PlaceColor);
        }

        private void DrawPlaces()
        {
            ReadPlaces();
            Rect2 screen = GetRect();
            int count = 0;
            foreach (int index in placeOrder)
            {
                if (count >= MaxPlaces)
                {
                    return;
                }
                bool isRegion = placeRanks[index] == RegionRank;
                if (isRegion && camera.GetDetailLevel() != DetailLevel.Strategic)
                {
                    continue;
                }
                Vector2 position = Project(placePositions[index * 2], placePositions[index * 2 + 1]);
                int size = 11 + Math.Clamp(placeRanks[index] - 12, 0, 12) / 3;
                Vector2 half = font.GetStringSize(placeNames[index], HorizontalAlignment.Left, -1.0f, size) * 0.5f;
                Rect2 area = new Rect2(position - half, half * 2.0f).Grow(5.0f);
                if (!screen.Intersects(area) || IsUsed(area))
                {
                    continue;
                }
                usedAreas.Add(area);
                count++;
                Color color = PlaceColor;
                if (isRegion)
                {
                    color = RegionColor;
                }
                DrawText(position, placeNames[index], size, color);
            }
        }

        private void ReadPlaces()
        {
            int version = map.Call("get_place_version").AsInt32();
            if (version == placeVersion)
            {
                return;
            }
            placeVersion = version;
            placeNames = map.Call("get_place_names").AsStringArray();
            placePositions = map.Call("get_place_positions").AsFloat64Array();
            placeRanks = map.Call("get_place_ranks").AsInt32Array();
            placeOrder = new int[placeNames.Length];
            int[] keys = new int[placeNames.Length];
            for (int i = 0; i < placeOrder.Length; i++)
            {
                placeOrder[i] = i;
                keys[i] = -placeRanks[i];
            }
            Array.Sort(keys, placeOrder);
        }

        private bool IsUsed(Rect2 area)
        {
            foreach (Rect2 used in usedAreas)
            {
                if (used.Intersects(area))
                {
                    return true;
                }
            }
            return false;
        }

        private void DrawText(Vector2 center, string text, int size, Color color)
        {
            Vector2 extent = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, size);
            Vector2 position = center + new Vector2(-extent.X * 0.5f, size * 0.35f);
            DrawStringOutline(font, position, text, HorizontalAlignment.Left, -1.0f, size, 4, HaloColor);
            DrawString(font, position, text, HorizontalAlignment.Left, -1.0f, size, color);
        }
    }
}
