using Godot;
using RTSWorld.World;

namespace RTSWorld.UI
{
    // NATO APP-6 부대 기호를 그린다. 아군은 파란 직사각형, 적은 붉은 마름모다.
    public sealed class SymbolPainter
    {
        private const float HalfWidth = 21.0f;
        private const float HalfHeight = 14.0f;
        private const float DiamondRadius = 21.0f;
        private const float LineWidth = 1.8f;
        private const float MarkSize = 7.0f;

        private static readonly Color FriendColor = new Color(0.50f, 0.88f, 1.0f);
        private static readonly Color HostileColor = new Color(1.0f, 0.50f, 0.50f);
        private static readonly Color InkColor = new Color(0.05f, 0.05f, 0.07f);

        // Echelon 순서의 규모 표시. 조는 원에 빗금이라 따로 그린다.
        private static readonly string[] EchelonMarks =
            { "XXXXX", "XXX", "XX", "X", "II", "I", "...", ".", "" };

        private readonly Vector2[] diamond = new Vector2[4];
        private readonly Vector2[] diamondOutline = new Vector2[5];
        private readonly Vector2[] oval = new Vector2[25];

        public void Draw(CanvasItem canvas, Font font, Vector2 center, UnitData unit, float scale)
        {
            canvas.DrawSetTransform(center, 0.0f, new Vector2(scale, scale));
            float top = -HalfHeight;
            if (unit.IsHostile)
            {
                DrawDiamond(canvas);
                top = -DiamondRadius;
            }
            else
            {
                Rect2 frame = new Rect2(-HalfWidth, -HalfHeight, HalfWidth * 2.0f, HalfHeight * 2.0f);
                canvas.DrawRect(frame, FriendColor);
                canvas.DrawRect(frame, InkColor, false, LineWidth);
            }
            DrawBranch(canvas, font, unit.Branch);
            DrawEchelon(canvas, unit.Echelon, top - 4.0f);
            canvas.DrawSetTransform(Vector2.Zero, 0.0f, Vector2.One);
        }

        private void DrawDiamond(CanvasItem canvas)
        {
            diamond[0] = new Vector2(0.0f, -DiamondRadius);
            diamond[1] = new Vector2(DiamondRadius, 0.0f);
            diamond[2] = new Vector2(0.0f, DiamondRadius);
            diamond[3] = new Vector2(-DiamondRadius, 0.0f);
            for (int i = 0; i < diamondOutline.Length; i++)
            {
                diamondOutline[i] = diamond[i % diamond.Length];
            }
            canvas.DrawColoredPolygon(diamond, HostileColor);
            canvas.DrawPolyline(diamondOutline, InkColor, LineWidth, true);
        }

        private void DrawBranch(CanvasItem canvas, Font font, Branch branch)
        {
            if (branch == Branch.Infantry || branch == Branch.Mechanized)
            {
                canvas.DrawLine(new Vector2(-HalfWidth, -HalfHeight), new Vector2(HalfWidth, HalfHeight), InkColor, LineWidth, true);
                canvas.DrawLine(new Vector2(-HalfWidth, HalfHeight), new Vector2(HalfWidth, -HalfHeight), InkColor, LineWidth, true);
            }
            if (branch == Branch.Armor || branch == Branch.Mechanized)
            {
                DrawOval(canvas);
            }
            if (branch == Branch.Artillery)
            {
                canvas.DrawCircle(Vector2.Zero, 4.5f, InkColor);
            }
            if (branch == Branch.Creature)
            {
                // APP-6에는 괴생명체 기호가 없어 글자로 나타낸다.
                canvas.DrawString(font, new Vector2(-DiamondRadius, 4.5f), "BIO", HorizontalAlignment.Center, DiamondRadius * 2.0f, 12, InkColor);
            }
        }

        private void DrawOval(CanvasItem canvas)
        {
            // 기갑: 양 끝이 둥근 궤도 모양
            for (int i = 0; i < oval.Length; i++)
            {
                float angle = Mathf.Tau * i / (oval.Length - 1);
                float side = Mathf.Sign(Mathf.Cos(angle)) * 6.0f;
                oval[i] = new Vector2(Mathf.Cos(angle) * 7.0f + side, Mathf.Sin(angle) * 7.0f);
            }
            canvas.DrawPolyline(oval, InkColor, LineWidth, true);
        }

        private void DrawEchelon(CanvasItem canvas, Echelon echelon, float bottom)
        {
            float middle = bottom - MarkSize * 0.5f;
            if (echelon == Echelon.Team)
            {
                canvas.DrawArc(new Vector2(0.0f, middle), 3.0f, 0.0f, Mathf.Tau, 12, InkColor, 1.4f, true);
                canvas.DrawLine(new Vector2(-4.0f, middle + 4.0f), new Vector2(4.0f, middle - 4.0f), InkColor, 1.4f, true);
                return;
            }
            string marks = EchelonMarks[(int)echelon];
            float left = -(marks.Length - 1) * (MarkSize + 1.5f) * 0.5f;
            for (int i = 0; i < marks.Length; i++)
            {
                Vector2 center = new Vector2(left + i * (MarkSize + 1.5f), middle);
                Vector2 half = new Vector2(MarkSize * 0.5f, MarkSize * 0.5f);
                if (marks[i] == 'X')
                {
                    canvas.DrawLine(center - half, center + half, InkColor, LineWidth, true);
                    half.X = -half.X;
                    canvas.DrawLine(center - half, center + half, InkColor, LineWidth, true);
                }
                if (marks[i] == 'I')
                {
                    half.X = 0.0f;
                    canvas.DrawLine(center - half, center + half, InkColor, LineWidth, true);
                }
                if (marks[i] == '.')
                {
                    canvas.DrawCircle(center, 2.4f, InkColor);
                }
            }
        }
    }
}
