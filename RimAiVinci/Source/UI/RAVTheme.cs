using UnityEngine;
using Verse;

namespace RimAiVinci
{
    // 画廊与云端艺廊共用的视觉主题：纸上画廊，浅色纸面、墨色文字、赭红点缀。
    // 只做绘制，不持有状态。
    public static class RAVTheme
    {
        // 纸面与墨色
        public static readonly Color Page = new Color(0.918f, 0.894f, 0.847f, 1f);
        public static readonly Color Panel = new Color(0.965f, 0.949f, 0.914f, 1f);
        public static readonly Color PanelAlt = new Color(0.988f, 0.976f, 0.949f, 1f);
        public static readonly Color Mat = new Color(1f, 0.996f, 0.984f, 1f);
        public static readonly Color Ink = new Color(0.145f, 0.129f, 0.114f, 1f);
        public static readonly Color InkSoft = new Color(0.243f, 0.216f, 0.188f, 1f);
        public static readonly Color TextMain = new Color(0.145f, 0.129f, 0.114f, 1f);
        public static readonly Color TextMuted = new Color(0.404f, 0.365f, 0.318f, 1f);
        public static readonly Color TextFaint = new Color(0.553f, 0.510f, 0.455f, 1f);
        public static readonly Color Line = new Color(0.804f, 0.765f, 0.702f, 1f);
        public static readonly Color LineStrong = new Color(0.663f, 0.616f, 0.545f, 1f);

        // 赭红只用于强调与当前状态
        public static readonly Color Accent = new Color(0.549f, 0.220f, 0.157f, 1f);
        public static readonly Color AccentSoft = new Color(0.549f, 0.220f, 0.157f, 0.10f);
        public static readonly Color Positive = new Color(0.216f, 0.396f, 0.278f, 1f);
        public static readonly Color Danger = new Color(0.616f, 0.161f, 0.129f, 1f);
        public static readonly Color ThumbBg = new Color(0.976f, 0.969f, 0.953f, 1f);

        public static void Fill(Rect rect, Color color)
        {
            Widgets.DrawBoxSolid(rect, color);
        }

        public static void Outline(Rect rect, Color color, float thickness)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public static void Shadow(Rect rect)
        {
            Fill(new Rect(rect.x + 2f, rect.y + 3f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.10f));
        }

        // 纸面卡片：浅纸 + 细边 + 轻投影
        public static void Card(Rect rect, bool hover, bool selected)
        {
            Shadow(rect);
            Fill(rect, hover ? PanelAlt : Panel);
            Color edge = selected ? Accent : (hover ? LineStrong : Line);
            Outline(rect, edge, selected ? 2f : 1f);
        }

        // 画框：白卡纸 + 细墨线，图片占内区
        public static Rect Frame(Rect outer, float matInset)
        {
            Shadow(outer);
            Fill(outer, Mat);
            Outline(outer, LineStrong, 1f);
            Rect inner = outer.ContractedBy(matInset);
            Outline(inner, new Color(0f, 0f, 0f, 0.18f), 1f);
            return inner.ContractedBy(1f);
        }

        public static void HeaderBand(Rect rect, string title, string subtitle, Rect rightArea)
        {
            Fill(rect, Page);
            Fill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), LineStrong);

            float textWidth = Mathf.Max(120f, rightArea.x - rect.x - 26f);
            Fill(new Rect(rect.x + 2f, rect.y + 9f, 3f, 28f), Accent);
            Label(new Rect(rect.x + 12f, rect.y + 6f, textWidth, 32f), title, GameFont.Medium, Ink, TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(subtitle))
            {
                Label(new Rect(rect.x + 13f, rect.y + 35f, textWidth, 18f), subtitle, GameFont.Tiny, TextMuted, TextAnchor.MiddleLeft);
            }
            Text.Font = GameFont.Small;
        }

        // 小标题：赭红短竖线 + 灰字
        public static void SectionTitle(Rect rect, string text)
        {
            Fill(new Rect(rect.x, rect.y + 5f, 2f, rect.height - 10f), Accent);
            Label(new Rect(rect.x + 8f, rect.y, rect.width - 8f, rect.height), text, GameFont.Tiny, TextMuted, TextAnchor.MiddleLeft);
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

        // 主题按钮：primary 为墨底纸字，普通为纸底墨字
        public static bool ButtonText(Rect rect, string label, bool primary = false, bool enabled = true)
        {
            if (enabled)
            {
                bool hover = Mouse.IsOver(rect);
                if (primary)
                {
                    Fill(rect, hover ? InkSoft : Ink);
                    Label(rect, label, GameFont.Small, Mat, TextAnchor.MiddleCenter);
                }
                else
                {
                    Fill(rect, hover ? PanelAlt : Panel);
                    Outline(rect, hover ? LineStrong : Line, 1f);
                    Label(rect, label, GameFont.Small, Ink, TextAnchor.MiddleCenter);
                }
            }
            else
            {
                Fill(rect, Panel);
                Outline(rect, Line, 1f);
                Label(rect, label, GameFont.Small, TextFaint, TextAnchor.MiddleCenter);
            }
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // 画廊导航：选中为墨色字 + 赭红下划线
        public static bool Tab(Rect rect, string label, bool selected)
        {
            if (selected)
            {
                Label(rect, label, GameFont.Small, Ink, TextAnchor.MiddleCenter);
                Fill(new Rect(rect.x + rect.width * 0.28f, rect.yMax - 3f, rect.width * 0.44f, 3f), Accent);
            }
            else
            {
                Label(rect, label, GameFont.Small, Mouse.IsOver(rect) ? Ink : TextMuted, TextAnchor.MiddleCenter);
            }
            return Widgets.ButtonInvisible(rect);
        }

        public static bool Pill(Rect rect, string label, bool selected, bool enabled = true)
        {
            if (!enabled)
            {
                Fill(rect, Panel);
                Outline(rect, Line, 1f);
                Label(rect, label, GameFont.Small, TextFaint, TextAnchor.MiddleCenter);
                return false;
            }

            if (selected)
            {
                Fill(rect, InkSoft);
                Label(rect, label, GameFont.Small, Mat, TextAnchor.MiddleCenter);
            }
            else
            {
                if (Mouse.IsOver(rect)) Fill(rect, PanelAlt);
                else Fill(rect, Panel);
                Outline(rect, Mouse.IsOver(rect) ? LineStrong : Line, 1f);
                Label(rect, label, GameFont.Small, TextMuted, TextAnchor.MiddleCenter);
            }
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
            Fill(rect, Panel);
            Outline(rect, LineStrong, 1f);
            if (progress > 0f)
            {
                Fill(new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * progress, rect.height - 2f), InkSoft);
            }
        }

        public static void Divider(Rect rect)
        {
            Fill(rect, Line);
        }
    }
}
