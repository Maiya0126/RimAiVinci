using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    // 云端库的网络层。所有回调都通过 Pump 回到主线程，避免在后台线程碰 Unity 对象。
    public static class CloudService
    {
        private const int ThumbCacheLimit = 96;
        private const int PreviewCacheLimit = 8;

        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
        private static readonly ConcurrentQueue<Action> mainQueue = new ConcurrentQueue<Action>();

        private static string baseUrl = "";
        // 索引和条目详情必须读新鲜数据，不能走会缓存的 CDN。这里单独记住原始地址与 Pages 地址。
        private static string metaOrigin = "";
        private static string metaPages = "";
        private static string mirrorName = "";
        private static long mirrorLatency = -1;
        private static bool mirrorProbing;
        private static bool indexLoading;
        private static bool indexLoaded;
        private static string lastError = "";

        private static List<CloudIndexEntry> entries = new List<CloudIndexEntry>();

        private static readonly Dictionary<string, Texture2D> thumbCache = new Dictionary<string, Texture2D>();
        private static readonly List<string> thumbOrder = new List<string>();
        private static readonly HashSet<string> pendingThumbs = new HashSet<string>();

        private static readonly Dictionary<string, Texture2D> previewCache = new Dictionary<string, Texture2D>();
        private static readonly List<string> previewOrder = new List<string>();
        private static readonly HashSet<string> pendingPreviews = new HashSet<string>();

        public static bool IsLoaded { get { return indexLoaded; } }
        public static bool IsLoading { get { return indexLoading; } }
        public static int Count { get { return entries.Count; } }
        public static string LastError { get { return lastError; } }
        public static string MirrorName { get { return mirrorName; } }
        public static long MirrorLatency { get { return mirrorLatency; } }
        public static List<CloudIndexEntry> Entries { get { return entries; } }

        public static void Pump()
        {
            int guard = 0;
            Action action;
            while (guard++ < 300 && mainQueue.TryDequeue(out action))
            {
                try { action(); }
                catch (Exception ex) { Log.Warning("[Rim AiVinci] 云端回调异常: " + ex.Message); }
            }
        }

        private static void Enqueue(Action action)
        {
            if (action != null) mainQueue.Enqueue(action);
        }

        private struct MirrorCandidate
        {
            public string Name;
            public string Url;

            public MirrorCandidate(string name, string url)
            {
                this.Name = name;
                this.Url = url;
            }
        }

        private static List<MirrorCandidate> BuildCandidates()
        {
            string owner = CloudConfig.MirrorOwner;
            string repo = CloudConfig.MirrorRepo;
            string branch = CloudConfig.MirrorBranch;
            string raw = "https://raw.githubusercontent.com/" + owner + "/" + repo + "/" + branch + "/";

            List<MirrorCandidate> list = new List<MirrorCandidate>();
            list.Add(new MirrorCandidate("GitHub", raw));
            list.Add(new MirrorCandidate("GitHub Pages", "https://" + owner + ".github.io/" + repo + "/"));
            list.Add(new MirrorCandidate("jsDelivr", "https://cdn.jsdelivr.net/gh/" + owner + "/" + repo + "@" + branch + "/"));
            list.Add(new MirrorCandidate("jsDelivr Fastly", "https://fastly.jsdelivr.net/gh/" + owner + "/" + repo + "@" + branch + "/"));
            list.Add(new MirrorCandidate("ghproxy", "https://ghproxy.net/" + raw));
            list.Add(new MirrorCandidate("gitmirror", "https://raw.gitmirror.com/" + owner + "/" + repo + "/" + branch + "/"));
            return list;
        }

        public static void EnsureMirror(Action done)
        {
            if (!CloudConfig.IsReady)
            {
                if (done != null) done();
                return;
            }
            if (mirrorProbing) return;
            if (!string.IsNullOrEmpty(baseUrl))
            {
                if (done != null) done();
                return;
            }

            mirrorProbing = true;
            Task.Run(async () =>
            {
                string bestUrl = "";
                string bestName = "";
                long bestMs = long.MaxValue;
                List<MirrorCandidate> candidates = BuildCandidates();

                Task<long>[] probes = new Task<long>[candidates.Count];
                for (int i = 0; i < candidates.Count; i++) probes[i] = ProbeAsync(candidates[i].Url);
                await Task.WhenAll(probes);

                for (int i = 0; i < candidates.Count; i++)
                {
                    long ms = probes[i].Result;
                    if (ms >= 0 && ms < bestMs)
                    {
                        bestMs = ms;
                        bestUrl = candidates[i].Url;
                        bestName = candidates[i].Name;
                    }
                }

                if (string.IsNullOrEmpty(bestUrl))
                {
                    bestUrl = candidates[0].Url;
                    bestName = candidates[0].Name;
                    bestMs = -1;
                }

                string finalUrl = bestUrl;
                string finalName = bestName;
                long finalMs = bestMs;
                string originUrl = candidates[0].Url;
                string pagesUrl = candidates.Count > 1 ? candidates[1].Url : "";
                Enqueue(() =>
                {
                    baseUrl = finalUrl;
                    metaOrigin = originUrl;
                    metaPages = pagesUrl;
                    mirrorName = finalName;
                    mirrorLatency = finalMs;
                    mirrorProbing = false;
                    if (done != null) done();
                });
            });
        }

        private static async Task<long> ProbeAsync(string url)
        {
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (CancellationTokenSource cts = new CancellationTokenSource(4000))
                {
                    HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Head, url + "index.json");
                    HttpResponseMessage resp = await http.SendAsync(req, cts.Token);
                    sw.Stop();
                    if (resp.IsSuccessStatusCode) return sw.ElapsedMilliseconds;
                }

                sw = Stopwatch.StartNew();
                using (CancellationTokenSource cts = new CancellationTokenSource(4000))
                {
                    HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url + "index.json");
                    req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);
                    HttpResponseMessage resp = await http.SendAsync(req, cts.Token);
                    sw.Stop();
                    if (resp.IsSuccessStatusCode || (int)resp.StatusCode == 206) return sw.ElapsedMilliseconds;
                }
            }
            catch { }
            return -1;
        }

        private static string CacheBust(string url)
        {
            return url + (url.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
        }

        private static async Task<List<CloudIndexEntry>> FetchIndexAsync(string root, bool bustCache = false)
        {
            string indexUrl = root + "index.json";
            if (bustCache) indexUrl = CacheBust(indexUrl);
            string indexJson = await GetStringAsync(indexUrl);
            CloudIndex index = JsonUtility.FromJson<CloudIndex>(indexJson);
            if (index == null) throw new Exception("index_parse_failed");

            List<CloudIndexEntry> all = new List<CloudIndexEntry>();
            if (index.entries != null) all.AddRange(index.entries);

            if (index.parts != null && index.parts.Length > 0)
            {
                for (int i = 0; i < index.parts.Length; i++)
                {
                    string partUrl = root + index.parts[i];
                    if (bustCache) partUrl = CacheBust(partUrl);
                    string partJson = await GetStringAsync(partUrl);
                    CloudIndex part = JsonUtility.FromJson<CloudIndex>(partJson);
                    if (part != null && part.entries != null) all.AddRange(part.entries);
                }
            }
            return all;
        }

        public static void RefreshIndex(Action<bool> done)
        {
            if (!CloudConfig.IsReady)
            {
                if (done != null) done(false);
                return;
            }
            if (indexLoading) return;

            indexLoading = true;
            lastError = "";
            EnsureMirror(null);

            Task.Run(async () =>
            {
                for (int i = 0; i < 120 && string.IsNullOrEmpty(baseUrl); i++) await Task.Delay(50);
                string root = baseUrl;
                if (string.IsNullOrEmpty(root))
                {
                    Enqueue(() =>
                    {
                        indexLoading = false;
                        lastError = "no_mirror";
                        if (done != null) done(false);
                    });
                    return;
                }

                try
                {
                    // 索引一律从原始地址读，并加时间戳绕过缓存；CDN 会滞后到上传前的版本。
                    string freshRoot = !string.IsNullOrEmpty(metaOrigin) ? metaOrigin : root;
                    string usedName = freshRoot == root ? mirrorName : "GitHub";
                    List<CloudIndexEntry> all = null;
                    try
                    {
                        all = await FetchIndexAsync(freshRoot, true);
                    }
                    catch
                    {
                        if (!string.IsNullOrEmpty(metaPages) && metaPages != freshRoot)
                        {
                            all = await FetchIndexAsync(metaPages, true);
                            freshRoot = metaPages;
                            usedName = "GitHub Pages";
                        }
                        else
                        {
                            throw;
                        }
                    }

                    Enqueue(() =>
                    {
                        // 图片继续走最快的镜像，图片地址不参与索引的新鲜度判断
                        mirrorName = usedName;
                        entries = all;
                        indexLoaded = true;
                        indexLoading = false;
                        if (done != null) done(true);
                    });
                }
                catch (Exception ex)
                {
                    string message = ex.Message;
                    Enqueue(() =>
                    {
                        indexLoading = false;
                        lastError = message;
                        // 下次刷新重新探测镜像，避免卡在坏掉的镜像上
                        baseUrl = "";
                        mirrorName = "";
                        if (done != null) done(false);
                    });
                }
            });
        }

        public static bool TryGetThumb(string key, out Texture2D tex)
        {
            return thumbCache.TryGetValue(key, out tex);
        }

        public static void RequestThumb(CloudIndexEntry entry, Action<Texture2D> callback)
        {
            if (entry == null || string.IsNullOrEmpty(entry.th))
            {
                if (callback != null) callback(null);
                return;
            }

            string key = entry.i;
            Texture2D cached;
            if (thumbCache.TryGetValue(key, out cached))
            {
                TouchThumb(key);
                if (callback != null) callback(cached);
                return;
            }
            if (pendingThumbs.Contains(key)) return;
            if (string.IsNullOrEmpty(baseUrl)) return;

            pendingThumbs.Add(key);
            string root = baseUrl;
            string path = entry.th;

            Task.Run(async () =>
            {
                byte[] bytes = null;
                try { bytes = await GetBytesAsync(root + path); }
                catch { }

                Enqueue(() =>
                {
                    pendingThumbs.Remove(key);
                    Texture2D tex = null;
                    if (bytes != null && bytes.Length > 0)
                    {
                        tex = new Texture2D(2, 2);
                        if (!tex.LoadImage(bytes))
                        {
                            UnityEngine.Object.Destroy(tex);
                            tex = null;
                        }
                        else
                        {
                            tex.name = "RAV_CloudThumb_" + key;
                            AddThumbCache(key, tex);
                        }
                    }
                    if (callback != null) callback(tex);
                });
            });
        }

        public static void RequestPreview(string path, Action<Texture2D> callback)
        {
            if (string.IsNullOrEmpty(path))
            {
                if (callback != null) callback(null);
                return;
            }

            string key = path;
            Texture2D cached;
            if (previewCache.TryGetValue(key, out cached))
            {
                TouchPreview(key);
                if (callback != null) callback(cached);
                return;
            }
            if (pendingPreviews.Contains(key)) return;
            if (string.IsNullOrEmpty(baseUrl)) return;

            pendingPreviews.Add(key);
            string root = baseUrl;

            Task.Run(async () =>
            {
                byte[] bytes = null;
                try { bytes = await GetBytesAsync(root + path); }
                catch { }

                Enqueue(() =>
                {
                    pendingPreviews.Remove(key);
                    Texture2D tex = null;
                    if (bytes != null && bytes.Length > 0)
                    {
                        tex = new Texture2D(2, 2);
                        if (!tex.LoadImage(bytes))
                        {
                            UnityEngine.Object.Destroy(tex);
                            tex = null;
                        }
                        else
                        {
                            tex.name = "RAV_CloudPreview_" + key;
                            AddPreviewCache(key, tex);
                        }
                    }
                    if (callback != null) callback(tex);
                });
            });
        }

        // Unity 的 JsonUtility 不能把 null 赋给 int/float 字段，服务端模式0会把 i2i_strength 写成 null。
        // 解析前把这些数值字段的 null 补成 0，兼容已经写进存储仓库的旧条目。
        // 注意替换串必须写成 ${1}0，写成 "$1" + "0" 会被当成第 10 个捕获组。
        private static string RepairJsonNumbers(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            return Regex.Replace(json, "(\"(?:v|mode|i2i_strength|pawn_type|state)\"\\s*:\\s*)null", "${1}0");
        }

        // 条目详情也走原始地址，避免 CDN 返回旧文件。
        private static async Task<string> GetEntryJsonAsync(string path)
        {
            List<string> roots = new List<string>();
            if (!string.IsNullOrEmpty(metaOrigin)) roots.Add(metaOrigin);
            if (!string.IsNullOrEmpty(metaPages)) roots.Add(metaPages);
            if (!string.IsNullOrEmpty(baseUrl)) roots.Add(baseUrl);

            Exception last = null;
            for (int i = 0; i < roots.Count; i++)
            {
                try { return await GetStringAsync(CacheBust(roots[i] + path)); }
                catch (Exception ex) { last = ex; }
            }
            throw last ?? new Exception("no_meta_source");
        }

        public static void RequestDetail(string id, Action<CloudEntryDetail> callback)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(baseUrl))
            {
                if (callback != null) callback(null);
                return;
            }

            string path = "entries/" + id + ".json";
            Task.Run(async () =>
            {
                CloudEntryDetail detail = null;
                try
                {
                    string json = await GetEntryJsonAsync(path);
                    detail = JsonUtility.FromJson<CloudEntryDetail>(RepairJsonNumbers(json));
                }
                catch (Exception ex)
                {
                    Log.Warning("[Rim AiVinci] 云端条目详情解析失败: " + ex.Message);
                }

                Enqueue(() =>
                {
                    if (callback != null) callback(detail);
                });
            });
        }

        public static void Interact(string portraitId, string action, Action<bool, string> callback)
        {
            CloudInteractRequest request = new CloudInteractRequest
            {
                steam_id64 = SteamIdentity.SteamId64,
                portrait_id = portraitId,
                action = action
            };
            PostJson("/portrait-interact", JsonUtility.ToJson(request), 30, (json, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    if (callback != null) callback(false, error);
                    return;
                }
                CloudSimpleResponse resp = SafeParse<CloudSimpleResponse>(json);
                bool ok = resp != null && resp.ok;
                string reason = resp != null ? resp.error : null;
                if (callback != null) callback(ok, reason);
            });
        }

        public static void Report(string portraitId, string reason, string note, Action<bool, string> callback)
        {
            CloudReportRequest request = new CloudReportRequest
            {
                steam_id64 = SteamIdentity.SteamId64,
                portrait_id = portraitId,
                reason = reason,
                note = note ?? ""
            };
            PostJson("/portrait-report", JsonUtility.ToJson(request), 30, (json, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    if (callback != null) callback(false, error);
                    return;
                }
                CloudSimpleResponse resp = SafeParse<CloudSimpleResponse>(json);
                bool ok = resp != null && resp.ok;
                string why = resp != null ? resp.error : null;
                if (callback != null) callback(ok, why);
            });
        }

        public static void Upload(CloudUploadRequest request, Action<float> progress, Action<bool, string, string> callback)
        {
            PostJson("/portrait-upload", JsonUtility.ToJson(request), 120, (json, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    if (callback != null) callback(false, error, null);
                    return;
                }
                CloudUploadResponse resp = SafeParse<CloudUploadResponse>(json);
                if (resp == null)
                {
                    if (callback != null) callback(false, "bad_response", null);
                    return;
                }
                if (!string.IsNullOrEmpty(resp.error))
                {
                    if (callback != null) callback(false, resp.error, null);
                    return;
                }
                if (callback != null) callback(resp.ok, null, resp.id);
            }, progress);
        }

        public static void Upload(CloudUploadRequest request, Action<bool, string, string> callback)
        {
            Upload(request, null, callback);
        }

        public static void UpdateEntry(string portraitId, string title, string tags, string prompt, string negative, string note, bool isOriginal, int mode, Action<bool, string> callback)
        {
            CloudInteractRequest req = new CloudInteractRequest
            {
                steam_id64 = SteamIdentity.SteamId64,
                portrait_id = portraitId,
                action = "update",
                fields = new CloudEditFields
                {
                    title = title ?? "",
                    tags = tags ?? "",
                    prompt = prompt ?? "",
                    negative = negative ?? "",
                    note = note ?? "",
                    is_original = isOriginal,
                    mode = mode
                }
            };
            PostJson("/portrait-interact", JsonUtility.ToJson(req), 45, (json, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    if (callback != null) callback(false, error);
                    return;
                }
                CloudSimpleResponse resp = SafeParse<CloudSimpleResponse>(json);
                if (resp == null)
                {
                    if (callback != null) callback(false, "bad_response");
                    return;
                }
                if (!string.IsNullOrEmpty(resp.error))
                {
                    if (callback != null) callback(false, resp.error);
                    return;
                }
                if (callback != null) callback(resp.ok, null);
            });
        }

        public static void Delete(string portraitId, Action<bool, string> callback)
        {
            CloudInteractRequest req = new CloudInteractRequest
            {
                steam_id64 = SteamIdentity.SteamId64,
                portrait_id = portraitId,
                action = "delete"
            };
            PostJson("/portrait-interact", JsonUtility.ToJson(req), 60, (json, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    if (callback != null) callback(false, error);
                    return;
                }
                CloudSimpleResponse resp = SafeParse<CloudSimpleResponse>(json);
                if (resp == null)
                {
                    if (callback != null) callback(false, "bad_response");
                    return;
                }
                if (!string.IsNullOrEmpty(resp.error))
                {
                    if (callback != null) callback(false, resp.error);
                    return;
                }
                if (callback != null) callback(resp.ok, null);
            });
        }

        private static T SafeParse<T>(string json) where T : class
        {
            try { return JsonUtility.FromJson<T>(json); }
            catch { return null; }
        }

        private static void PostJson(string path, string body, int timeoutSeconds, Action<string, string> done, Action<float> progress = null)
        {
            if (!CloudConfig.IsReady)
            {
                Enqueue(() => { if (done != null) done(null, "not_configured"); });
                return;
            }

            string url = CloudConfig.FunctionsBase + path;
            byte[] payload = Encoding.UTF8.GetBytes(body ?? "");
            Task.Run(async () =>
            {
                string responseBody = null;
                string error = null;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    responseBody = null;
                    error = null;
                    bool retryable = false;
                    try
                    {
                        using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds)))
                        {
                            HttpContent content = progress != null
                                ? (HttpContent)new ProgressContent(payload, progress)
                                : new ByteArrayContent(payload);
                            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                            HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url);
                            req.Content = content;
                            req.Headers.TryAddWithoutValidation("User-Agent", "RimAiVinci/1.9");
                            HttpResponseMessage resp = await http.SendAsync(req, cts.Token);
                            responseBody = await resp.Content.ReadAsStringAsync();
                            if (!resp.IsSuccessStatusCode && (int)resp.StatusCode != 409)
                            {
                                // 服务端错误码本身仍有 JSON body，交给下一步解析
                                if (string.IsNullOrEmpty(responseBody)) error = "http_" + (int)resp.StatusCode;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        string lower = error.ToLowerInvariant();
                        // 首次 TLS 握手偶尔会直接失败，稍等重试一次通常就能通
                        retryable = lower.Contains("ssl") || lower.Contains("connection") || lower.Contains("timed out")
                            || ex is HttpRequestException || ex is TaskCanceledException || ex is IOException;
                    }

                    if (error == null || !retryable || attempt == 1) break;
                    await Task.Delay(800);
                }

                Enqueue(() => { if (done != null) done(responseBody, error); });
            });
        }

        // 分块写出请求体，让上传界面能拿到真实发送进度。
        private sealed class ProgressContent : HttpContent
        {
            private const int ChunkSize = 32 * 1024;
            private readonly byte[] data;
            private readonly Action<float> onProgress;

            public ProgressContent(byte[] data, Action<float> onProgress)
            {
                this.data = data;
                this.onProgress = onProgress;
            }

            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                int offset = 0;
                while (offset < data.Length)
                {
                    int count = Math.Min(ChunkSize, data.Length - offset);
                    await stream.WriteAsync(data, offset, count);
                    offset += count;
                    if (onProgress != null) onProgress(data.Length == 0 ? 1f : (float)offset / data.Length);
                }
                if (onProgress != null) onProgress(1f);
            }

            protected override bool TryComputeLength(out long length)
            {
                length = data.Length;
                return true;
            }
        }

        private static async Task<string> GetStringAsync(string url)
        {
            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
            {
                req.Headers.TryAddWithoutValidation("User-Agent", "RimAiVinci/1.9");
                using (HttpResponseMessage resp = await http.SendAsync(req))
                {
                    resp.EnsureSuccessStatusCode();
                    return await resp.Content.ReadAsStringAsync();
                }
            }
        }

        private static async Task<byte[]> GetBytesAsync(string url)
        {
            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
            {
                req.Headers.TryAddWithoutValidation("User-Agent", "RimAiVinci/1.9");
                using (HttpResponseMessage resp = await http.SendAsync(req))
                {
                    resp.EnsureSuccessStatusCode();
                    return await resp.Content.ReadAsByteArrayAsync();
                }
            }
        }

        private static void AddThumbCache(string key, Texture2D tex)
        {
            if (thumbCache.ContainsKey(key)) return;
            thumbCache[key] = tex;
            thumbOrder.Add(key);
            while (thumbOrder.Count > ThumbCacheLimit)
            {
                string old = thumbOrder[0];
                thumbOrder.RemoveAt(0);
                Texture2D oldTex;
                if (thumbCache.TryGetValue(old, out oldTex))
                {
                    thumbCache.Remove(old);
                    if (oldTex != null) UnityEngine.Object.Destroy(oldTex);
                }
            }
        }

        private static void TouchThumb(string key)
        {
            if (thumbOrder.Remove(key)) thumbOrder.Add(key);
        }

        private static void AddPreviewCache(string key, Texture2D tex)
        {
            if (previewCache.ContainsKey(key)) return;
            previewCache[key] = tex;
            previewOrder.Add(key);
            while (previewOrder.Count > PreviewCacheLimit)
            {
                string old = previewOrder[0];
                previewOrder.RemoveAt(0);
                Texture2D oldTex;
                if (previewCache.TryGetValue(old, out oldTex))
                {
                    previewCache.Remove(old);
                    if (oldTex != null) UnityEngine.Object.Destroy(oldTex);
                }
            }
        }

        private static void TouchPreview(string key)
        {
            if (previewOrder.Remove(key)) previewOrder.Add(key);
        }

        public static void ClearCaches()
        {
            foreach (KeyValuePair<string, Texture2D> pair in thumbCache)
            {
                if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value);
            }
            thumbCache.Clear();
            thumbOrder.Clear();
            pendingThumbs.Clear();

            foreach (KeyValuePair<string, Texture2D> pair in previewCache)
            {
                if (pair.Value != null) UnityEngine.Object.Destroy(pair.Value);
            }
            previewCache.Clear();
            previewOrder.Clear();
            pendingPreviews.Clear();
        }
    }
}
