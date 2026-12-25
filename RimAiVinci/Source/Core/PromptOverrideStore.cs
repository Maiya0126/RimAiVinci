using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace RimAiVinci
{
    public class TraitOverrideEntry
    {
        public string DefName;
        public int? Degree;
        public string Phrase;

        public string Key
        {
            get { return Degree.HasValue ? DefName + ":" + Degree.Value : DefName; }
        }
    }

    /// <summary>
    /// 特性覆盖文件：TraitDefName[:degree] = phrase 或 IGNORE。
    /// 玩家覆盖优先于内置特性映射，IGNORE 表示该特性不写入提示词。
    /// </summary>
    public static class TraitOverrideStore
    {
        private static readonly object syncLock = new object();
        private static List<TraitOverrideEntry> entries = new List<TraitOverrideEntry>();
        private static bool loaded = false;

        public static string StorePath
        {
            get { return Path.Combine(ArtFileSystem.GetActualSaveDir(), "TraitOverrides.txt"); }
        }

        private static readonly string[] BuiltInLines = new string[]
        {
            "Kind = gentle warm smile",
            "Bloodlust = fierce menacing expression",
            "Psychopath = cold emotionless gaze",
            "Cannibal = eerie unsettling smile",
            "Brawler = confident battle-ready posture",
            "Masochist = flushed feverish expression",
            "Wimp = timid nervous expression",
            "Nimble = agile poised stance",
            "Tough = sturdy resilient demeanor",
            "Ascetic = humble stoic demeanor",
            "Greedy = haughty proud expression",
            "Jealous = haughty proud expression",
            "Abrasive = smug defiant grin",
            "AnnoyingVoice = smug defiant grin",
            "CreepyBreathing = gloomy mysterious aura",
            "Pyromaniac = wild excited eyes",
            "Nudist = carefree uninhibited expression",
            "Gay = IGNORE",
            "Bisexual = IGNORE",
            "Asexual = IGNORE",
            "NaturalMood:1 = cheerful bright smile",
            "NaturalMood:-1 = melancholic gloomy expression",
            "Nerves:1 = calm composed gaze",
            "Nerves:-1 = anxious tense expression",
            "Beauty:1 = stunningly attractive face",
            "Beauty:-1 = rough weathered face",
            "Industriousness:1 = focused diligent expression",
            "Industriousness:-1 = lazy relaxed expression",
            // 更多原版与 DLC 特性
            "NaturalMood:2 = joyful beaming smile",
            "NaturalMood:-2 = sad depressed expression",
            "Nerves:2 = fearless calm gaze",
            "Nerves:-2 = tense agitated expression",
            "Beauty:2 = radiant beautiful face",
            "Beauty:-2 = very unattractive face",
            "Industriousness:2 = energetic motivated expression",
            "Industriousness:-2 = sluggish sleepy expression",
            "BodyPurist = determined principled expression",
            "Transhumanist = curious futuristic gaze",
            "FastLearner = bright attentive eyes",
            "SlowLearner = blank confused expression",
            "TooSmart = clever confident smirk",
            "GreatMemory = thoughtful composed expression",
            "Gourmand = cheerful hungry grin",
            "NightOwl = tired sleepy eyes",
            "QuickSleeper = rested refreshed face",
            "DislikesMen = wary guarded expression",
            "DislikesWomen = wary guarded expression",
            "TorturedArtist = brooding melancholic expression",
            "Undergrounder = pale cave-dweller look",
            "Neurotic = anxious worried expression",
            "PsychicSensitivity = perceptive mysterious aura",
            "ShootingAccuracy = sharp focused gaze",
            "SpeedOffset = swift agile stance",
            "DrugDesire = restless craving expression",
            "Immunity = frail pale complexion",
            "Delicate = frail delicate appearance",
            "Recluse = reserved solitary expression",
            "BodyMastery = muscular athletic build",
            "Disturbing = unsettling eerie aura",
            "Joyous = cheerful beaming smile",
            "Occultist = mysterious occult scholar look",
            "PerfectMemory = sharp attentive intelligent gaze",
            "VoidFascination = haunted obsessed gaze"
        };

        private const string FileHeader = "# RimAiVinci 特性覆盖\n" +
            "# 格式：TraitDefName[:degree] = 英文短语，写 IGNORE 表示忽略该特性。\n" +
            "# 例：Kind = warm friendly smile；NaturalMood:1 = cheerful bright smile；Gay = IGNORE\n";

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
                        entries = ParseLines(File.ReadAllLines(StorePath, Encoding.UTF8));
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 特性覆盖加载失败，已回退内置映射: " + ex.Message);
                    entries = ParseLines(BuiltInLines);
                }
                loaded = true;
            }
        }

        private static List<TraitOverrideEntry> ParseLines(IEnumerable<string> lines)
        {
            Dictionary<string, TraitOverrideEntry> map = new Dictionary<string, TraitOverrideEntry>(StringComparer.OrdinalIgnoreCase);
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
                    string left = line.Substring(0, eq).Trim();
                    string phrase = line.Substring(eq + 1).Trim();
                    if (left.Length == 0 || phrase.Length == 0) continue;
                    TraitOverrideEntry entry = new TraitOverrideEntry();
                    int colon = left.LastIndexOf(':');
                    if (colon > 0 && colon < left.Length - 1)
                    {
                        int deg;
                        if (int.TryParse(left.Substring(colon + 1).Trim(), out deg))
                        {
                            entry.DefName = left.Substring(0, colon).Trim();
                            entry.Degree = deg;
                        }
                    }
                    if (string.IsNullOrEmpty(entry.DefName))
                    {
                        entry.DefName = left;
                        entry.Degree = null;
                    }
                    if (entry.DefName.Length == 0) continue;
                    string mapKey = entry.Key;
                    if (!map.ContainsKey(mapKey)) order.Add(mapKey);
                    map[mapKey] = entry;
                }
            }
            List<TraitOverrideEntry> result = new List<TraitOverrideEntry>();
            foreach (string key in order) result.Add(map[key]);
            return result;
        }

        private static void WriteFile(string content)
        {
            string dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(StorePath, content, new UTF8Encoding(false));
        }

        private static string BuildFileContent(List<TraitOverrideEntry> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(FileHeader);
            foreach (var entry in list)
            {
                sb.Append(entry.Key).Append(" = ").Append(entry.Phrase).Append("\r\n");
            }
            return sb.ToString();
        }

        public static List<TraitOverrideEntry> GetEntries()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                return entries.Select(Clone).ToList();
            }
        }

        public static List<TraitOverrideEntry> GetDefaultEntries()
        {
            return ParseLines(BuiltInLines).Select(Clone).ToList();
        }

        private static TraitOverrideEntry Clone(TraitOverrideEntry e)
        {
            return new TraitOverrideEntry { DefName = e.DefName, Degree = e.Degree, Phrase = e.Phrase };
        }

        public static void SaveAll(IEnumerable<TraitOverrideEntry> newEntries)
        {
            EnsureLoaded();
            List<TraitOverrideEntry> cleaned = new List<TraitOverrideEntry>();
            if (newEntries != null)
            {
                foreach (var raw in newEntries)
                {
                    if (raw == null) continue;
                    string defName = (raw.DefName ?? "").Trim().TrimEnd(':');
                    string phrase = (raw.Phrase ?? "").Trim();
                    if (defName.Length == 0 || phrase.Length == 0) continue;
                    TraitOverrideEntry e = new TraitOverrideEntry { DefName = defName, Degree = raw.Degree, Phrase = phrase };
                    int existing = cleaned.FindIndex(x => x.Degree == e.Degree && string.Equals(x.DefName, e.DefName, StringComparison.OrdinalIgnoreCase));
                    if (existing >= 0) cleaned[existing] = e;
                    else cleaned.Add(e);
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
                    Log.Warning("[RimAiVinci] 特性覆盖保存失败: " + ex.Message);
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
                    Log.Warning("[RimAiVinci] 特性覆盖恢复默认失败: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// 返回 null 表示没有玩家覆盖，应走内置映射；返回空字符串表示 IGNORE；否则返回玩家短语。
        /// </summary>
        public static string Resolve(Trait t)
        {
            if (t == null || t.def == null) return null;
            EnsureLoaded();
            string defName = t.def.defName;
            int degree = t.Degree;
            lock (syncLock)
            {
                TraitOverrideEntry exact = entries.FirstOrDefault(e =>
                    e.Degree.HasValue && e.Degree.Value == degree && string.Equals(e.DefName, defName, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return NormalizePhrase(exact.Phrase);
                TraitOverrideEntry anyDegree = entries.FirstOrDefault(e =>
                    !e.Degree.HasValue && string.Equals(e.DefName, defName, StringComparison.OrdinalIgnoreCase));
                if (anyDegree != null) return NormalizePhrase(anyDegree.Phrase);
            }
            return null;
        }

        private static string NormalizePhrase(string phrase)
        {
            string p = (phrase ?? "").Trim();
            if (string.Equals(p, "IGNORE", StringComparison.OrdinalIgnoreCase)) return "";
            return p;
        }
    }

    public class PawnOverrideEntry
    {
        public string Key;
        public string Name;
        public string Appearance;
        public string Apparel;
        public bool IsEmpty
        {
            get { return string.IsNullOrWhiteSpace(Appearance) && string.IsNullOrWhiteSpace(Apparel); }
        }
    }

    /// <summary>
    /// 角色外观与服装覆盖：按角色 ThingID 绑定（改名不影响），保存在 PawnOverrides.xml。
    /// 留空表示恢复自动读取。
    /// </summary>
    public static class PawnOverrideStore
    {
        private static readonly object syncLock = new object();
        private static List<PawnOverrideEntry> entries = new List<PawnOverrideEntry>();
        private static bool loaded = false;

        public static string StorePath
        {
            get { return Path.Combine(ArtFileSystem.GetActualSaveDir(), "PawnOverrides.xml"); }
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            lock (syncLock)
            {
                if (loaded) return;
                entries.Clear();
                try
                {
                    if (File.Exists(StorePath))
                    {
                        XDocument doc = XDocument.Load(StorePath);
                        foreach (XElement el in doc.Root?.Elements("pawn") ?? Enumerable.Empty<XElement>())
                        {
                            string key = (string)el.Attribute("key") ?? (string)el.Attribute("thingId");
                            if (string.IsNullOrWhiteSpace(key)) continue;
                            PawnOverrideEntry e = new PawnOverrideEntry
                            {
                                Key = key.Trim(),
                                Name = ((string)el.Attribute("name") ?? "").Trim(),
                                Appearance = ((string)el.Attribute("appearance") ?? "").Trim(),
                                Apparel = ((string)el.Attribute("apparel") ?? "").Trim()
                            };
                            if (!e.IsEmpty) entries.Add(e);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[RimAiVinci] 角色覆盖加载失败，已回退自动读取: " + ex.Message);
                    entries.Clear();
                }
                loaded = true;
            }
        }

        private static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(StorePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                XDocument doc = new XDocument(new XElement("PawnOverrides",
                    entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(e =>
                        new XElement("pawn",
                            new XAttribute("key", e.Key ?? ""),
                            new XAttribute("name", e.Name ?? ""),
                            new XAttribute("appearance", e.Appearance ?? ""),
                            new XAttribute("apparel", e.Apparel ?? "")))));
                doc.Save(StorePath);
            }
            catch (Exception ex)
            {
                Log.Warning("[RimAiVinci] 角色覆盖保存失败: " + ex.Message);
            }
        }

        private static PawnOverrideEntry Clone(PawnOverrideEntry e)
        {
            return new PawnOverrideEntry { Key = e.Key, Name = e.Name, Appearance = e.Appearance, Apparel = e.Apparel };
        }

        public static string GetPawnKey(Pawn pawn)
        {
            if (pawn == null) return "";
            try { return pawn.ThingID ?? ""; }
            catch { return ""; }
        }

        public static string GetPawnDisplayName(Pawn pawn)
        {
            if (pawn == null) return "";
            try
            {
                if (pawn.Name != null)
                {
                    string shortName = pawn.Name.ToStringShort;
                    if (!string.IsNullOrWhiteSpace(shortName)) return shortName;
                }
            }
            catch { }
            return pawn.def != null ? pawn.def.label : "";
        }

        public static List<PawnOverrideEntry> GetEntries()
        {
            EnsureLoaded();
            lock (syncLock)
            {
                return entries.Select(Clone).ToList();
            }
        }

        public static PawnOverrideEntry GetForPawn(Pawn pawn)
        {
            if (pawn == null) return null;
            string key = GetPawnKey(pawn);
            if (string.IsNullOrEmpty(key)) return null;
            EnsureLoaded();
            lock (syncLock)
            {
                PawnOverrideEntry e = entries.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                return e != null ? Clone(e) : null;
            }
        }

        public static void SetForPawn(Pawn pawn, string appearance, string apparel)
        {
            if (pawn == null) return;
            string key = GetPawnKey(pawn);
            if (string.IsNullOrEmpty(key)) return;
            EnsureLoaded();
            PawnOverrideEntry e = new PawnOverrideEntry
            {
                Key = key,
                Name = GetPawnDisplayName(pawn),
                Appearance = (appearance ?? "").Trim(),
                Apparel = (apparel ?? "").Trim()
            };
            lock (syncLock)
            {
                entries.RemoveAll(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                if (!e.IsEmpty) entries.Add(e);
                Save();
            }
        }

        public static void SetByKey(string key, string name, string appearance, string apparel)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            EnsureLoaded();
            PawnOverrideEntry e = new PawnOverrideEntry
            {
                Key = key.Trim(),
                Name = (name ?? "").Trim(),
                Appearance = (appearance ?? "").Trim(),
                Apparel = (apparel ?? "").Trim()
            };
            lock (syncLock)
            {
                entries.RemoveAll(x => string.Equals(x.Key, e.Key, StringComparison.OrdinalIgnoreCase));
                if (!e.IsEmpty) entries.Add(e);
                Save();
            }
        }

        public static void RemoveByKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            EnsureLoaded();
            lock (syncLock)
            {
                entries.RemoveAll(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                Save();
            }
        }
    }
}
