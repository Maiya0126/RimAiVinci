using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;
using RimWorld;

namespace RimAiVinci
{
    // 画廊与云端艺廊共用的视觉主题：纸上画廊，浅色纸面、墨色文字、赭红点缀。
    // 只做绘制，不持有状态。
    public static class RAVTheme
    {
        // 纸面与墨色
        public static readonly Color Page = new Color(0.878f, 0.851f, 0.800f, 1f);
        public static readonly Color Panel = new Color(0.937f, 0.918f, 0.878f, 1f);
        public static readonly Color PanelAlt = new Color(0.965f, 0.949f, 0.914f, 1f);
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

        // 圆角贴图：按尺寸缓存，SDF 采样做抗锯齿
        private static readonly Dictionary<string, Texture2D> roundCache = new Dictionary<string, Texture2D>();

        private static Texture2D RoundTexture(int width, int height, float radius)
        {
            width = Mathf.Max(2, width);
            height = Mathf.Max(2, height);
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(width, height) * 0.5f);
            string key = width + "x" + height + "r" + Mathf.RoundToInt(radius * 10f);

            Texture2D cached;
            if (roundCache.TryGetValue(key, out cached) && cached != null) return cached;

            if (roundCache.Count > 320)
            {
                foreach (Texture2D old in roundCache.Values) if (old != null) Object.Destroy(old);
                roundCache.Clear();
            }

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f - halfW;
                    float py = y + 0.5f - halfH;
                    float qx = Mathf.Abs(px) - (halfW - radius);
                    float qy = Mathf.Abs(py) - (halfH - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float dist = Mathf.Min(Mathf.Max(qx, qy), 0f) + outside - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            roundCache[key] = tex;
            return tex;
        }

        public static void FillRound(Rect rect, Color color, float radius = 6f)
        {
            if (rect.width < 1f || rect.height < 1f) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, RoundTexture(Mathf.RoundToInt(rect.width), Mathf.RoundToInt(rect.height), radius));
            GUI.color = old;
        }

        // 圆角描边：先铺边色，再在内侧铺填充色
        public static void RoundOutline(Rect rect, Color border, Color fill, float radius = 6f, float thickness = 1f)
        {
            FillRound(rect, border, radius);
            FillRound(rect.ContractedBy(thickness), fill, Mathf.Max(0f, radius - thickness));
        }

        // 主题按钮：primary 为墨底纸字，普通为纸底墨字，均为圆角
        public static bool ButtonText(Rect rect, string label, bool primary = false, bool enabled = true, GameFont font = GameFont.Small)
        {
            if (enabled)
            {
                bool hover = Mouse.IsOver(rect);
                if (primary)
                {
                    FillRound(rect, hover ? InkSoft : Ink);
                    Label(rect, label, font, Mat, TextAnchor.MiddleCenter);
                }
                else
                {
                    RoundOutline(rect, hover ? LineStrong : Line, hover ? PanelAlt : Panel);
                    Label(rect, label, font, Ink, TextAnchor.MiddleCenter);
                }
            }
            else
            {
                RoundOutline(rect, Line, Panel);
                Label(rect, label, font, TextFaint, TextAnchor.MiddleCenter);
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
            float radius = Mathf.Min(rect.height * 0.5f, 12f);
            if (!enabled)
            {
                RoundOutline(rect, Line, Panel, radius);
                Label(rect, label, GameFont.Small, TextFaint, TextAnchor.MiddleCenter);
                return false;
            }

            if (selected)
            {
                FillRound(rect, InkSoft, radius);
                Label(rect, label, GameFont.Small, Mat, TextAnchor.MiddleCenter);
            }
            else
            {
                RoundOutline(rect, Mouse.IsOver(rect) ? LineStrong : Line, Mouse.IsOver(rect) ? PanelAlt : Panel, radius);
                Label(rect, label, GameFont.Small, TextMuted, TextAnchor.MiddleCenter);
            }
            return Widgets.ButtonInvisible(rect);
        }

        public static void Badge(Rect rect, string text, Color bg, Color fg)
        {
            FillRound(rect, bg, 4f);
            Label(rect, text, GameFont.Tiny, fg, TextAnchor.MiddleCenter);
        }

        public static void ProgressBar(Rect rect, float progress)
        {
            progress = Mathf.Clamp01(progress);
            RoundOutline(rect, LineStrong, Panel, 4f);
            if (progress > 0f)
            {
                FillRound(new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * progress, rect.height - 2f), InkSoft, 3f);
            }
        }

        // 语义按钮：赭红、墨绿等实底 + 纸白字，用于主要动作与状态
        public static bool ButtonFilled(Rect rect, string label, Color background, Color foreground, GameFont font = GameFont.Small, bool enabled = true)
        {
            if (enabled)
            {
                Color bg = Mouse.IsOver(rect) ? Blend(background, Color.white, 0.12f) : background;
                FillRound(rect, bg);
                Label(rect, label, font, foreground, TextAnchor.MiddleCenter);
            }
            else
            {
                RoundOutline(rect, Line, Panel);
                Label(rect, label, font, TextFaint, TextAnchor.MiddleCenter);
            }
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // 选中态切换按钮：选中为赭红底纸字，未选为纸底墨字
        public static bool Toggle(Rect rect, string label, bool selected, GameFont font = GameFont.Small)
        {
            if (selected) return ButtonFilled(rect, label, Accent, Mat, font);
            return ButtonText(rect, label, false, true, font);
        }

        // 纸面单选：自绘圆点，选中赭红，避开原版硬编码白字白点
        public static bool RadioLabeled(Rect rect, string label, bool chosen, GameFont font = GameFont.Small)
        {
            Rect circle = new Rect(rect.x, rect.y + (rect.height - 14f) * 0.5f, 14f, 14f);
            if (chosen)
            {
                FillRound(circle, Accent, 7f);
                FillRound(circle.ContractedBy(4f), Mat, 4f);
            }
            else
            {
                RoundOutline(circle, LineStrong, PanelAlt, 7f);
            }
            Label(new Rect(circle.xMax + 8f, rect.y, rect.width - 22f, rect.height), label, font, chosen ? Accent : Ink, TextAnchor.MiddleLeft);

            if (Widgets.ButtonInvisible(rect))
            {
                if (!chosen) SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                return true;
            }
            return false;
        }

        // 纸面勾选框：勾为绿色，叉为红色
        public static void CheckboxLabeled(Rect rect, string label, ref bool value, GameFont font = GameFont.Small)
        {
            Label(new Rect(rect.x, rect.y, rect.width - 26f, rect.height), label, font, Ink, TextAnchor.MiddleLeft);

            Rect box = new Rect(rect.xMax - 20f, rect.y + (rect.height - 18f) * 0.5f, 18f, 18f);
            RoundOutline(box, Mouse.IsOver(rect) ? LineStrong : Line, PanelAlt, 3f);

            if (value)
            {
                Widgets.DrawLine(new Vector2(box.x + 3.5f, box.y + 9f), new Vector2(box.x + 7f, box.yMax - 4.5f), Positive, 1.1f);
                Widgets.DrawLine(new Vector2(box.x + 7f, box.yMax - 4.5f), new Vector2(box.xMax - 3.5f, box.y + 4.5f), Positive, 1.1f);
            }
            else
            {
                Widgets.DrawLine(new Vector2(box.x + 5f, box.y + 5f), new Vector2(box.xMax - 5f, box.yMax - 5f), Danger, 0.9f);
                Widgets.DrawLine(new Vector2(box.x + 5f, box.yMax - 5f), new Vector2(box.xMax - 5f, box.y + 5f), Danger, 0.9f);
            }

            if (Widgets.ButtonInvisible(rect))
            {
                value = !value;
                if (value) SoundDefOf.Checkbox_TurnedOn.PlayOneShotOnCamera();
                else SoundDefOf.Checkbox_TurnedOff.PlayOneShotOnCamera();
            }
        }

        private static Color Blend(Color a, Color b, float t)
        {
            return new Color(Mathf.Lerp(a.r, b.r, t), Mathf.Lerp(a.g, b.g, t), Mathf.Lerp(a.b, b.b, t), a.a);
        }

        public static void Divider(Rect rect)
        {
            Fill(rect, Line);
        }

        // 纸面文本框：默认真色 TextArea 是深底白字，浅色主题必须换皮
        private static readonly Dictionary<string, GUIStyle> textAreaStyles = new Dictionary<string, GUIStyle>();

        public static string PaperTextArea(Rect rect, string text, bool readOnly = false, GameFont font = GameFont.Small)
        {
            GameFont oldFont = Text.Font;
            Text.Font = font;
            string key = font + (readOnly ? "_ro" : "_ed");

            GUIStyle style;
            if (!textAreaStyles.TryGetValue(key, out style) || style == null)
            {
                style = new GUIStyle(readOnly ? Text.CurTextAreaReadOnlyStyle : Text.CurTextAreaStyle);
                style.normal.background = null;
                style.focused.background = null;
                style.hover.background = null;
                style.active.background = null;
                style.border = new RectOffset(0, 0, 0, 0);
                style.padding = new RectOffset(6, 6, 4, 4);
                style.normal.textColor = Ink;
                style.focused.textColor = Ink;
                style.hover.textColor = Ink;
                style.active.textColor = Ink;
                textAreaStyles[key] = style;
            }

            RoundOutline(rect, Line, PanelAlt, 4f);
            Color oldColor = GUI.color;
            GUI.color = Color.white;
            string result = GUI.TextArea(rect.ContractedBy(4f), text, style);
            GUI.color = oldColor;
            Text.Font = oldFont;
            return result;
        }

        // 纸面单行输入框：与 PaperTextArea 同一套浅底墨字样式
        private static readonly Dictionary<string, GUIStyle> textFieldStyles = new Dictionary<string, GUIStyle>();

        public static string PaperTextField(Rect rect, string text, GameFont font = GameFont.Small)
        {
            GameFont oldFont = Text.Font;
            Text.Font = font;
            string key = font.ToString();

            GUIStyle style;
            if (!textFieldStyles.TryGetValue(key, out style) || style == null)
            {
                style = new GUIStyle(GUI.skin.textField);
                style.normal.background = null;
                style.focused.background = null;
                style.hover.background = null;
                style.active.background = null;
                style.border = new RectOffset(0, 0, 0, 0);
                style.padding = new RectOffset(6, 6, 4, 4);
                style.normal.textColor = Ink;
                style.focused.textColor = Ink;
                style.hover.textColor = Ink;
                style.active.textColor = Ink;
                textFieldStyles[key] = style;
            }

            RoundOutline(rect, Line, PanelAlt, 4f);
            Color oldColor = GUI.color;
            GUI.color = Color.white;
            string result = GUI.TextField(rect.ContractedBy(4f), text ?? "", style);
            GUI.color = oldColor;
            Text.Font = oldFont;
            return result;
        }
    }
}
