using System.Collections.Generic;
using Verse;
using RimWorld.Planet;

namespace RimAiVinci
{
    public class ArtDataStore : WorldComponent
    {
        // 存储画廊数据
        private Dictionary<string, ArtDataListWrapper> artRegistry = new Dictionary<string, ArtDataListWrapper>();

        // ✨ 新增：存储"当前激活的立绘"
        // Key: PawnID, Value: 图片相对路径
        private Dictionary<string, string> activePortraits = new Dictionary<string, string>();

        // ✨ 新增：状态立绘映射
        // Key: "PawnID|stateInt", Value: 图片相对路径
        private Dictionary<string, string> statePortraits = new Dictionary<string, string>();

        // ✨ 新增：按小人的立绘排版覆盖（位置与缩放）
        private Dictionary<string, PortraitLayout> portraitLayouts = new Dictionary<string, PortraitLayout>();

        private List<string> workingKeys = new List<string>();
        private List<ArtDataListWrapper> workingValues = new List<ArtDataListWrapper>();

        // 辅助 Scribe
        private List<string> activeKeys = new List<string>();
        private List<string> activeValues = new List<string>();
        private List<string> stateKeys = new List<string>();
        private List<string> stateValues = new List<string>();
        private List<string> layoutKeys = new List<string>();
        private List<PortraitLayout> layoutValues = new List<PortraitLayout>();

        public ArtDataStore(World world) : base(world)
        {
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref artRegistry, "artRegistry", LookMode.Value, LookMode.Deep, ref workingKeys, ref workingValues);

            // ✨ 保存激活的立绘设置
            Scribe_Collections.Look(ref activePortraits, "activePortraits", LookMode.Value, LookMode.Value, ref activeKeys, ref activeValues);

            // ✨ 保存状态立绘映射
            Scribe_Collections.Look(ref statePortraits, "statePortraits", LookMode.Value, LookMode.Value, ref stateKeys, ref stateValues);

            // ✨ 保存按小人的立绘排版
            Scribe_Collections.Look(ref portraitLayouts, "portraitLayouts", LookMode.Value, LookMode.Deep, ref layoutKeys, ref layoutValues);

            if (artRegistry == null) artRegistry = new Dictionary<string, ArtDataListWrapper>();
            if (activePortraits == null) activePortraits = new Dictionary<string, string>();
            if (statePortraits == null) statePortraits = new Dictionary<string, string>();
            if (portraitLayouts == null) portraitLayouts = new Dictionary<string, PortraitLayout>();
        }

        public void AddArt(ArtData data, bool attachToActiveGroup = false)
        {
            if (!artRegistry.ContainsKey(data.pawnID)) artRegistry[data.pawnID] = new ArtDataListWrapper();
            ArtDataListWrapper wrapper = artRegistry[data.pawnID];
            wrapper.list.Add(data);

            // 版本归组：attachToActiveGroup 时挂到当前立绘所在组，否则开新组
            string group = "";
            int version = 1;
            if (attachToActiveGroup && activePortraits.ContainsKey(data.pawnID))
            {
                string activePath = activePortraits[data.pawnID];
                ArtData active = wrapper.list.Find(a => a != null && a != data && a.relativePath == activePath);
                if (active != null)
                {
                    if (string.IsNullOrEmpty(active.versionGroup))
                    {
                        active.versionGroup = string.IsNullOrEmpty(active.artID) ? active.relativePath : active.artID;
                        if (active.versionNumber <= 0) active.versionNumber = 1;
                    }
                    group = active.versionGroup;
                    foreach (ArtData a in wrapper.list)
                    {
                        if (a != null && a != data && a.versionGroup == group && a.versionNumber > version)
                            version = a.versionNumber;
                    }
                    version++;
                }
            }
            if (string.IsNullOrEmpty(group))
            {
                group = string.IsNullOrEmpty(data.artID) ? data.relativePath : data.artID;
                version = 1;
            }
            data.versionGroup = group;
            data.versionNumber = version;

            // 如果是该小人的第一张图，自动设为默认立绘
            if (!activePortraits.ContainsKey(data.pawnID))
            {
                SetActivePortrait(data.pawnID, data.relativePath);
            }
        }

        public void RemoveArt(ArtData data)
        {
            if (artRegistry.ContainsKey(data.pawnID))
            {
                artRegistry[data.pawnID].list.Remove(data);
                // 如果删除的是当前立绘，移除激活状态
                if (activePortraits.ContainsKey(data.pawnID) && activePortraits[data.pawnID] == data.relativePath)
                {
                    activePortraits.Remove(data.pawnID);
                }
                // 清理指向该图的状态映射
                List<string> toRemove = new List<string>();
                foreach (var kv in statePortraits)
                {
                    if (kv.Key.StartsWith(data.pawnID + "|") && kv.Value == data.relativePath)
                        toRemove.Add(kv.Key);
                }
                foreach (var k in toRemove) statePortraits.Remove(k);
            }
        }

        // ✨ 设置当前立绘
        public void SetActivePortrait(string pawnID, string relativePath)
        {
            activePortraits[pawnID] = relativePath;
        }

        // ✨ 获取当前立绘路径
        public string GetActivePortraitPath(Pawn p)
        {
            if (p == null) return null;
            if (activePortraits.TryGetValue(p.ThingID, out string path))
            {
                return path;
            }
            return null; // 没有激活的立绘
        }

        public List<ArtData> GetArtForPawn(Pawn p)
        {
            if (p == null) return new List<ArtData>();
            string id = p.ThingID;
            if (artRegistry.ContainsKey(id)) return artRegistry[id].list;
            return new List<ArtData>();
        }

        private static string StateKey(string pawnID, PortraitState st)
        {
            return pawnID + "|" + (int)st;
        }

        public void SetStatePortrait(string pawnID, PortraitState st, string relativePath)
        {
            statePortraits[StateKey(pawnID, st)] = relativePath;
        }

        public void ClearAllStatesFor(string pawnID)
        {
            List<string> toRemove = new List<string>();
            foreach (var kv in statePortraits)
            {
                if (kv.Key.StartsWith(pawnID + "|")) toRemove.Add(kv.Key);
            }
            foreach (var k in toRemove) statePortraits.Remove(k);
        }

        public string GetStatePortraitPath(Pawn p, PortraitState st)
        {
            if (p == null) return null;
            string v;
            if (statePortraits.TryGetValue(StateKey(p.ThingID, st), out v)) return v;
            return null;
        }

        private bool IsPathBoundToState(string pawnID, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return false;
            string prefix = pawnID + "|";
            foreach (var kv in statePortraits)
            {
                if (kv.Value == relativePath && kv.Key.StartsWith(prefix)) return true;
            }
            return false;
        }

        /// <summary>找基础肖像用于状态表情编辑：Normal 映射优先，其次未绑定任何状态的最新作品，最后退回当前立绘</summary>
        public string FindBasePortraitPath(Pawn p)
        {
            if (p == null) return null;
            string id = p.ThingID;
            string normal;
            if (statePortraits.TryGetValue(StateKey(id, PortraitState.Normal), out normal) && !string.IsNullOrEmpty(normal))
                return normal;

            ArtData best = null;
            if (artRegistry.TryGetValue(id, out ArtDataListWrapper wrap) && wrap != null && wrap.list != null)
            {
                foreach (var a in wrap.list)
                {
                    if (a == null || string.IsNullOrEmpty(a.relativePath)) continue;
                    if (IsPathBoundToState(id, a.relativePath)) continue;
                    if (best == null || a.timestamp >= best.timestamp) best = a;
                }
            }
            if (best != null) return best.relativePath;

            string active;
            if (activePortraits.TryGetValue(id, out active) && !string.IsNullOrEmpty(active)) return active;
            return null;
        }

        // ✨ 立绘排版：按小人读取（没有覆盖时返回 false，调用方使用全局默认）
        public bool TryGetPortraitLayout(string pawnID, out PortraitLayout layout)
        {
            layout = null;
            if (string.IsNullOrEmpty(pawnID)) return false;
            if (portraitLayouts.TryGetValue(pawnID, out layout) && layout != null) return true;
            layout = null;
            return false;
        }

        public void SetPortraitLayout(string pawnID, PortraitLayout layout)
        {
            if (string.IsNullOrEmpty(pawnID) || layout == null) return;
            portraitLayouts[pawnID] = layout;
        }

        public void ClearPortraitLayout(string pawnID)
        {
            if (!string.IsNullOrEmpty(pawnID)) portraitLayouts.Remove(pawnID);
        }

        public void ClearAllPortraitLayouts()
        {
            portraitLayouts.Clear();
        }

        public List<PortraitState> GetStatesFor(string pawnID, string relativePath)        {
            List<PortraitState> result = new List<PortraitState>();
            foreach (var kv in statePortraits)
            {
                if (kv.Value == relativePath && kv.Key.StartsWith(pawnID + "|"))
                {
                    int idx;
                    if (int.TryParse(kv.Key.Substring(pawnID.Length + 1), out idx))
                        result.Add((PortraitState)idx);
                }
            }
            return result;
        }

        public IEnumerable<List<ArtData>> GetAllArts()
        {
            foreach (var wrapper in artRegistry.Values) yield return wrapper.list;
        }
    }

    public class ArtDataListWrapper : IExposable
    {
        public List<ArtData> list = new List<ArtData>();
        public void ExposeData() { Scribe_Collections.Look(ref list, "arts", LookMode.Deep); }
    }
}