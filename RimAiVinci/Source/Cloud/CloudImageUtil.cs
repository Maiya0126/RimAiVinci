using System;
using UnityEngine;

namespace RimAiVinci
{
    // 把本地立绘压成云端用的方形图：
    // 不透明图走 JPEG（体积小），带透明的图走 PNG（保留 alpha）。
    public static class CloudImageUtil
    {
        public const int ThumbSize = 320;
        public const int PreviewSize = 512;

        public static byte[] EncodeThumb(Texture2D src, bool keepAlpha, out string error)
        {
            return keepAlpha
                ? EncodeSquarePngUnderLimit(src, ThumbSize, 128 * 1024, out error)
                : EncodeSquareJpegUnderLimit(src, ThumbSize, 64 * 1024, out error);
        }

        public static byte[] EncodePreview(Texture2D src, bool keepAlpha, out string error)
        {
            return keepAlpha
                ? EncodeSquarePngUnderLimit(src, PreviewSize, 450 * 1024, out error)
                : EncodeSquareJpegUnderLimit(src, PreviewSize, 120 * 1024, out error);
        }

        public static bool HasTransparency(Texture2D src)
        {
            if (src == null) return false;
            try
            {
                Color32[] pixels = src.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a < 250) return true;
                }
            }
            catch { }
            return false;
        }

        private static byte[] EncodeSquareJpegUnderLimit(Texture2D src, int size, int maxBytes, out string error)
        {
            error = null;
            int[] qualities = new int[] { 86, 80, 74, 68, 60, 52 };
            byte[] last = null;
            for (int i = 0; i < qualities.Length; i++)
            {
                byte[] bytes = EncodeJpeg(src, size, qualities[i], out error);
                if (bytes == null) return null;
                last = bytes;
                if (bytes.Length <= maxBytes) return bytes;
            }
            return last;
        }

        private static byte[] EncodeSquarePngUnderLimit(Texture2D src, int size, int maxBytes, out string error)
        {
            error = null;
            int[] sizes = new int[] { size, Mathf.RoundToInt(size * 0.84f), Mathf.RoundToInt(size * 0.7f), Mathf.RoundToInt(size * 0.56f) };
            byte[] last = null;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte[] bytes = EncodePng(src, sizes[i], out error);
                if (bytes == null) return null;
                last = bytes;
                if (bytes.Length <= maxBytes) return bytes;
            }
            return last;
        }

        private static byte[] EncodeJpeg(Texture2D src, int size, int quality, out string error)
        {
            Color32[] pixels = ResizeSquare(src, size, false, out error);
            if (pixels == null) return null;

            Texture2D tmp = new Texture2D(size, size, TextureFormat.RGB24, false);
            tmp.SetPixels32(pixels);
            tmp.Apply();
            byte[] jpg = tmp.EncodeToJPG(quality);
            UnityEngine.Object.Destroy(tmp);

            if (jpg == null || jpg.Length == 0)
            {
                error = "encode_failed";
                return null;
            }
            return jpg;
        }

        private static byte[] EncodePng(Texture2D src, int size, out string error)
        {
            Color32[] pixels = ResizeSquare(src, size, true, out error);
            if (pixels == null) return null;

            Texture2D tmp = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tmp.SetPixels32(pixels);
            tmp.Apply();
            byte[] png = tmp.EncodeToPNG();
            UnityEngine.Object.Destroy(tmp);

            if (png == null || png.Length == 0)
            {
                error = "encode_failed";
                return null;
            }
            return png;
        }

        private static Color32[] ResizeSquare(Texture2D src, int size, bool keepAlpha, out string error)
        {
            error = null;
            if (src == null)
            {
                error = "no_texture";
                return null;
            }
            if (src.width < 8 || src.height < 8)
            {
                error = "texture_too_small";
                return null;
            }

            try
            {
                Color32[] source = src.GetPixels32();
                int sw = src.width;
                int sh = src.height;
                int side = Mathf.Min(sw, sh);
                int ox = (sw - side) / 2;
                int oy = (sh - side) / 2;

                Color32[] dst = new Color32[size * size];
                float step = (float)side / (float)size;

                for (int y = 0; y < size; y++)
                {
                    float fy = oy + (y + 0.5f) * step - 0.5f;
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, sh - 1);
                    int y1 = Mathf.Clamp(y0 + 1, 0, sh - 1);
                    float ty = Mathf.Clamp01(fy - y0);

                    for (int x = 0; x < size; x++)
                    {
                        float fx = ox + (x + 0.5f) * step - 0.5f;
                        int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, sw - 1);
                        int x1 = Mathf.Clamp(x0 + 1, 0, sw - 1);
                        float tx = Mathf.Clamp01(fx - x0);

                        Color32 c00 = source[y0 * sw + x0];
                        Color32 c10 = source[y0 * sw + x1];
                        Color32 c01 = source[y1 * sw + x0];
                        Color32 c11 = source[y1 * sw + x1];

                        float r = Mathf.Lerp(Mathf.Lerp(c00.r, c10.r, tx), Mathf.Lerp(c01.r, c11.r, tx), ty);
                        float g = Mathf.Lerp(Mathf.Lerp(c00.g, c10.g, tx), Mathf.Lerp(c01.g, c11.g, tx), ty);
                        float b = Mathf.Lerp(Mathf.Lerp(c00.b, c10.b, tx), Mathf.Lerp(c01.b, c11.b, tx), ty);

                        if (keepAlpha)
                        {
                            float a = Mathf.Lerp(Mathf.Lerp(c00.a, c10.a, tx), Mathf.Lerp(c01.a, c11.a, tx), ty);
                            dst[y * size + x] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(a), 0, 255));
                        }
                        else
                        {
                            float a = Mathf.Lerp(Mathf.Lerp(c00.a, c10.a, tx), Mathf.Lerp(c01.a, c11.a, tx), ty) / 255f;
                            dst[y * size + x] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(r * a + 255f * (1f - a)), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(g * a + 255f * (1f - a)), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(b * a + 255f * (1f - a)), 0, 255),
                                255);
                        }
                    }
                }
                return dst;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }
    }
}
