using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    public static class NetworkPolicy
    {
        public static int TimeoutMs
        {
            get
            {
                int sec = RimAiVinciMod.settings != null ? RimAiVinciMod.settings.requestTimeoutSec : 240;
                if (sec < 15) sec = 15;
                if (sec > 600) sec = 600;
                return sec * 1000;
            }
        }

        public static int RetryCount
        {
            get
            {
                int n = RimAiVinciMod.settings != null ? RimAiVinciMod.settings.requestRetryCount : 1;
                if (n < 0) n = 0;
                if (n > 3) n = 3;
                return n;
            }
        }

        public static bool IsTransientStatus(HttpStatusCode code)
        {
            int c = (int)code;
            return c == 408 || c == 429 || (c >= 500 && c <= 599);
        }

        public static bool IsTransient(Exception ex)
        {
            return ex is TaskCanceledException
                || ex is OperationCanceledException
                || ex is TimeoutException
                || ex is HttpRequestException;
        }

        public static Task DelayBeforeRetryAsync(int attempt)
        {
            return Task.Delay(1500 * (attempt + 1));
        }
    }

    public static class SiliconClient
    {
        private static readonly HttpClient client = new HttpClient(new HttpClientHandler { UseCookies = false });

        static SiliconClient()
        {
            client.Timeout = TimeSpan.FromMinutes(10);
        }

        /// <summary>
        /// 规范化生图 API 端点 URL（405 修复）：
        /// 完整端点保持不变；版本目录（/v1、/v2、/v3、/v4、/v1beta、/openai、/api/paas 等）自动补 /images/generations；
        /// 仅填域名自动补 /v1/images/generations。不回写玩家原配置。
        /// </summary>
        public static string NormalizeEndpointUrl(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
                return "https://api.siliconflow.cn/v1/images/generations";

            string url = rawUrl.Trim().TrimEnd('/');
            string lower = url.ToLowerInvariant();

            if (lower.EndsWith("/images/generations") ||
                lower.EndsWith("/images/edits") ||
                lower.EndsWith("/chat/completions") ||
                lower.EndsWith("/completions") ||
                lower.EndsWith("/messages") ||
                lower.EndsWith("/generatecontent"))
            {
                return url;
            }

            if (lower.EndsWith("/v1") || lower.EndsWith("/v2") || lower.EndsWith("/v3") ||
                lower.EndsWith("/v4") || lower.EndsWith("/v1beta") || lower.EndsWith("/openai") ||
                lower.EndsWith("/api/paas") || lower.EndsWith("/inference"))
            {
                return url + "/images/generations";
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            {
                string path = uri.AbsolutePath.Trim('/');
                if (string.IsNullOrEmpty(path))
                {
                    return url + "/v1/images/generations";
                }
            }

            return url;
        }

        public static void GenerateImageAsync(string prompt, Action<Texture2D> callback, int seed = 0)
        {
            // 模式 0 = 文生图
            int actualSeed = seed > 0 ? seed : UnityEngine.Random.Range(1, 99999998);
            string json = BuildJson(prompt, null, 0, false, actualSeed);
            SendRequest(json, callback);
        }

        public static void GenerateImageToImageAsync(string prompt, Texture2D referenceImage, float strength, Action<Texture2D> callback, int seed = 0)
        {
            // Z-Image 系为纯文生图模型，API 不接受 image/strength，图生图会被静默忽略，直接拦截提示换模型
            string i2iModel = RimAiVinciMod.settings.modelNameI2I;
            if (IsTextOnlyModel(i2iModel))
            {
                Messages.Message("RAV_Error_ModelNoI2I".Translate(i2iModel), MessageTypeDefOf.RejectInput);
                callback?.Invoke(null);
                return;
            }
            if (referenceImage == null) { callback?.Invoke(null); return; }
            byte[] imageBytes = referenceImage.EncodeToPNG();
            if (imageBytes == null || imageBytes.Length == 0) { callback?.Invoke(null); return; }
            string base64Image = Convert.ToBase64String(imageBytes);
            string imageDataUrl = $"data:image/png;base64,{base64Image}";

            // 模式 1 = 图生图
            int actualSeed = seed > 0 ? seed : UnityEngine.Random.Range(1, 99999998);
            string json = BuildJson(prompt, imageDataUrl, strength, true, actualSeed);
            Log.Message($"[Rim AiVinci] 发起图生图请求 (强度: {strength:P0}, 种子: {actualSeed})...");
            SendRequest(json, callback);
        }

        private static string BuildJson(string prompt, string base64Image, float strength, bool isImageToImage, int seed)
        {
            string model = isImageToImage ? RimAiVinciMod.settings.modelNameI2I : RimAiVinciMod.settings.modelName;
            if (string.IsNullOrEmpty(model)) model = "black-forest-labs/FLUX.1-schnell";

            string safePrompt = EscapeJson(prompt);
            string safeNegative = EscapeJson(PromptContext.BuildNegative(DefaultNegative));

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append($"\"model\": \"{EscapeJson(model)}\",");
            sb.Append($"\"prompt\": \"{safePrompt}\",");
            sb.Append($"\"negative_prompt\": \"{safeNegative}\",");
            sb.Append($"\"image_size\": \"1024x1024\",");
            // Z-Image 系蒸馏模型不接受 num_inference_steps，其余模型照旧发送
            if (!IsZImageModel(model)) sb.Append($"\"num_inference_steps\": 28,");
            sb.Append($"\"seed\": {seed}");

            if (isImageToImage && !string.IsNullOrEmpty(base64Image))
            {
                sb.Append($",\"image\": \"{base64Image}\"");
                sb.Append($",\"strength\": {strength}");
            }

            sb.Append("}");
            return sb.ToString();
        }

        private const string DefaultNegative = "bad quality, blurry, lowres, deformed, disfigured, ugly, worst quality, jpeg artifacts, noise, grainy";

        private static bool IsZImageModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return false;
            string m = model.ToLowerInvariant();
            return m.Contains("z-image") || m.Contains("zimage");
        }

        private static bool IsTextOnlyModel(string model)
        {
            if (IsZImageModel(model)) return true;
            if (string.IsNullOrEmpty(model)) return false;
            return model.ToLowerInvariant().Contains("tongyi");
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        }
        private static void SendRequest(string jsonBody, Action<Texture2D> callback)
        {
            string apiKey = RimAiVinciMod.settings.apiKey;
            string url = NormalizeEndpointUrl(RimAiVinciMod.settings.apiUrl);

            // 这段还在主线程，直接调用没问题
            if (string.IsNullOrEmpty(apiKey))
            {
                Messages.Message("RAV_ArtCreator_NeedApiKey".Translate(), MessageTypeDefOf.RejectInput);
                callback?.Invoke(null); // 失败回调
                return;
            }

            // 开启后台线程
            Task.Run(async () =>
            {
                int maxRetries = NetworkPolicy.RetryCount;
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        using (var cts = new CancellationTokenSource(NetworkPolicy.TimeoutMs))
                        using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                        {
                            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
                            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                            HttpResponseMessage response = await client.SendAsync(request, cts.Token);
                            string responseBody = await response.Content.ReadAsStringAsync();

                            if (!response.IsSuccessStatusCode && NetworkPolicy.IsTransientStatus(response.StatusCode) && attempt < maxRetries)
                            {
                                await NetworkPolicy.DelayBeforeRetryAsync(attempt);
                                continue;
                            }

                            if (response.IsSuccessStatusCode)
                            {
                                byte[] imageBytes = null;
                                string imageUrl = ExtractUrlFromJson(responseBody);
                                if (!string.IsNullOrEmpty(imageUrl))
                                {
                                    using (var dlCts = new CancellationTokenSource(NetworkPolicy.TimeoutMs))
                                    {
                                        HttpResponseMessage imgResp = await client.GetAsync(imageUrl, dlCts.Token);
                                        if (imgResp.IsSuccessStatusCode)
                                            imageBytes = await imgResp.Content.ReadAsByteArrayAsync();
                                    }
                                }
                                else
                                {
                                    string b64 = ExtractBase64FromJson(responseBody);
                                    if (!string.IsNullOrEmpty(b64))
                                    {
                                        imageBytes = Convert.FromBase64String(b64);
                                    }
                                }

                                if (imageBytes != null && imageBytes.Length > 0)
                                {
                                    LongEventHandler.QueueLongEvent(() =>
                                    {
                                        Texture2D tex = new Texture2D(2, 2);
                                        tex.LoadImage(imageBytes);
                                        tex.name = "AI_Gen_" + DateTime.Now.Ticks;
                                        callback?.Invoke(tex);
                                    }, "RimAiVinci_ProcessingAIImage", false, null);
                                }
                                else
                                {
                                    LongEventHandler.QueueLongEvent(() =>
                                    {
                                        Log.Error($"[Rim AiVinci] 无法从返回中提取图片 URL 或 b64_json: {responseBody}");
                                        callback?.Invoke(null);
                                    }, "RimAiVinci_AIError", false, null);
                                }
                            }
                            else
                            {
                                LongEventHandler.QueueLongEvent(() =>
                                {
                                    Log.Error($"[Rim AiVinci] API 请求失败: {response.StatusCode}\n{responseBody}");
                                    if ((int)response.StatusCode == 405)
                                        Messages.Message("RAV_Error_Http405".Translate(), MessageTypeDefOf.RejectInput);
                                    else
                                        Messages.Message("RAV_GenFail_CheckSettings".Translate(((int)response.StatusCode).ToString()), MessageTypeDefOf.RejectInput);
                                    callback?.Invoke(null);
                                }, "RimAiVinci_AIError", false, null);
                            }
                            return;
                        }
                    }
                    catch (Exception ex) when (NetworkPolicy.IsTransient(ex) && attempt < maxRetries)
                    {
                        await NetworkPolicy.DelayBeforeRetryAsync(attempt);
                        continue;
                    }
                    catch (OperationCanceledException ex)
                    {
                        LongEventHandler.QueueLongEvent(() =>
                        {
                            Log.Error("[Rim Ai Vinci] 请求超时: " + ex);
                            Messages.Message("RAV_Error_Timeout".Translate(), MessageTypeDefOf.RejectInput);
                            callback?.Invoke(null);
                        }, "RimAiVinci_AIError", false, null);
                        return;
                    }
                    catch (Exception ex)
                    {
                        LongEventHandler.QueueLongEvent(() =>
                        {
                            Log.Error("[Rim Ai Vinci] 网络异常: " + ex.ToString());
                            Messages.Message("RAV_NetError_CheckUrl".Translate(), MessageTypeDefOf.RejectInput);
                            callback?.Invoke(null);
                        }, "RimAiVinci_AIError", false, null);
                        return;
                    }
                }
            });
        }

        private static string ExtractUrlFromJson(string json)
        {
            try
            {
                string key = "\"url\":";
                int start = json.IndexOf(key);
                if (start == -1) return null;
                start += key.Length;
                int quoteStart = json.IndexOf("\"", start);
                if (quoteStart == -1) return null;
                int quoteEnd = json.IndexOf("\"", quoteStart + 1);
                if (quoteEnd == -1) return null;
                return json.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
            }
            catch { return null; }
        }

        private static string ExtractBase64FromJson(string json)
        {
            try
            {
                string key = "\"b64_json\":";
                int start = json.IndexOf(key);
                if (start == -1) return null;
                start += key.Length;
                int quoteStart = json.IndexOf("\"", start);
                if (quoteStart == -1) return null;
                int quoteEnd = json.IndexOf("\"", quoteStart + 1);
                if (quoteEnd == -1) return null;
                string val = json.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
                if (val.StartsWith("data:image"))
                {
                    int comma = val.IndexOf(',');
                    if (comma != -1) val = val.Substring(comma + 1);
                }
                return val;
            }
            catch { return null; }
        }

        public static void TestConnection(Action<string, bool> resultCallback)
        {
            string apiKey = RimAiVinciMod.settings.apiKey;
            string rawUrl = RimAiVinciMod.settings.apiUrl;
            string model = RimAiVinciMod.settings.modelName;

            if (string.IsNullOrEmpty(apiKey))
            {
                resultCallback("RAV_Test_NoKey".Translate(), false);
                return;
            }
            if (string.IsNullOrEmpty(rawUrl))
            {
                resultCallback("RAV_Test_NoUrl".Translate(), false);
                return;
            }

            string url = NormalizeEndpointUrl(rawUrl);

            Task.Run(async () =>
            {
                try
                {
                    string safePrompt = "test connection".Replace("\"", "\\\"");
                    string json = $"{{\"model\": \"{model ?? "test"}\", \"prompt\": \"{safePrompt}\", \"image_size\": \"1024x1024\", \"num_inference_steps\": 1, \"seed\": 1}}";

                    var content = new StringContent(json, Encoding.UTF8, "application/json");
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

                    HttpResponseMessage response = await client.PostAsync(url, content);
                    string responseBody = await response.Content.ReadAsStringAsync();

                    LongEventHandler.QueueLongEvent(() =>
                    {
                        if (response.IsSuccessStatusCode)
                        {
                            resultCallback("RAV_Test_Success".Translate(), true);
                        }
                        else if ((int)response.StatusCode == 405)
                        {
                            resultCallback("RAV_Error_Http405".Translate(), false);
                        }
                        else if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized || response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                        {
                            resultCallback("RAV_Test_AuthFail".Translate((int)response.StatusCode, responseBody.Length > 200 ? responseBody.Substring(0, 200) : responseBody), false);
                        }
                        else if (response.StatusCode == System.Net.HttpStatusCode.PaymentRequired)
                        {
                            resultCallback("RAV_Test_NoCredits".Translate(), false);
                        }
                        else
                        {
                            resultCallback("RAV_Test_HttpError".Translate((int)response.StatusCode, responseBody.Length > 300 ? responseBody.Substring(0, 300) : responseBody), false);
                        }
                    }, "RimAiVinci_AIError", false, null);
                }
                catch (Exception ex)
                {
                    LongEventHandler.QueueLongEvent(() =>
                    {
                        resultCallback("RAV_Test_NetError".Translate(ex.Message), false);
                    }, "RimAiVinci_AIError", false, null);
                }
            });
        }
    }
}