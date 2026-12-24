using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    /// <summary>
    /// 从图片反推标签：调用 OpenAI 兼容的视觉模型 chat/completions，返回 JSON {positive:[],negative:[]}。
    /// 端点规范化遵守项目 API 规则：完整端点保持、版本目录补 /chat/completions、仅域名补 /v1/chat/completions。
    /// </summary>
    public static class TagExtractor
    {
        public const int PositiveLimit = 20;
        public const int NegativeLimit = 15;
        private const int SingleTagMaxLength = 60;

        private static readonly HttpClient client = new HttpClient(new HttpClientHandler { UseCookies = false });

        static TagExtractor()
        {
            client.Timeout = TimeSpan.FromSeconds(120);
        }

        public class Result
        {
            public bool success;
            public string positive = "";
            public string negative = "";
            public string errorType = "";
            public string errorDetail = "";
            public int statusCode;
        }

        public static string NormalizeChatEndpointUrl(string rawUrl)
        {
            string source = rawUrl;
            if (string.IsNullOrWhiteSpace(source) && RimAiVinciMod.settings != null)
                source = RimAiVinciMod.settings.apiUrl;
            if (string.IsNullOrWhiteSpace(source))
                return "https://api.siliconflow.cn/v1/chat/completions";

            string url = source.Trim().TrimEnd('/');
            string lower = url.ToLowerInvariant();

            if (lower.EndsWith("/chat/completions")) return url;
            if (lower.EndsWith("/completions"))
                return url.Substring(0, url.Length - "/completions".Length) + "/chat/completions";
            if (lower.EndsWith("/images/generations"))
                return url.Substring(0, url.Length - "/images/generations".Length) + "/chat/completions";
            if (lower.EndsWith("/images/edits"))
                return url.Substring(0, url.Length - "/images/edits".Length) + "/chat/completions";

            string[] versionSuffixes = { "/v1", "/v2", "/v3", "/v4", "/v1beta", "/openai", "/api/paas", "/api/paas/v4" };
            foreach (string suffix in versionSuffixes)
            {
                if (lower.EndsWith(suffix)) return url + "/chat/completions";
            }

            Uri uri;
            if (Uri.TryCreate(url, UriKind.Absolute, out uri) && string.IsNullOrEmpty(uri.AbsolutePath.Trim('/')))
                return url + "/v1/chat/completions";

            return url + "/chat/completions";
        }

        private static string ResolveApiKey()
        {
            var s = RimAiVinciMod.settings;
            if (s == null) return "";
            if (!string.IsNullOrEmpty(s.tagExtractorApiKey)) return s.tagExtractorApiKey;
            return s.apiKey ?? "";
        }

        public static void ExtractTagsFromTexture(Texture2D tex, Action<Result> callback)
        {
            if (tex == null)
            {
                callback?.Invoke(new Result { success = false, errorType = "NoImage" });
                return;
            }
            var s = RimAiVinciMod.settings;
            if (s == null || string.IsNullOrWhiteSpace(s.tagExtractorModel))
            {
                callback?.Invoke(new Result { success = false, errorType = "NoModel" });
                return;
            }

            string endpoint = NormalizeChatEndpointUrl(s.tagExtractorApiUrl);
            string apiKey = ResolveApiKey();
            string model = s.tagExtractorModel.Trim();

            byte[] pngBytes;
            try
            {
                pngBytes = EncodeForVision(tex);
            }
            catch (Exception ex)
            {
                callback?.Invoke(new Result { success = false, errorType = "Encode", errorDetail = ex.Message });
                return;
            }
            if (pngBytes == null || pngBytes.Length == 0)
            {
                callback?.Invoke(new Result { success = false, errorType = "Encode" });
                return;
            }

            string base64 = Convert.ToBase64String(pngBytes);
            string body = BuildRequestBody(model, base64);
            Log.Message("[RimAiVinci] TagExtractor request: " + endpoint + " model=" + model);

            Task.Run(async () =>
            {
                Result result;
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                    request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                    if (!string.IsNullOrEmpty(apiKey))
                        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + apiKey);
                    HttpResponseMessage response = await client.SendAsync(request);
                    string responseBody = await response.Content.ReadAsStringAsync();
                    if (response.IsSuccessStatusCode)
                    {
                        result = ParseResponse(responseBody);
                    }
                    else
                    {
                        Log.Warning("[RimAiVinci] TagExtractor HTTP " + (int)response.StatusCode + ": " + responseBody);
                        result = new Result
                        {
                            success = false,
                            statusCode = (int)response.StatusCode,
                            errorType = (int)response.StatusCode == 405 ? "Http405" : "Http",
                            errorDetail = (int)response.StatusCode + " " + response.ReasonPhrase
                        };
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] TagExtractor error: " + ex.ToString());
                    result = new Result { success = false, errorType = "Network", errorDetail = ex.Message };
                }

                LongEventHandler.QueueLongEvent(() => callback?.Invoke(result), "RimAiVinci_TagExtracting", false, null);
            });
        }

        private static byte[] EncodeForVision(Texture2D tex)
        {
            const int maxSide = 512;
            int sw = tex.width, sh = tex.height;
            float scale = Mathf.Min(1f, (float)maxSide / Mathf.Max(1, sw), (float)maxSide / Mathf.Max(1, sh));
            int tw = Mathf.Max(1, Mathf.RoundToInt(sw * scale));
            int th = Mathf.Max(1, Mathf.RoundToInt(sh * scale));

            RenderTexture prev = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                Texture2D resized = new Texture2D(tw, th, TextureFormat.RGB24, false);
                resized.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
                resized.Apply();
                byte[] png = resized.EncodeToPNG();
                UnityEngine.Object.Destroy(resized);
                return png;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static string BuildRequestBody(string model, string base64Png)
        {
            const string prompt = "Look at this portrait image and extract reusable text-to-image prompt tags. "
                + "Describe art style, framing, character features, clothing, colors, lighting and rendering. "
                + "Reply with JSON only, no markdown and no extra words, exact format: "
                + "{\"positive\":[\"tag1\",\"tag2\"],\"negative\":[\"tag1\",\"tag2\"]}. "
                + "positive: up to 20 short English tags describing what is in the image. "
                + "negative: up to 15 short English tags describing flaws or unwanted elements to avoid when reproducing this style. "
                + "Keep every tag short, lowercase, comma-free.";
            string dataUrl = "data:image/png;base64," + base64Png;
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"model\":\"").Append(EscapeJson(model)).Append("\",");
            sb.Append("\"temperature\":0.2,");
            sb.Append("\"stream\":false,");
            sb.Append("\"messages\":[{\"role\":\"user\",\"content\":[");
            sb.Append("{\"type\":\"text\",\"text\":\"").Append(EscapeJson(prompt)).Append("\"},");
            sb.Append("{\"type\":\"image_url\",\"image_url\":{\"url\":\"").Append(EscapeJson(dataUrl)).Append("\"}}");
            sb.Append("]}]}");
            return sb.ToString();
        }

        private static Result ParseResponse(string responseBody)
        {
            try
            {
                string content = ExtractContentField(responseBody);
                if (string.IsNullOrEmpty(content))
                    return new Result { success = false, errorType = "Parse", errorDetail = "Empty content" };

                string json = ExtractJsonObject(content);
                if (string.IsNullOrEmpty(json))
                    return new Result { success = false, errorType = "Parse", errorDetail = "No JSON object found" };

                List<string> positive = ExtractStringArray(json, "positive", PositiveLimit);
                List<string> negative = ExtractStringArray(json, "negative", NegativeLimit);
                if (positive.Count == 0 && negative.Count == 0)
                    return new Result { success = false, errorType = "Parse", errorDetail = "No tags parsed" };

                return new Result
                {
                    success = true,
                    positive = string.Join(", ", positive.ToArray()),
                    negative = string.Join(", ", negative.ToArray())
                };
            }
            catch (Exception ex)
            {
                return new Result { success = false, errorType = "Parse", errorDetail = ex.Message };
            }
        }

        private static string ExtractContentField(string responseBody)
        {
            int idx = responseBody.IndexOf("\"content\"", StringComparison.Ordinal);
            if (idx < 0) return null;
            int colon = responseBody.IndexOf(':', idx + 9);
            if (colon < 0) return null;
            int p = colon + 1;
            while (p < responseBody.Length && char.IsWhiteSpace(responseBody[p])) p++;
            if (p >= responseBody.Length) return null;
            if (responseBody[p] == '"')
            {
                return ReadJsonString(responseBody, p + 1, out _);
            }
            // 兼容 content 为数组的情况：找其中第一个 text 字段
            int textIdx = responseBody.IndexOf("\"text\"", p, StringComparison.Ordinal);
            if (textIdx >= 0)
            {
                int c2 = responseBody.IndexOf(':', textIdx + 6);
                if (c2 > 0)
                {
                    int p2 = c2 + 1;
                    while (p2 < responseBody.Length && char.IsWhiteSpace(responseBody[p2])) p2++;
                    if (p2 < responseBody.Length && responseBody[p2] == '"')
                        return ReadJsonString(responseBody, p2 + 1, out _);
                }
            }
            return null;
        }

        private static string ExtractJsonObject(string content)
        {
            string c = content.Trim();
            if (c.StartsWith("```"))
            {
                int nl = c.IndexOf('\n');
                if (nl >= 0) c = c.Substring(nl + 1);
                int fence = c.LastIndexOf("```", StringComparison.Ordinal);
                if (fence >= 0) c = c.Substring(0, fence);
                c = c.Trim();
            }
            int start = c.IndexOf('{');
            int end = c.LastIndexOf('}');
            if (start < 0 || end <= start) return null;
            return c.Substring(start, end - start + 1);
        }

        private static List<string> ExtractStringArray(string json, string fieldName, int limit)
        {
            List<string> list = new List<string>();
            string key = "\"" + fieldName + "\"";
            int idx = json.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return list;
            int colon = json.IndexOf(':', idx + key.Length);
            if (colon < 0) return list;
            int p = colon + 1;
            while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
            if (p >= json.Length) return list;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (json[p] == '[')
            {
                p++;
                while (p < json.Length && list.Count < limit)
                {
                    while (p < json.Length && char.IsWhiteSpace(json[p])) p++;
                    if (p >= json.Length || json[p] == ']') break;
                    if (json[p] == ',') { p++; continue; }
                    if (json[p] != '"') { p++; continue; }
                    string raw = ReadJsonString(json, p + 1, out int next);
                    p = next;
                    AddCleanTag(list, seen, raw, limit);
                }
            }
            else if (json[p] == '"')
            {
                string raw = ReadJsonString(json, p + 1, out _);
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] parts = raw.Split(new[] { ',', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string part in parts) AddCleanTag(list, seen, part, limit);
                }
            }
            return list;
        }

        private static void AddCleanTag(List<string> list, HashSet<string> seen, string raw, int limit)
        {
            if (list.Count >= limit || string.IsNullOrEmpty(raw)) return;
            string tag = raw.Trim().Trim('"', '\'', '.', ',', ';', '。', '，');
            tag = tag.Replace("\r", " ").Replace("\n", " ").Trim();
            if (tag.Length > SingleTagMaxLength) tag = tag.Substring(0, SingleTagMaxLength).Trim();
            if (tag.Length == 0) return;
            if (seen.Add(tag)) list.Add(tag);
        }

        private static string ReadJsonString(string s, int start, out int nextIndex)
        {
            StringBuilder sb = new StringBuilder();
            int i = start;
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == '"') { nextIndex = i + 1; return sb.ToString(); }
                if (ch == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    switch (n)
                    {
                        case 'n': sb.Append('\n'); i += 2; continue;
                        case 'r': sb.Append('\r'); i += 2; continue;
                        case 't': sb.Append('\t'); i += 2; continue;
                        case '"': sb.Append('"'); i += 2; continue;
                        case '\\': sb.Append('\\'); i += 2; continue;
                        case '/': sb.Append('/'); i += 2; continue;
                        case 'u':
                            if (i + 5 < s.Length)
                            {
                                string hex = s.Substring(i + 2, 4);
                                if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int code))
                                {
                                    sb.Append((char)code);
                                    i += 6;
                                    continue;
                                }
                            }
                            break;
                    }
                }
                sb.Append(ch);
                i++;
            }
            nextIndex = i;
            return sb.ToString();
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append(' ');
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
