using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Verse;

namespace RimAiVinci
{
    /// <summary>
    /// 提示词词典存储：把游戏内中文标签替换成简短的英文画面词。
    /// 保存在 RimAiVinci 用户数据目录的 PromptDictionary.txt，跨存档共享，工坊更新不会覆盖。
    /// 格式：原词 = 英文短画面词，# 开头为注释。匹配最长词优先，单次扫描不级联替换。
    /// </summary>
    public static class PromptDictionaryStore
    {
        private static readonly object syncLock = new object();
        private static List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
        private static bool loaded = false;

        public static string StorePath
        {
            get { return Path.Combine(ArtFileSystem.GetActualSaveDir(), "PromptDictionary.txt"); }
        }

        private static readonly string[] BuiltInLines = new string[]
        {
            "草药 = healing herbs",
            "医药 = medicine",
            "餐盘 = simple meal on a tray",
            "木床 = wooden bed",
            "研究台 = research bench",
            "工作台 = crafting workbench",
            "玻璃钢 = plasteel",
            "机械体 = mechanoid machine",
            "护甲 = armor",
            "头盔 = helmet",
            "大衣 = long coat",
            "夹克 = jacket",
            "衬衫 = shirt",
            "裤子 = pants",
            "靴子 = boots",
            "帽子 = hat",
            "背包 = backpack",
            "步枪 = assault rifle",
            "手枪 = revolver",
            "霰弹枪 = shotgun",
            "狙击步枪 = sniper rifle",
            "剑 = sword",
            "刀 = knife",
            "弓 = bow",
            "盾牌 = shield"
        };

        private const string FileHeader = "# RimAiVinci 提示词词典\n" +
            "# 每行一条：原词 = 英文短画面词，# 开头为注释。\n" +
            "# 词典会在提示词删除非 ASCII 字符之前替换中文物品、服装、武器与背景词。\n";

        private static string BuiltInContent
        {
            get { return FileHeader + string.Join("\r\n", BuiltInLines) + "\r\n"; }
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            lock (syncLock)
            {
                if (loaded) return;
                try
                {
                    if (!File.Exists(StorePath))
                    {
                        WriteFile(BuiltInContent);
                        entries = ParseLines(BuiltInLines);
                    }
                    else
                    {
                        string[] lines = File.ReadAllLines(StorePath, Encoding.UTF8);
                        List<KeyValuePair<string, string>> parsed = ParseLines(lines);
                        bool hasContentLines = lines.Any(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith("#"));
                        if (parsed.Count == 0 && hasContentLines)
                        {
                            Log.Warning("[RimAiVinci] 提示词词典文件没有有效条目，已回退内置词表: " + StorePath);
                            entries = ParseLines(BuiltInLines);
                        }
                        else
                        {
                            entries = parsed;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典加载失败，已回退内置词表: " + ex.Message);
                    entries = ParseLines(BuiltInLines);
                }
                loaded = true;
            }
        }

        private static List<KeyValuePair<string, string>> ParseLines(IEnumerable<string> lines)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> order = new List<string>();
            if (lines != null)
            {
                foreach (string raw in lines)
                {
                    if (raw == null) continue;
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || eq >= line.Length - 1) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Length == 0 || value.Length == 0) continue;
                    if (!map.ContainsKey(key)) order.Add(key);
                    map[key] = value;
                }
            }
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();
            foreach (string key in order)
            {
                result.Add(new KeyValuePair<string, string>(key, map[key]));
            }
            return result;
        }

        private static void WriteFile(string content)
        {
            string dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(StorePath, content, new UTF8Encoding(false));
        }

        private static string BuildFileContent(List<KeyValuePair<string, string>> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(FileHeader);
            foreach (var kv in list)
            {
                sb.Append(kv.Key).Append(" = ").Append(kv.Value).Append("\r\n");
            }
            return sb.ToString();
        }

        public static List<KeyValuePair<string, string>> GetEntries()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                return entries.ToList();
            }
        }

        public static void SaveAll(IEnumerable<KeyValuePair<string, string>> newEntries)
        {
            EnsureLoaded();
            List<KeyValuePair<string, string>> cleaned = new List<KeyValuePair<string, string>>();
            if (newEntries != null)
            {
                foreach (var kv in newEntries)
                {
                    string key = (kv.Key ?? "").Trim();
                    string value = (kv.Value ?? "").Trim();
                    if (key.Length == 0 || value.Length == 0) continue;
                    int existing = cleaned.FindIndex(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
                    if (existing >= 0) cleaned[existing] = new KeyValuePair<string, string>(key, value);
                    else cleaned.Add(new KeyValuePair<string, string>(key, value));
                }
            }
            lock (syncLock)
            {
                entries = cleaned;
                try
                {
                    WriteFile(BuildFileContent(entries));
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典保存失败: " + ex.Message);
                }
            }
        }

        public static void RestoreDefaults()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                entries = ParseLines(BuiltInLines);
                try
                {
                    WriteFile(BuiltInContent);
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 提示词词典恢复默认失败: " + ex.Message);
                }
            }
        }

        /// <summary>单次扫描替换，最长词优先，替换结果不会被再次匹配（防级联替换）。</summary>
        public static string Apply(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            EnsureLoaded();
            List<KeyValuePair<string, string>> snapshot;
            lock (syncLock)
            {
                snapshot = entries.ToList();
            }
            if (snapshot.Count == 0) return text;
            snapshot = snapshot.OrderByDescending(kv => kv.Key.Length).ToList();

            StringBuilder sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                bool matched = false;
                for (int k = 0; k < snapshot.Count; k++)
                {
                    string key = snapshot[k].Key;
                    if (key.Length == 0 || i + key.Length > text.Length) continue;
                    if (string.Compare(text, i, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        sb.Append(snapshot[k].Value);
                        i += key.Length;
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                {
                    sb.Append(text[i]);
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}
