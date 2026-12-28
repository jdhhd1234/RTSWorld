using Godot;

namespace RTSWorld.UI
{
    // 드래그 선택 상자, 전투 현황, 조작법과 알림.
    public sealed partial class BattleOverlay : Control
    {
        private const float NoticeTime = 2.5f;

        private static readonly Color BoxColor = new Color(0.25f, 0.85f, 1.0f);
        private static readonly Color PanelColor = new Color(0.09f, 0.11f, 0.12f, 0.82f);
        private static readonly Color TextColor = new Color(0.93f, 0.93f, 0.88f);

        private Font font;
        private Rect2 box;
        private bool hasBox;
        private string status = "";
        private string notice = "";
        private float noticeLeft;

        public void Setup(Font textFont)
        {
            font = textFont;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public void ShowBox(Rect2 rect)
        {
            box = rect;
            hasBox = true;
        }

        public void HideBox()
        {
            hasBox = false;
        }

        public void ShowNotice(string text)
        {
            notice = text;
            noticeLeft = NoticeTime;
        }

        public void Refresh(string newStatus, float delta)
        {
            status = newStatus;
            noticeLeft -= delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (hasBox)
            {
                DrawRect(box, new Color(BoxColor, 0.15f));
                DrawRect(box, BoxColor, false, 1.5f);
            }
            if (status.Length == 0)
            {
                return;
            }
            const string Help = "좌클릭·드래그: 병사 선택 (Shift 추가)   우클릭: 이동·공격   F: 커서에 포격 요청   G: 연막탄";
            DrawRect(new Rect2(12.0f, 96.0f, 560.0f, 52.0f), PanelColor);
            DrawString(font, new Vector2(24.0f, 117.0f), status, HorizontalAlignment.Left, -1.0f, 14, TextColor);
            DrawString(font, new Vector2(24.0f, 138.0f), Help, HorizontalAlignment.Left, -1.0f, 12, TextColor);
            if (noticeLeft > 0.0f)
            {
                float width = font.GetStringSize(notice, HorizontalAlignment.Left, -1.0f, 16).X;
                Vector2 start = new Vector2((Size.X - width) * 0.5f, Size.Y - 60.0f);
                DrawRect(new Rect2(start.X - 14.0f, start.Y - 22.0f, width + 28.0f, 32.0f), PanelColor);
                DrawString(font, start, notice, HorizontalAlignment.Left, -1.0f, 16, TextColor);
            }
        }
    }
}
