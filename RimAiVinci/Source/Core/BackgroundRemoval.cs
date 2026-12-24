using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    /// <summary>
    /// 纯本地像素去背景：从四角（或玩家点选的颜色）泛洪填充背景，可选去除封闭背景区与边缘侵蚀。
    /// </summary>
    public static class BackgroundRemoval
    {
        private const float MaxRgbDistance = 441.6729f;

        public static Texture2D Process(Texture2D source, float tolerance, int erodePixels, bool removeEnclosed, bool useCustomColor, Color32 customColor)
        {
            if (source == null) return null;
            int w = source.width, h = source.height;
            if (w <= 0 || h <= 0) return null;

            Color32[] src = source.GetPixels32();
            int n = src.Length;

            List<Color32> bgColors = new List<Color32>();
            if (useCustomColor)
            {
                bgColors.Add(customColor);
            }
            else
            {
                bgColors.Add(CornerColor(src, w, h, 0, 0));
                bgColors.Add(CornerColor(src, w, h, w - 1, 0));
                bgColors.Add(CornerColor(src, w, h, 0, h - 1));
                bgColors.Add(CornerColor(src, w, h, w - 1, h - 1));
            }

            float tol = Mathf.Clamp(tolerance, 0f, 1f);
            float thresholdSq = tol * MaxRgbDistance;
            thresholdSq = thresholdSq * thresholdSq;

            bool[] bg = new bool[n];
            Queue<int> queue = new Queue<int>();
            void TrySeed(int sx, int sy)
            {
                int idx = sy * w + sx;
                if (!bg[idx] && Matches(src[idx], bgColors, thresholdSq))
                {
                    bg[idx] = true;
                    queue.Enqueue(idx);
                }
            }
            void Visit(int idx)
            {
                if (!bg[idx] && Matches(src[idx], bgColors, thresholdSq))
                {
                    bg[idx] = true;
                    queue.Enqueue(idx);
                }
            }
            for (int x = 0; x < w; x++)
            {
                TrySeed(x, 0);
                TrySeed(x, h - 1);
            }
            for (int y = 1; y < h - 1; y++)
            {
                TrySeed(0, y);
                TrySeed(w - 1, y);
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % w, y = idx / w;
                if (x > 0) Visit(idx - 1);
                if (x < w - 1) Visit(idx + 1);
                if (y > 0) Visit(idx - w);
                if (y < h - 1) Visit(idx + w);
            }

            if (removeEnclosed)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!bg[i] && Matches(src[i], bgColors, thresholdSq)) bg[i] = true;
                }
            }

            int erode = Mathf.Clamp(erodePixels, 0, 3);
            if (erode > 0)
            {
                bool[] next = new bool[n];
                for (int pass = 0; pass < erode; pass++)
                {
                    Array.Copy(bg, next, n);
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            int i = row + x;
                            if (bg[i]) continue;
                            bool nearBg = x == 0 || y == 0 || x == w - 1 || y == h - 1
                                || bg[i - 1] || bg[i + 1] || bg[i - w] || bg[i + w];
                            if (nearBg) next[i] = true;
                        }
                    }
                    Array.Copy(next, bg, n);
                }
            }

            Color32[] dst = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                Color32 c = src[i];
                if (bg[i]) c.a = 0;
                dst[i] = c;
            }

            Texture2D result = new Texture2D(w, h, TextureFormat.ARGB32, false);
            result.SetPixels32(dst);
            result.Apply();
            return result;
        }

        private static Color32 CornerColor(Color32[] px, int w, int h, int cx, int cy)
        {
            int r = 0, g = 0, b = 0, cnt = 0;
            for (int dy = 0; dy < 2; dy++)
            {
                for (int dx = 0; dx < 2; dx++)
                {
                    int x = Mathf.Clamp(cx + (cx == 0 ? dx : -dx), 0, w - 1);
                    int y = Mathf.Clamp(cy + (cy == 0 ? dy : -dy), 0, h - 1);
                    Color32 c = px[y * w + x];
                    r += c.r; g += c.g; b += c.b; cnt++;
                }
            }
            if (cnt == 0) return new Color32(255, 255, 255, 255);
            return new Color32((byte)(r / cnt), (byte)(g / cnt), (byte)(b / cnt), 255);
        }

        private static bool Matches(Color32 c, List<Color32> colors, float thresholdSq)
        {
            for (int i = 0; i < colors.Count; i++)
            {
                int dr = c.r - colors[i].r;
                int dg = c.g - colors[i].g;
                int db = c.b - colors[i].b;
                float distSq = dr * dr + dg * dg + db * db;
                if (distSq <= thresholdSq) return true;
            }
            return false;
        }
    }

    public class Dialog_RemoveBackground : Window
    {
        private Texture2D source;
        private Texture2D previewTexture;
        private Action<Texture2D> onApply;
        private Color32[] sourcePixels;

        private float tolerance = 0.12f;
        private int erode = 1;
        private bool removeEnclosed = false;
        private bool useCustomColor = false;
        private Color32 customColor = new Color32(255, 255, 255, 255);
        private bool previewDirty = true;

        public override Vector2 InitialSize => new Vector2(720f, 900f);

        public Dialog_RemoveBackground(Texture2D src, Action<Texture2D> applyCallback)
        {
            this.source = src;
            this.onApply = applyCallback;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = false;
            this.absorbInputAroundWindow = true;
            try { sourcePixels = src != null ? src.GetPixels32() : null; } catch { sourcePixels = null; }
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);
            if (source == null)
            {
                RAVTheme.Label(inRect, "RAV_ShowImage_LoadFail".Translate(), GameFont.Small, RAVTheme.Danger, TextAnchor.MiddleCenter);
                return;
            }

            float side = Mathf.Min(inRect.width - 32f, inRect.height - 176f);
            Rect previewRect = new Rect((inRect.width - side) * 0.5f, 4f, side, side);
            RAVTheme.Fill(previewRect, RAVTheme.ThumbBg);
            Texture2D shown = previewTexture != null ? previewTexture : source;
            Widgets.DrawTextureFitted(previewRect, shown, 1f);

            if (Widgets.ButtonInvisible(previewRect) && sourcePixels != null)
            {
                SampleColorAt(previewRect, shown);
            }

            float y = previewRect.yMax + 8f;
            float w = inRect.width - 32f;

            RAVTheme.Label(new Rect(16f, y, w, 18f), "RAV_BgRemoval_Tolerance".Translate((tolerance * 100f).ToString("F0")), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            y += 18f;
            float newTol = Widgets.HorizontalSlider(new Rect(18f, y, w - 4f, 16f), tolerance, 0.02f, 0.60f);
            if (Mathf.Abs(newTol - tolerance) > 0.001f) { tolerance = newTol; previewDirty = true; }
            y += 20f;

            RAVTheme.Label(new Rect(16f, y, w, 18f), "RAV_BgRemoval_Erode".Translate(erode), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            y += 18f;
            float newErode = Widgets.HorizontalSlider(new Rect(18f, y, w - 4f, 16f), erode, 0f, 3f);
            int roundedErode = Mathf.RoundToInt(newErode);
            if (roundedErode != erode) { erode = roundedErode; previewDirty = true; }
            y += 20f;

            bool prevRemove = removeEnclosed;
            RAVTheme.CheckboxLabeled(new Rect(16f, y, w * 0.55f, 24f), "RAV_BgRemoval_RemoveEnclosed".Translate(), ref removeEnclosed);
            Rect autoBtnRect = new Rect(16f + w * 0.58f, y, w * 0.42f, 24f);
            string colorLabel = useCustomColor
                ? "RAV_BgRemoval_CustomColor".Translate(((int)customColor.r).ToString(), ((int)customColor.g).ToString(), ((int)customColor.b).ToString())
                : "RAV_BgRemoval_AutoCorner".Translate();
            if (useCustomColor)
            {
                if (RAVTheme.ButtonText(autoBtnRect, colorLabel + " | " + "RAV_BgRemoval_ResetColor".Translate(), false, true, GameFont.Tiny))
                {
                    useCustomColor = false;
                    previewDirty = true;
                }
            }
            else
            {
                RAVTheme.Label(autoBtnRect, colorLabel, GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }
            y += 28f;
            if (prevRemove != removeEnclosed) previewDirty = true;

            RAVTheme.Label(new Rect(16f, y, w, 18f), "RAV_BgRemoval_Hint".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            y += 24f;

            float btnW = (w - 12f) / 4f;
            if (RAVTheme.ButtonText(new Rect(16f, y, btnW, 32f), "RAV_BgRemoval_Preview".Translate(), true, true, GameFont.Tiny))
            {
                RefreshPreview();
            }
            if (RAVTheme.ButtonText(new Rect(16f + btnW + 4f, y, btnW, 32f), "RAV_BgRemoval_Reset".Translate(), false, true, GameFont.Tiny))
            {
                if (previewTexture != null) { UnityEngine.Object.Destroy(previewTexture); previewTexture = null; }
                tolerance = 0.12f; erode = 1; removeEnclosed = false; useCustomColor = false;
                previewDirty = true;
            }
            if (RAVTheme.ButtonText(new Rect(16f + (btnW + 4f) * 2f, y, btnW, 32f), "RAV_Cloud_Close".Translate(), false, true, GameFont.Tiny))
            {
                Close();
            }
            if (RAVTheme.ButtonFilled(new Rect(16f + (btnW + 4f) * 3f, y, btnW, 32f), "RAV_BgRemoval_Apply".Translate(), RAVTheme.Accent, RAVTheme.Mat, GameFont.Tiny))
            {
                if (previewDirty || previewTexture == null) RefreshPreview();
                Texture2D result = previewTexture != null ? previewTexture : BackgroundRemoval.Process(source, tolerance, erode, removeEnclosed, useCustomColor, customColor);
                if (result != null)
                {
                    if (result == previewTexture) previewTexture = null; // 交给调用方持有
                    onApply?.Invoke(result);
                }
                Close();
            }
        }

        private void RefreshPreview()
        {
            Texture2D next = BackgroundRemoval.Process(source, tolerance, erode, removeEnclosed, useCustomColor, customColor);
            if (next == null) return;
            if (previewTexture != null) UnityEngine.Object.Destroy(previewTexture);
            previewTexture = next;
            previewDirty = false;
        }

        private void SampleColorAt(Rect previewRect, Texture2D shown)
        {
            if (shown == null || sourcePixels == null) return;
            Vector2 mouse = Event.current.mousePosition;
            if (!previewRect.Contains(mouse)) return;
            int tw = source.width, th = source.height;
            float scale = Mathf.Min(previewRect.width / tw, previewRect.height / th);
            float drawW = tw * scale, drawH = th * scale;
            float offX = previewRect.x + (previewRect.width - drawW) * 0.5f;
            float offY = previewRect.y + (previewRect.height - drawH) * 0.5f;
            float nx = (mouse.x - offX) / drawW;
            float ny = 1f - (mouse.y - offY) / drawH;
            int px = Mathf.Clamp((int)(nx * tw), 0, tw - 1);
            int py = Mathf.Clamp((int)(ny * th), 0, th - 1);
            customColor = sourcePixels[py * tw + px];
            useCustomColor = true;
            previewDirty = true;
        }

        public override void PostClose()
        {
            base.PostClose();
            if (previewTexture != null) { UnityEngine.Object.Destroy(previewTexture); previewTexture = null; }
        }
    }
}
