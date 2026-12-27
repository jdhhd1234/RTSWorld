using System;
using Godot;
using RTSWorld.World;

namespace RTSWorld.UI
{
    // 현재 LOD, 커서 좌표, 축척, 조작법, 지도 저작권을 표시한다.
    public sealed partial class Hud : Control
    {
        private const float MaxBarWidth = 220.0f;

        private static readonly string[] LevelNames =
        {
            "LOD0  전략 광역지도 · 집단군 / 군단",
            "LOD1  지역 지도 · 사단 / 여단",
            "LOD2  국지 지도 · 대대",
            "LOD3  3D 전술화면 · 중대 / 소대 / 분대 / 조",
        };
        private static readonly Color TextColor = new Color(0.93f, 0.93f, 0.88f);
        private static readonly Color PanelColor = new Color(0.09f, 0.11f, 0.12f, 0.82f);

        private Font font;
        private string message = "";
        private DetailLevel level;
        private string position = "";
        private string statistics = "";
        private double metersPerPixel = 1.0;

        public void Setup(Font textFont)
        {
            font = textFont;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
        }

        public void ShowError(string text)
        {
            message = text;
            QueueRedraw();
        }

        public void Refresh(DetailLevel newLevel, string newPosition, string newStatistics, double newMetersPerPixel)
        {
            level = newLevel;
            position = newPosition;
            statistics = newStatistics;
            metersPerPixel = newMetersPerPixel;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (font == null)
            {
                return;
            }
            if (message.Length > 0)
            {
                DrawRect(new Rect2(Vector2.Zero, Size), PanelColor);
                DrawMultilineString(font, new Vector2(60.0f, Size.Y * 0.4f), message, HorizontalAlignment.Left, Size.X - 120.0f, 20, -1, TextColor);
                return;
            }
            DrawRect(new Rect2(12.0f, 12.0f, 560.0f, 78.0f), PanelColor);
            DrawString(font, new Vector2(24.0f, 36.0f), LevelNames[(int)level], HorizontalAlignment.Left, -1.0f, 16, TextColor);
            DrawString(font, new Vector2(24.0f, 58.0f), position, HorizontalAlignment.Left, -1.0f, 13, TextColor);
            DrawString(font, new Vector2(24.0f, 78.0f), statistics, HorizontalAlignment.Left, -1.0f, 13, TextColor);
            DrawScaleBar();
            DrawBottomText();
        }

        private void DrawBottomText()
        {
            const string Help = "휠: 확대/축소   우클릭 드래그·WASD: 이동   1~4: LOD 바로가기   5: 가까운 군사기지   6: 가까운 병사";
            const string Credit = "© OpenStreetMap contributors · Protomaps · Natural Earth";
            float width = font.GetStringSize(Credit, HorizontalAlignment.Left, -1.0f, 12).X;
            DrawRect(new Rect2(0.0f, Size.Y - 24.0f, Size.X, 24.0f), PanelColor);
            DrawString(font, new Vector2(12.0f, Size.Y - 7.0f), Help, HorizontalAlignment.Left, -1.0f, 12, TextColor);
            DrawString(font, new Vector2(Size.X - width - 12.0f, Size.Y - 7.0f), Credit, HorizontalAlignment.Left, -1.0f, 12, TextColor);
        }

        private void DrawScaleBar()
        {
            // 1, 2, 5 × 10ⁿ 미터 중 막대에 들어가는 가장 큰 값
            double limit = metersPerPixel * MaxBarWidth;
            double unit = Math.Pow(10.0, Math.Floor(Math.Log10(limit)));
            double length = unit;
            if (unit * 2.0 <= limit)
            {
                length = unit * 2.0;
            }
            if (unit * 5.0 <= limit)
            {
                length = unit * 5.0;
            }
            string label = $"{length:0} m";
            if (length >= 1000.0)
            {
                label = $"{length / 1000.0:N0} km";
            }
            float width = (float)(length / metersPerPixel);
            Vector2 start = new Vector2(Size.X - width - 24.0f, Size.Y - 44.0f);
            DrawRect(new Rect2(start.X - 10.0f, start.Y - 24.0f, width + 20.0f, 34.0f), PanelColor);
            DrawLine(start, start + new Vector2(width, 0.0f), TextColor, 3.0f);
            DrawString(font, start + new Vector2(0.0f, -7.0f), label, HorizontalAlignment.Center, width, 13, TextColor);
        }
    }
}
