using UnityEngine;
using Verse;

namespace RimAiVinci
{
    // 云库与画廊共用的轻量视觉主题。只做绘制，不持有状态。
    public static class RAVTheme
    {
        public static readonly Color Panel = new Color(0.125f, 0.125f, 0.145f, 1f);
        public static readonly Color PanelAlt = new Color(0.165f, 0.165f, 0.19f, 1f);
        public static readonly Color PanelDeep = new Color(0.085f, 0.085f, 0.10f, 1f);
        public static readonly Color Border = new Color(0.27f, 0.27f, 0.31f, 1f);
        public static readonly Color BorderSoft = new Color(0.21f, 0.21f, 0.24f, 1f);
        public static readonly Color Accent = new Color(0.93f, 0.76f, 0.36f, 1f);
        public static readonly Color AccentSoft = new Color(0.93f, 0.76f, 0.36f, 0.16f);
        public static readonly Color TextMain = new Color(0.93f, 0.93f, 0.94f, 1f);
        public static readonly Color TextMuted = new Color(0.64f, 0.64f, 0.68f, 1f);
        public static readonly Color TextFaint = new Color(0.46f, 0.46f, 0.50f, 1f);
        public static readonly Color Positive = new Color(0.56f, 0.82f, 0.58f, 1f);
        public static readonly Color Danger = new Color(0.90f, 0.46f, 0.46f, 1f);
        public static readonly Color ThumbBg = new Color(0.19f, 0.19f, 0.215f, 1f);

        public static void Fill(Rect rect, Color color)
        {
            Widgets.DrawBoxSolid(rect, color);
        }

        public static void Card(Rect rect, bool hover, bool selected)
        {
            Fill(rect, hover ? PanelAlt : Panel);
            Color edge = selected ? Accent : (hover ? Border : BorderSoft);
            Outline(rect, edge, selected ? 2f : 1f);
        }

        public static void Outline(Rect rect, Color color, float thickness)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public static void HeaderBand(Rect rect, string title, string subtitle, Rect rightArea)
        {
            Fill(rect, PanelDeep);
            Fill(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), AccentSoft);
            Label(new Rect(rect.x + 16f, rect.y + 6f, rightArea.x - rect.x - 24f, 30f), title, GameFont.Medium, TextMain, TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(subtitle))
            {
                Label(new Rect(rect.x + 16f, rect.y + 30f, rightArea.x - rect.x - 24f, 18f), subtitle, GameFont.Tiny, TextMuted, TextAnchor.MiddleLeft);
            }
            Text.Font = GameFont.Small;
        }

        public static void SectionTitle(Rect rect, string text)
        {
            Label(rect, text, GameFont.Tiny, Accent, TextAnchor.MiddleLeft);
        }

        public static void Label(Rect rect, string text, GameFont font, Color color, TextAnchor anchor)
        {
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;
            Text.Font = font;
            Text.Anchor = anchor;
            GUI.color = color;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Anchor = oldAnchor;
            Text.Font = oldFont;
        }

        public static bool Pill(Rect rect, string label, bool selected, bool enabled = true)
        {
            if (!enabled)
            {
                Fill(rect, PanelAlt);
                Label(rect, label, GameFont.Small, TextFaint, TextAnchor.MiddleCenter);
                return false;
            }

            if (selected) Fill(rect, AccentSoft);
            else if (Mouse.IsOver(rect)) Fill(rect, PanelAlt);

            if (selected)
            {
                Fill(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Accent);
            }

            Label(rect, label, GameFont.Small, selected ? Accent : TextMuted, TextAnchor.MiddleCenter);
            return Widgets.ButtonInvisible(rect);
        }

        public static void Badge(Rect rect, string text, Color bg, Color fg)
        {
            Fill(rect, bg);
            Label(rect, text, GameFont.Tiny, fg, TextAnchor.MiddleCenter);
        }

        public static void ProgressBar(Rect rect, float progress)
        {
            progress = Mathf.Clamp01(progress);
            Fill(rect, PanelDeep);
            Outline(rect, BorderSoft, 1f);
            if (progress > 0f)
            {
                Fill(new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * progress, rect.height - 2f), Accent);
            }
        }

        public static void Divider(Rect rect)
        {
            Fill(rect, BorderSoft);
        }

        public static void Shadow(Rect rect)
        {
            Fill(new Rect(rect.x + 3f, rect.y + 3f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.28f));
        }
    }
}
