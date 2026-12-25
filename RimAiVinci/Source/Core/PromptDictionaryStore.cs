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
            // 原版常用物品、服装、武器与家具
            "草药 = healing herbs",
            "医药 = medicine",
            "餐盘 = simple meal on a tray",
            "奢侈餐 = fine meal",
            "包装生存食品 = packaged survival meal",
            "啤酒 = bottle of beer",
            "巧克力 = chocolate bar",
            "木床 = wooden bed",
            "研究台 = research bench",
            "工作台 = crafting workbench",
            "灶台 = stove",
            "屠宰台 = butcher table",
            "裁缝台 = tailoring bench",
            "锻造台 = smithy",
            "机械加工台 = machining table",
            "蓄电池 = battery",
            "太阳能板 = solar panel",
            "风力发电机 = wind turbine",
            "地热发电机 = geothermal generator",
            "篝火 = campfire",
            "火把 = torch",
            "餐桌 = dining table",
            "椅子 = chair",
            "储物架 = shelf",
            "玻璃钢 = plasteel",
            "钢铁 = steel",
            "黄金 = gold",
            "白银 = silver",
            "零件 = mechanical component",
            "高级零部件 = advanced component",
            "翡翠 = jade",
            "铀 = uranium",
            "布 = cloth",
            "皮革 = leather",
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
            "防弹背心 = flak vest",
            "防弹头盔 = flak helmet",
            "风雪大衣 = parka",
            "部落装 = tribalwear",
            "连衣裙 = dress",
            "长袍 = robe",
            "板甲 = plate armor",
            "动力装甲 = power armor",
            "海军装甲 = marine armor",
            "毛皮大衣 = heavy fur coat",
            "皮革大衣 = leather duster",
            "步枪 = assault rifle",
            "手枪 = revolver",
            "霰弹枪 = shotgun",
            "狙击步枪 = sniper rifle",
            "冲锋枪 = submachine gun",
            "轻机枪 = light machine gun",
            "重机枪 = heavy machine gun",
            "榴弹发射器 = grenade launcher",
            "火箭筒 = rocket launcher",
            "手榴弹 = frag grenade",
            "燃烧瓶 = molotov cocktail",
            "剑 = sword",
            "刀 = knife",
            "弓 = bow",
            "盾牌 = shield",
            "长矛 = spear",
            "钉头锤 = mace",
            "棍棒 = club",
            "战斧 = battle axe",
            "大剑 = greatsword",
            // Royalty 皇权
            "便携护盾背包 = portable shield pack",
            "跳跃背包 = jump pack",
            "灵质头套 = psyfocus skullcap",
            "灵质头盔 = psyfocus helmet",
            "灵质长袍 = psyfocus robe",
            "灵质衬衫 = psyfocus shirt",
            "灵质马甲 = psyfocus vest",
            "贝雷帽 = beret",
            "冠冕 = coronet",
            "皇冠 = royal crown",
            "星尘皇冠 = stellic crown",
            "高顶礼帽 = top hat",
            "皇家长袍 = royal robe",
            "贵族马甲 = noble vest",
            "骑士装甲 = cataphract armor",
            "凤凰装甲 = phoenix armor",
            "圣装骑士装甲 = prestige cataphract armor",
            "骑士头盔 = cataphract helmet",
            "圣装骑士头盔 = prestige cataphract helmet",
            "飞蝗装甲 = locust armor",
            "掷弹装甲 = grenadier armor",
            "单分子剑 = monosword",
            "等离子剑 = plasma sword",
            "宙斯锤 = zeushammer",
            "灵质权杖 = psyfocus staff",
            "微光火盆 = glower brazier",
            "宏伟宝座 = grand throne",
            "护盾核心 = shield core",
            "仙树 = animus tree",
            "灵草 = spirit herb",
            // Ideology 文化
            "头巾 = headwrap",
            "奴隶项圈 = slave collar",
            "睡帽 = nightcap",
            "裹头巾 = turban",
            "毛皮帽 = fur hat",
            "假面 = face mask",
            "眼罩 = eyepatch",
            "荆棘皇冠 = thorn crown",
            "宏伟祭坛 = grand altar",
            "微光火把 = glower torch",
            "圣诞树 = christmas tree",
            "母树 = gauranlen tree",
            // Biotech 生物科技
            "儿童头盔 = child helmet",
            "儿童风雪大衣 = child parka",
            "儿童衬衫 = child shirt",
            "儿童裤子 = child pants",
            "儿童部落装 = child tribalwear",
            "防毒面具 = gas mask",
            "机械领主头盔 = mechlord helmet",
            "机械领主装甲 = mechlord armor",
            "重型护盾装置 = heavy shield pack",
            "带宽背包 = bandwidth pack",
            "机械指挥官头盔 = mechcommander helmet",
            "火焰弓 = flame bow",
            "毒气弹发射器 = tox grenade launcher",
            "迷你霰弹枪 = mini shotgun",
            "死眠扩容血清 = deathrest capacity serum",
            "纳米结构芯片 = nanostructuring chip",
            "能量汇聚芯片 = powerfocus chip",
            "同步信号芯片 = signal chip",
            "次生核心 = subcore",
            "基因组 = xenogene",
            // Anomaly 异象
            "仪式兜帽 = ritual hood",
            "仪式面具 = ritual mask",
            "死灵背包 = necro pack",
            "眩光背包 = glowpack",
            "炮塔背包 = turret pack",
            "实验服 = lab coat",
            "强力血清 = strength serum",
            "钢血血清 = steelblood serum",
            "虚空视界血清 = void vision serum",
            "食尸鬼复活血清 = ghoul resurrection serum",
            "死灵胶囊 = deadlife capsule",
            "活铁发电机 = bioferrite generator",
            "虚空巨石 = void monolith",
            // Odyssey 奥德赛
            "真空头盔 = vacuum helmet",
            "真空服 = vacuum suit",
            "儿童真空服 = child vacuum suit",
            "猎手背包 = hunter pack",
            "地狱猫步枪 = hellcat rifle",
            "焚烬者喷射器 = incinerator",
            "逆重核心 = gravcore",
            "逆重核心能量电池 = gravcore battery",
            "逆重飞船护盾发生器 = gravship shield generator",
            "助驾核心 = pilot core",
            "源壤古树 = ancient earth tree",
            "特化突击步枪 = specialized assault rifle",
            "特化巨弓 = specialized greatbow"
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

        public static List<KeyValuePair<string, string>> GetDefaultEntries()
        {
            return ParseLines(BuiltInLines);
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
