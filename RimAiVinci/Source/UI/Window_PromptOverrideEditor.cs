using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    /// <summary>
    /// 提示词工具窗口：纸上画廊风格，左侧导航卡片，右侧词典、特性覆盖、角色覆盖工作区。
    /// 所有内容保存在 RimAiVinci 用户数据目录，跨存档共享，工坊更新不会覆盖。
    /// </summary>
    public class Window_PromptOverrideEditor : Window
    {
        private enum EditorTab { Dictionary, Traits, Pawns }
        private EditorTab currentTab = EditorTab.Dictionary;
        private Pawn targetPawn;

        // 词典页
        private List<KeyValuePair<string, string>> dictEntries = new List<KeyValuePair<string, string>>();
        private Dictionary<string, string> dictDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string dictSearch = "";
        private int dictSelected = -1;
        private string dictOriginalKey = null;
        private string dictKey = "";
        private string dictValue = "";
        private Vector2 dictListScroll = Vector2.zero;

        // 模组词条扫描
        private class ModScanItem
        {
            public string Key;
            public string Value;
            public string SourceMod;
            public string DefName;
            public bool AlreadyExists;
            public bool Selected;
        }
        private bool modScanOpen = false;
        private List<ModScanItem> modScanItems = new List<ModScanItem>();
        private string modScanSearch = "";
        private Vector2 modScanScroll = Vector2.zero;

        // 特性覆盖页
        private List<TraitOverrideEntry> traitEntries = new List<TraitOverrideEntry>();
        private Dictionary<string, string> traitDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string traitSearch = "";
        private int traitSelected = -1;
        private string traitOriginalKey = null;
        private string traitKey = "";
        private string traitPhrase = "";
        private bool traitIgnore = false;
        private Vector2 traitListScroll = Vector2.zero;

        // 特性选择器
        private class TraitPickerItem
        {
            public string Key;
            public string Label;
            public string SubLabel;
            public string SearchText;
        }
        private bool traitPickerOpen = false;
        private List<TraitPickerItem> traitPickerItems = new List<TraitPickerItem>();
        private string traitPickerSearch = "";
        private Vector2 traitPickerScroll = Vector2.zero;

        // 角色覆盖页
        private List<PawnOverrideEntry> pawnEntries = new List<PawnOverrideEntry>();
        private string pawnEditKey = "";
        private string pawnEditName = "";
        private string pawnAppearance = "";
        private string pawnApparel = "";
        private Vector2 pawnListScroll = Vector2.zero;
        private bool pawnFromTarget = false;

        private bool initialized = false;

        public override Vector2 InitialSize => new Vector2(940f, 700f);

        public Window_PromptOverrideEditor(Pawn pawn = null)
        {
            targetPawn = pawn;
            doCloseX = true;
            doCloseButton = false;
            draggable = true;
            resizeable = false;
        }

        public override void PreOpen()
        {
            base.PreOpen();
            if (!initialized)
            {
                ReloadDictionary();
                ReloadTraits();
                ReloadPawns();
                if (targetPawn != null)
                {
                    PawnOverrideEntry existing = PawnOverrideStore.GetForPawn(targetPawn);
                    pawnEditKey = PawnOverrideStore.GetPawnKey(targetPawn);
                    pawnEditName = PawnOverrideStore.GetPawnDisplayName(targetPawn);
                    pawnAppearance = existing != null ? existing.Appearance ?? "" : "";
                    pawnApparel = existing != null ? existing.Apparel ?? "" : "";
                    pawnFromTarget = true;
                }
                initialized = true;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);

            Rect headerRect = new Rect(0f, 0f, inRect.width, 58f);
            Rect headerRight = new Rect(inRect.width - 200f, 8f, 186f, 42f);
            RAVTheme.HeaderBand(headerRect, "RAV_PromptTools_Title".Translate(), "RAV_PromptTools_Subtitle".Translate(), headerRight);
            RAVTheme.Label(headerRight, "RAV_PromptTools_Summary".Translate(dictEntries.Count, traitEntries.Count), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleRight);

            float footerH = 44f;
            float contentTop = 68f;
            float contentBottom = inRect.height - footerH - 4f;
            float navW = 190f;

            Rect navRect = new Rect(14f, contentTop, navW, contentBottom - contentTop);
            Rect bodyRect = new Rect(navRect.xMax + 10f, contentTop, inRect.width - navRect.xMax - 24f, contentBottom - contentTop);
            DrawNav(navRect);

            RAVTheme.Card(bodyRect, false, false);
            Rect inner = bodyRect.ContractedBy(12f);

            if (currentTab == EditorTab.Dictionary) DrawDictionaryTab(inner);
            else if (currentTab == EditorTab.Traits) DrawTraitTab(inner);
            else DrawPawnTab(inner);

            Rect closeRect = new Rect(inRect.width - 14f - 120f, inRect.height - 36f, 120f, 28f);
            if (RAVTheme.ButtonText(closeRect, "RAV_PromptTools_Close".Translate())) Close();
        }

        private void DrawNav(Rect rect)
        {
            float cardH = 78f;
            float gap = 10f;
            DrawNavCard(new Rect(rect.x, rect.y, rect.width, cardH), EditorTab.Dictionary,
                "RAV_PromptTools_TabDict".Translate(), dictEntries.Count, "RAV_PromptTools_NavDictDesc".Translate());
            DrawNavCard(new Rect(rect.x, rect.y + cardH + gap, rect.width, cardH), EditorTab.Traits,
                "RAV_PromptTools_TabTrait".Translate(), traitEntries.Count, "RAV_PromptTools_NavTraitDesc".Translate());
            DrawNavCard(new Rect(rect.x, rect.y + (cardH + gap) * 2f, rect.width, cardH), EditorTab.Pawns,
                "RAV_PromptTools_TabPawn".Translate(), pawnEntries.Count, "RAV_PromptTools_NavPawnDesc".Translate());
        }

        private void DrawNavCard(Rect rect, EditorTab tab, string title, int count, string desc)
        {
            bool selected = currentTab == tab;
            bool hover = Mouse.IsOver(rect);
            if (selected)
            {
                RAVTheme.Shadow(rect);
                RAVTheme.RoundOutline(rect, RAVTheme.Accent, RAVTheme.Mat, 6f, 2f);
            }
            else
            {
                RAVTheme.Card(rect, hover, false);
            }
            RAVTheme.Label(new Rect(rect.x + 12f, rect.y + 9f, rect.width - 60f, 22f), title, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
            string countText = count.ToString();
            float badgeW = Mathf.Max(34f, BadgeWidth(countText));
            RAVTheme.Badge(new Rect(rect.xMax - badgeW - 10f, rect.y + 10f, badgeW, 18f), countText,
                selected ? RAVTheme.Accent : RAVTheme.Line, selected ? RAVTheme.Mat : RAVTheme.InkSoft);
            RAVTheme.Label(new Rect(rect.x + 12f, rect.y + 36f, rect.width - 22f, 34f), desc, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
            if (Widgets.ButtonInvisible(rect))
            {
                if (currentTab != tab) modScanOpen = false;
                currentTab = tab;
            }
        }

        private static float BadgeWidth(string text)
        {
            GameFont old = Text.Font;
            Text.Font = GameFont.Tiny;
            float w = Text.CalcSize(text ?? "").x + 14f;
            Text.Font = old;
            return w;
        }

        private static void DrawRowBadge(Rect row, string text, Color bg, Color fg)
        {
            float w = BadgeWidth(text);
            RAVTheme.Badge(new Rect(row.xMax - w - 8f, row.y + 6f, w, 17f), text, bg, fg);
        }

        // ================= 词典页 =================
        private void ReloadDictionary(int selectIndex = -1)
        {
            dictEntries = PromptDictionaryStore.GetEntries();
            dictDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in PromptDictionaryStore.GetDefaultEntries())
            {
                if (!dictDefaults.ContainsKey(kv.Key)) dictDefaults[kv.Key] = kv.Value;
            }
            ApplyDictionarySelection(selectIndex);
        }

        private void ApplyDictionarySelection(int selectIndex)
        {
            dictSelected = -1;
            dictOriginalKey = null;
            dictKey = "";
            dictValue = "";
            if (selectIndex >= 0 && selectIndex < dictEntries.Count)
            {
                dictSelected = selectIndex;
                dictOriginalKey = dictEntries[selectIndex].Key;
                dictKey = dictEntries[selectIndex].Key;
                dictValue = dictEntries[selectIndex].Value;
            }
        }

        private List<KeyValuePair<string, string>> GetFilteredDictionary()
        {
            string q = (dictSearch ?? "").Trim();
            if (q.Length == 0) return dictEntries;
            return dictEntries.Where(kv =>
                kv.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                kv.Value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private bool IsBuiltInDictionary(string key, string value)
        {
            string defVal;
            return key != null && dictDefaults.TryGetValue(key, out defVal) &&
                string.Equals(defVal, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void DrawDictionaryTab(Rect rect)
        {
            if (modScanOpen)
            {
                DrawModScanner(rect);
                return;
            }

            Rect toolbar = new Rect(rect.x, rect.y, rect.width, 30f);
            Rect searchRect = new Rect(toolbar.x, toolbar.y, 230f, 28f);
            dictSearch = RAVTheme.PaperTextField(searchRect, dictSearch ?? "");
            if (string.IsNullOrEmpty(dictSearch))
            {
                RAVTheme.Label(searchRect.ContractedBy(8f, 0f), "RAV_PromptTools_SearchDict".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }

            List<KeyValuePair<string, string>> filtered = GetFilteredDictionary();
            RAVTheme.Label(new Rect(searchRect.xMax + 10f, toolbar.y, 130f, 28f), "RAV_PromptTools_DictCount".Translate(filtered.Count, dictEntries.Count), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);

            float restoreW = 96f;
            float newW = 72f;
            float scanW = 90f;
            Rect restoreRect = new Rect(toolbar.xMax - restoreW, toolbar.y, restoreW, 28f);
            Rect newRect = new Rect(restoreRect.x - newW - 8f, toolbar.y, newW, 28f);
            Rect scanRect = new Rect(newRect.x - scanW - 8f, toolbar.y, scanW, 28f);
            if (RAVTheme.ButtonText(scanRect, "RAV_PromptTools_ScanMods".Translate())) OpenModScanner();
            if (RAVTheme.ButtonText(newRect, "RAV_PromptTools_New".Translate())) ApplyDictionarySelection(-1);
            if (RAVTheme.ButtonText(restoreRect, "RAV_PromptTools_RestoreDefaults".Translate()))
            {
                PromptDictionaryStore.RestoreDefaults();
                ReloadDictionary();
                BuildDictionaryDefaults();
                Messages.Message("RAV_PromptTools_Restored".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            float bodyTop = rect.y + 40f;
            float bodyH = rect.yMax - bodyTop;
            float listW = 326f;
            Rect listRect = new Rect(rect.x, bodyTop, listW, bodyH);
            Rect editRect = new Rect(listRect.xMax + 10f, bodyTop, rect.width - listW - 10f, bodyH);

            RAVTheme.RoundOutline(listRect, RAVTheme.Line, RAVTheme.Mat, 6f);
            Rect listInner = listRect.ContractedBy(6f);
            if (filtered.Count == 0)
            {
                RAVTheme.Label(listInner, "RAV_PromptTools_EmptyDict".Translate(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
            }
            else
            {
                float rowH = 44f;
                float rowGap = 4f;
                Rect viewRect = new Rect(0f, 0f, listInner.width - 16f, Mathf.Max(listInner.height, filtered.Count * (rowH + rowGap)));
                Widgets.BeginScrollView(listInner, ref dictListScroll, viewRect);
                float y = 0f;
                for (int i = 0; i < filtered.Count; i++)
                {
                    KeyValuePair<string, string> kv = filtered[i];
                    int realIndex = dictEntries.FindIndex(e => string.Equals(e.Key, kv.Key, StringComparison.OrdinalIgnoreCase));
                    Rect row = new Rect(0f, y, viewRect.width, rowH);
                    bool selected = realIndex == dictSelected;
                    bool hover = Mouse.IsOver(row);
                    RAVTheme.RoundOutline(row, selected ? RAVTheme.Accent : (hover ? RAVTheme.LineStrong : RAVTheme.Line),
                        selected ? RAVTheme.PanelAlt : RAVTheme.Mat, 4f, selected ? 2f : 1f);
                    Rect rowHit = new Rect(row.x, row.y, row.width - 44f, row.height);
                    if (Widgets.ButtonInvisible(rowHit)) ApplyDictionarySelection(realIndex);
                    string keyText = kv.Key.Length > 14 ? kv.Key.Substring(0, 14) + "..." : kv.Key;
                    RAVTheme.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 54f, 18f), keyText, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                    RAVTheme.Label(new Rect(row.x + 8f, row.y + 22f, row.width - 54f, 17f), kv.Value, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                    Rect delRect = new Rect(row.xMax - 40f, row.y + 11f, 34f, 22f);
                    if (RAVTheme.ButtonText(delRect, "RAV_PromptTools_Delete".Translate(), false, true, GameFont.Tiny))
                    {
                        DeleteDictionaryByKey(kv.Key);
                        break;
                    }
                    y += rowH + rowGap;
                }
                Widgets.EndScrollView();
            }

            RAVTheme.Card(editRect, false, false);
            Rect ri = editRect.ContractedBy(12f);
            bool editing = !string.IsNullOrEmpty(dictOriginalKey);
            RAVTheme.Label(new Rect(ri.x, ri.y, ri.width - 96f, 24f),
                editing ? "RAV_PromptTools_EditorTitleEdit".Translate() : "RAV_PromptTools_EditorTitleNew".Translate(),
                GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
            if (editing)
            {
                bool builtIn = IsBuiltInDictionary(dictOriginalKey, dictValue);
                RAVTheme.Badge(new Rect(ri.xMax - 68f, ri.y + 2f, 68f, 18f),
                    builtIn ? "RAV_PromptTools_BadgeBuiltIn".Translate() : "RAV_PromptTools_BadgeCustom".Translate(),
                    builtIn ? RAVTheme.InkSoft : RAVTheme.Accent, RAVTheme.Mat);
            }

            float yField = ri.y + 34f;
            RAVTheme.Label(new Rect(ri.x, yField, ri.width, 18f), "RAV_PromptTools_Key".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            dictKey = RAVTheme.PaperTextField(new Rect(ri.x, yField + 20f, ri.width, 28f), dictKey ?? "");
            yField += 58f;
            RAVTheme.Label(new Rect(ri.x, yField, ri.width, 18f), "RAV_PromptTools_Value".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            dictValue = RAVTheme.PaperTextField(new Rect(ri.x, yField + 20f, ri.width, 28f), dictValue ?? "");
            yField += 62f;

            float btnW = 84f;
            if (RAVTheme.ButtonFilled(new Rect(ri.x, yField, btnW, 28f), "RAV_PromptTools_Save".Translate(), RAVTheme.Accent, RAVTheme.Mat)) SaveDictionaryEntry();
            if (RAVTheme.ButtonText(new Rect(ri.x + btnW + 8f, yField, btnW, 28f), "RAV_PromptTools_Delete".Translate(), false, editing)) DeleteDictionaryEntry();

            float hintY = yField + 46f;
            RAVTheme.Divider(new Rect(ri.x, hintY, ri.width, 1f));
            RAVTheme.Label(new Rect(ri.x, hintY + 8f, ri.width, 34f), "RAV_PromptTools_DictHint".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
            RAVTheme.Label(new Rect(ri.x, hintY + 48f, ri.width, 54f), "RAV_PromptTools_DictPath".Translate(PromptDictionaryStore.StorePath), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.UpperLeft);
        }

        private void BuildDictionaryDefaults()
        {
            dictDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in PromptDictionaryStore.GetDefaultEntries())
            {
                if (!dictDefaults.ContainsKey(kv.Key)) dictDefaults[kv.Key] = kv.Value;
            }
        }

        private void SaveDictionaryEntry()
        {
            string key = (dictKey ?? "").Trim();
            string value = (dictValue ?? "").Trim();
            if (key.Length == 0 || value.Length == 0)
            {
                Messages.Message("RAV_PromptTools_EmptyKey".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<KeyValuePair<string, string>> list = PromptDictionaryStore.GetEntries();
            if (!string.IsNullOrEmpty(dictOriginalKey))
                list.RemoveAll(kv => string.Equals(kv.Key, dictOriginalKey, StringComparison.OrdinalIgnoreCase));
            list.RemoveAll(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
            list.Add(new KeyValuePair<string, string>(key, value));
            PromptDictionaryStore.SaveAll(list);
            ReloadDictionary();
            int idx = dictEntries.FindIndex(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
            ApplyDictionarySelection(idx);
            Messages.Message("RAV_PromptTools_Saved".Translate(), MessageTypeDefOf.TaskCompletion, false);
        }

        private void DeleteDictionaryEntry()
        {
            if (string.IsNullOrEmpty(dictOriginalKey)) return;
            DeleteDictionaryByKey(dictOriginalKey);
        }

        private void DeleteDictionaryByKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            List<KeyValuePair<string, string>> list = PromptDictionaryStore.GetEntries();
            list.RemoveAll(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
            PromptDictionaryStore.SaveAll(list);
            ReloadDictionary();
            Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }

        private void OpenModScanner()
        {
            try
            {
                List<PromptDictionaryStore.ModDictionaryCandidate> found = PromptDictionaryStore.ScanLoadedModItems();
                modScanItems = new List<ModScanItem>();
                foreach (PromptDictionaryStore.ModDictionaryCandidate c in found)
                {
                    modScanItems.Add(new ModScanItem
                    {
                        Key = c.Key,
                        Value = c.Value,
                        SourceMod = c.SourceMod,
                        DefName = c.DefName,
                        AlreadyExists = c.AlreadyExists,
                        Selected = !c.AlreadyExists
                    });
                }
            }
            catch (Exception ex)
            {
                modScanItems = new List<ModScanItem>();
                Log.Warning("[RimAiVinci] 扫描已加载模组物品失败: " + ex.Message);
                Messages.Message("RAV_PromptTools_ScanFailed".Translate(ex.Message), MessageTypeDefOf.RejectInput, false);
            }
            modScanSearch = "";
            modScanScroll = Vector2.zero;
            modScanOpen = true;
        }

        private static string TrimScanText(string text, int maxChars)
        {
            string value = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (value.Length <= maxChars) return value;
            return value.Substring(0, maxChars - 3) + "...";
        }

        private List<ModScanItem> GetFilteredModScanItems()
        {
            string q = (modScanSearch ?? "").Trim();
            if (q.Length == 0) return modScanItems;
            return modScanItems.Where(x =>
                (x.Key ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Value ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.SourceMod ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.DefName ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void DrawModScanner(Rect rect)
        {
            Rect toolbar = new Rect(rect.x, rect.y, rect.width, 30f);
            Rect backRect = new Rect(toolbar.x, toolbar.y, 92f, 28f);
            if (RAVTheme.ButtonText(backRect, "RAV_PromptTools_ScanBack".Translate())) modScanOpen = false;
            RAVTheme.Label(new Rect(backRect.xMax + 10f, toolbar.y, 240f, 28f),
                "RAV_PromptTools_ScanTitle".Translate(), GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);

            Rect searchRect = new Rect(toolbar.xMax - 230f, toolbar.y, 230f, 28f);
            modScanSearch = RAVTheme.PaperTextField(searchRect, modScanSearch ?? "");
            if (string.IsNullOrEmpty(modScanSearch))
            {
                RAVTheme.Label(searchRect.ContractedBy(8f, 0f), "RAV_PromptTools_ScanSearch".Translate(),
                    GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }

            int newCount = modScanItems.Count(x => !x.AlreadyExists);
            RAVTheme.Label(new Rect(rect.x, rect.y + 34f, rect.width, 18f),
                "RAV_PromptTools_ScanHint".Translate(modScanItems.Count, newCount), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(rect.x, rect.y + 52f, rect.width, 18f),
                "RAV_PromptTools_ScanHint2".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            List<ModScanItem> filtered = GetFilteredModScanItems();
            int selectedCount = modScanItems.Count(x => x.Selected);

            Rect actionRow = new Rect(rect.x, rect.y + 74f, rect.width, 28f);
            Rect selectNewRect = new Rect(actionRow.x, actionRow.y, 96f, 28f);
            Rect selectAllRect = new Rect(selectNewRect.xMax + 8f, actionRow.y, 64f, 28f);
            Rect clearRect = new Rect(selectAllRect.xMax + 8f, actionRow.y, 64f, 28f);
            if (RAVTheme.ButtonText(selectNewRect, "RAV_PromptTools_ScanSelectNew".Translate()))
            {
                foreach (ModScanItem item in filtered) item.Selected = !item.AlreadyExists;
            }
            if (RAVTheme.ButtonText(selectAllRect, "RAV_PromptTools_ScanSelectAll".Translate()))
            {
                foreach (ModScanItem item in filtered) item.Selected = true;
            }
            if (RAVTheme.ButtonText(clearRect, "RAV_PromptTools_ScanClear".Translate()))
            {
                foreach (ModScanItem item in filtered) item.Selected = false;
            }

            float importW = 120f;
            Rect importRect = new Rect(actionRow.xMax - importW, actionRow.y, importW, 28f);
            RAVTheme.Label(new Rect(importRect.x - 124f, actionRow.y, 116f, 28f),
                "RAV_PromptTools_ScanSelectedCount".Translate(selectedCount), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleRight);
            if (RAVTheme.ButtonFilled(importRect, "RAV_PromptTools_ScanImport".Translate(), RAVTheme.Accent, RAVTheme.Mat, GameFont.Small, selectedCount > 0))
            {
                ImportSelectedModItems();
                return;
            }

            Rect listRect = new Rect(rect.x, rect.y + 110f, rect.width, rect.yMax - (rect.y + 110f));
            RAVTheme.RoundOutline(listRect, RAVTheme.Line, RAVTheme.Mat, 6f);
            Rect listInner = listRect.ContractedBy(6f);
            if (filtered.Count == 0)
            {
                string emptyKey = modScanItems.Count == 0 ? "RAV_PromptTools_ScanEmpty" : "RAV_PromptTools_ScanNoMatch";
                RAVTheme.Label(listInner, emptyKey.Translate(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
                return;
            }

            float rowH = 48f;
            float rowGap = 4f;
            Rect viewRect = new Rect(0f, 0f, listInner.width - 16f, Mathf.Max(listInner.height, filtered.Count * (rowH + rowGap)));
            Widgets.BeginScrollView(listInner, ref modScanScroll, viewRect);
            float y = 0f;
            foreach (ModScanItem item in filtered)
            {
                Rect row = new Rect(0f, y, viewRect.width, rowH);
                bool hover = Mouse.IsOver(row);
                RAVTheme.RoundOutline(row, item.Selected ? RAVTheme.Accent : (hover ? RAVTheme.LineStrong : RAVTheme.Line),
                    item.Selected ? RAVTheme.PanelAlt : RAVTheme.Mat, 4f, item.Selected ? 2f : 1f);

                float keyRightPad = item.AlreadyExists ? 100f : 40f;
                RAVTheme.Label(new Rect(row.x + 8f, row.y + 4f, row.width - keyRightPad, 19f),
                    TrimScanText(item.Key, 24), GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                RAVTheme.Label(new Rect(row.x + 8f, row.y + 24f, row.width - 42f, 17f),
                    TrimScanText(item.Value + "  [" + item.SourceMod + "]", 88), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                if (item.AlreadyExists)
                {
                    string badge = "RAV_PromptTools_BadgeInDict".Translate();
                    float w = BadgeWidth(badge);
                    RAVTheme.Badge(new Rect(row.xMax - 28f - w - 4f, row.y + 15f, w, 18f), badge, RAVTheme.InkSoft, RAVTheme.Mat);
                }

                bool selected = item.Selected;
                RAVTheme.CheckboxLabeled(row, "", ref selected, GameFont.Small);
                item.Selected = selected;
                y += rowH + rowGap;
            }
            Widgets.EndScrollView();
        }

        private void ImportSelectedModItems()
        {
            List<ModScanItem> selected = modScanItems.Where(x => x.Selected).ToList();
            if (selected.Count == 0) return;
            List<KeyValuePair<string, string>> list = PromptDictionaryStore.GetEntries();
            int added = 0;
            int updated = 0;
            foreach (ModScanItem item in selected)
            {
                string key = (item.Key ?? "").Trim();
                string value = (item.Value ?? "").Trim();
                if (key.Length == 0 || value.Length == 0) continue;
                int idx = list.FindIndex(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    list[idx] = new KeyValuePair<string, string>(key, value);
                    updated++;
                }
                else
                {
                    list.Add(new KeyValuePair<string, string>(key, value));
                    added++;
                }
            }
            if (added == 0 && updated == 0) return;
            PromptDictionaryStore.SaveAll(list);
            ReloadDictionary();
            modScanOpen = false;
            Messages.Message("RAV_PromptTools_ScanImported".Translate(added, updated), MessageTypeDefOf.TaskCompletion, false);
        }

        // ================= 特性覆盖页 =================
        private void ReloadTraits(int selectIndex = -1)
        {
            traitEntries = TraitOverrideStore.GetEntries();
            traitDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (TraitOverrideEntry e in TraitOverrideStore.GetDefaultEntries())
            {
                if (!traitDefaults.ContainsKey(e.Key)) traitDefaults[e.Key] = e.Phrase;
            }
            traitSelected = -1;
            traitOriginalKey = null;
            traitKey = "";
            traitPhrase = "";
            traitIgnore = false;
            if (selectIndex >= 0 && selectIndex < traitEntries.Count)
            {
                ApplyTraitSelection(selectIndex);
            }
        }

        private void ApplyTraitSelection(int index)
        {
            traitSelected = -1;
            traitOriginalKey = null;
            traitKey = "";
            traitPhrase = "";
            traitIgnore = false;
            if (index >= 0 && index < traitEntries.Count)
            {
                TraitOverrideEntry e = traitEntries[index];
                traitSelected = index;
                traitOriginalKey = e.Key;
                traitKey = e.Key;
                traitIgnore = string.Equals((e.Phrase ?? "").Trim(), "IGNORE", StringComparison.OrdinalIgnoreCase);
                traitPhrase = traitIgnore ? "IGNORE" : (e.Phrase ?? "");
            }
        }

        private List<TraitOverrideEntry> GetFilteredTraits()
        {
            string q = (traitSearch ?? "").Trim();
            if (q.Length == 0) return traitEntries;
            return traitEntries.Where(e =>
                e.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (e.Phrase ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private bool IsBuiltInTrait(TraitOverrideEntry e)
        {
            string defVal;
            return e != null && traitDefaults.TryGetValue(e.Key, out defVal) &&
                string.Equals(defVal, (e.Phrase ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private bool IsIgnorePhrase(string phrase)
        {
            return string.Equals((phrase ?? "").Trim(), "IGNORE", StringComparison.OrdinalIgnoreCase);
        }

        private void DrawTraitTab(Rect rect)
        {
            if (traitPickerOpen)
            {
                DrawTraitPicker(rect);
                return;
            }

            Rect toolbar = new Rect(rect.x, rect.y, rect.width, 30f);
            Rect searchRect = new Rect(toolbar.x, toolbar.y, 210f, 28f);
            traitSearch = RAVTheme.PaperTextField(searchRect, traitSearch ?? "");
            if (string.IsNullOrEmpty(traitSearch))
            {
                RAVTheme.Label(searchRect.ContractedBy(8f, 0f), "RAV_PromptTools_SearchTrait".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }

            List<TraitOverrideEntry> filtered = GetFilteredTraits();
            RAVTheme.Label(new Rect(searchRect.xMax + 10f, toolbar.y, 110f, 28f), "RAV_PromptTools_TraitCount".Translate(filtered.Count, traitEntries.Count), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);

            float restoreW = 96f;
            float pickerW = 150f;
            Rect restoreRect = new Rect(toolbar.xMax - restoreW, toolbar.y, restoreW, 28f);
            Rect pickerRect = new Rect(restoreRect.x - pickerW - 8f, toolbar.y, pickerW, 28f);
            if (RAVTheme.ButtonText(pickerRect, "RAV_PromptTools_PickerOpen".Translate())) OpenTraitPicker();
            if (RAVTheme.ButtonText(restoreRect, "RAV_PromptTools_RestoreDefaults".Translate()))
            {
                TraitOverrideStore.RestoreDefaults();
                ReloadTraits();
                Messages.Message("RAV_PromptTools_Restored".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            float bodyTop = rect.y + 40f;
            float bodyH = rect.yMax - bodyTop;
            float listW = 326f;
            Rect listRect = new Rect(rect.x, bodyTop, listW, bodyH);
            Rect editRect = new Rect(listRect.xMax + 10f, bodyTop, rect.width - listW - 10f, bodyH);

            RAVTheme.RoundOutline(listRect, RAVTheme.Line, RAVTheme.Mat, 6f);
            Rect listInner = listRect.ContractedBy(6f);
            if (filtered.Count == 0)
            {
                RAVTheme.Label(listInner, "RAV_PromptTools_EmptyTrait".Translate(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
            }
            else
            {
                float rowH = 44f;
                float rowGap = 4f;
                Rect viewRect = new Rect(0f, 0f, listInner.width - 16f, Mathf.Max(listInner.height, filtered.Count * (rowH + rowGap)));
                Widgets.BeginScrollView(listInner, ref traitListScroll, viewRect);
                float y = 0f;
                for (int i = 0; i < filtered.Count; i++)
                {
                    TraitOverrideEntry e = filtered[i];
                    int realIndex = traitEntries.FindIndex(x => x.Degree == e.Degree && string.Equals(x.DefName, e.DefName, StringComparison.OrdinalIgnoreCase));
                    Rect row = new Rect(0f, y, viewRect.width, rowH);
                    bool selected = realIndex == traitSelected;
                    bool hover = Mouse.IsOver(row);
                    RAVTheme.RoundOutline(row, selected ? RAVTheme.Accent : (hover ? RAVTheme.LineStrong : RAVTheme.Line),
                        selected ? RAVTheme.PanelAlt : RAVTheme.Mat, 4f, selected ? 2f : 1f);
                    if (Widgets.ButtonInvisible(row)) ApplyTraitSelection(realIndex);
                    RAVTheme.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 68f, 18f), e.Key, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                    string sub = IsIgnorePhrase(e.Phrase) ? "RAV_PromptTools_BadgeIgnore".Translate().ToString() : e.Phrase;
                    RAVTheme.Label(new Rect(row.x + 8f, row.y + 22f, row.width - 68f, 17f), sub, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                    if (IsIgnorePhrase(e.Phrase))
                        DrawRowBadge(row, "RAV_PromptTools_BadgeIgnore".Translate(), RAVTheme.Danger, RAVTheme.Mat);
                    else if (IsBuiltInTrait(e))
                        DrawRowBadge(row, "RAV_PromptTools_BadgeBuiltIn".Translate(), RAVTheme.InkSoft, RAVTheme.Mat);
                    else
                        DrawRowBadge(row, "RAV_PromptTools_BadgeCustom".Translate(), RAVTheme.Accent, RAVTheme.Mat);
                    y += rowH + rowGap;
                }
                Widgets.EndScrollView();
            }

            RAVTheme.Card(editRect, false, false);
            Rect ri = editRect.ContractedBy(12f);
            bool editing = !string.IsNullOrEmpty(traitOriginalKey);
            RAVTheme.Label(new Rect(ri.x, ri.y, ri.width - 110f, 24f),
                editing ? "RAV_PromptTools_TraitEditorTitleEdit".Translate() : "RAV_PromptTools_TraitEditorTitleNew".Translate(),
                GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
            if (editing)
            {
                bool builtIn = IsBuiltInTrait(new TraitOverrideEntry { DefName = traitKey, Degree = null, Phrase = traitIgnore ? "IGNORE" : traitPhrase });
                string badge = traitIgnore ? "RAV_PromptTools_BadgeIgnore".Translate()
                    : (builtIn ? "RAV_PromptTools_BadgeBuiltIn".Translate() : "RAV_PromptTools_BadgeCustom".Translate());
                Color bg = traitIgnore ? RAVTheme.Danger : (builtIn ? RAVTheme.InkSoft : RAVTheme.Accent);
                RAVTheme.Badge(new Rect(ri.xMax - 68f, ri.y + 2f, 68f, 18f), badge, bg, RAVTheme.Mat);
            }

            float yField = ri.y + 34f;
            RAVTheme.Label(new Rect(ri.x, yField, ri.width, 18f), "RAV_PromptTools_TraitKey".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            traitKey = RAVTheme.PaperTextField(new Rect(ri.x, yField + 20f, ri.width, 28f), traitKey ?? "");
            yField += 58f;
            RAVTheme.Label(new Rect(ri.x, yField, ri.width, 18f), "RAV_PromptTools_TraitPhrase".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            traitPhrase = RAVTheme.PaperTextField(new Rect(ri.x, yField + 20f, ri.width, 28f), traitPhrase ?? "");
            yField += 58f;

            bool prevIgnore = traitIgnore;
            RAVTheme.CheckboxLabeled(new Rect(ri.x, yField, ri.width, 24f), "RAV_PromptTools_IgnoreTrait".Translate(), ref traitIgnore, GameFont.Small);
            if (traitIgnore != prevIgnore)
            {
                if (traitIgnore) traitPhrase = "IGNORE";
                else if (IsIgnorePhrase(traitPhrase)) traitPhrase = "";
            }
            RAVTheme.Label(new Rect(ri.x, yField + 26f, ri.width, 18f), "RAV_PromptTools_IgnoreHint".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            yField += 54f;

            float btnW = 84f;
            if (RAVTheme.ButtonFilled(new Rect(ri.x, yField, btnW, 28f), "RAV_PromptTools_Save".Translate(), RAVTheme.Accent, RAVTheme.Mat)) SaveTraitEntry();
            if (RAVTheme.ButtonText(new Rect(ri.x + btnW + 8f, yField, btnW, 28f), "RAV_PromptTools_Delete".Translate(), false, editing)) DeleteTraitEntry();

            float hintY = yField + 46f;
            RAVTheme.Divider(new Rect(ri.x, hintY, ri.width, 1f));
            RAVTheme.Label(new Rect(ri.x, hintY + 8f, ri.width, 34f), "RAV_PromptTools_TraitHint".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
            RAVTheme.Label(new Rect(ri.x, hintY + 48f, ri.width, 54f), "RAV_PromptTools_TraitPath".Translate(TraitOverrideStore.StorePath), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.UpperLeft);
        }

        private void OpenTraitPicker()
        {
            traitPickerItems = BuildTraitPickerItems();
            traitPickerSearch = "";
            traitPickerScroll = Vector2.zero;
            traitPickerOpen = true;
        }

        private List<TraitPickerItem> BuildTraitPickerItems()
        {
            List<TraitPickerItem> items = new List<TraitPickerItem>();
            foreach (TraitDef def in DefDatabase<TraitDef>.AllDefs)
            {
                if (def == null) continue;
                string defLabel = def.LabelCap;
                List<TraitDegreeData> degrees = def.degreeDatas;
                if (degrees != null && degrees.Count > 0)
                {
                    if (degrees.Count == 1)
                    {
                        TraitDegreeData dd = degrees[0];
                        items.Add(new TraitPickerItem
                        {
                            Key = def.defName,
                            Label = defLabel,
                            SubLabel = def.defName,
                            SearchText = (defLabel + " " + def.defName).ToLowerInvariant()
                        });
                    }
                    else
                    {
                        foreach (TraitDegreeData dd in degrees)
                        {
                            if (dd == null) continue;
                            string degreeLabel = !string.IsNullOrEmpty(dd.label) ? dd.label.CapitalizeFirst() : defLabel;
                            string key = def.defName + ":" + dd.degree;
                            items.Add(new TraitPickerItem
                            {
                                Key = key,
                                Label = defLabel + " - " + degreeLabel,
                                SubLabel = key,
                                SearchText = (defLabel + " " + degreeLabel + " " + key).ToLowerInvariant()
                            });
                        }
                    }
                }
                else
                {
                    items.Add(new TraitPickerItem
                    {
                        Key = def.defName,
                        Label = defLabel,
                        SubLabel = def.defName,
                        SearchText = (defLabel + " " + def.defName).ToLowerInvariant()
                    });
                }
            }
            items.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase));
            return items;
        }

        private void DrawTraitPicker(Rect rect)
        {
            Rect toolbar = new Rect(rect.x, rect.y, rect.width, 30f);
            Rect backRect = new Rect(toolbar.x, toolbar.y, 92f, 28f);
            if (RAVTheme.ButtonText(backRect, "RAV_PromptTools_PickerBack".Translate())) traitPickerOpen = false;
            RAVTheme.Label(new Rect(backRect.xMax + 10f, toolbar.y, 240f, 28f), "RAV_PromptTools_PickerTitle".Translate(), GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);

            Rect searchRect = new Rect(toolbar.xMax - 260f, toolbar.y, 260f, 28f);
            traitPickerSearch = RAVTheme.PaperTextField(searchRect, traitPickerSearch ?? "");
            if (string.IsNullOrEmpty(traitPickerSearch))
            {
                RAVTheme.Label(searchRect.ContractedBy(8f, 0f), "RAV_PromptTools_PickerSearch".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }

            RAVTheme.Label(new Rect(rect.x, rect.y + 34f, rect.width, 18f), "RAV_PromptTools_PickerHint".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);

            string q = (traitPickerSearch ?? "").Trim().ToLowerInvariant();
            List<TraitPickerItem> filtered = q.Length == 0 ? traitPickerItems : traitPickerItems.Where(x => x.SearchText.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Rect listRect = new Rect(rect.x, rect.y + 58f, rect.width, rect.yMax - (rect.y + 58f));
            RAVTheme.RoundOutline(listRect, RAVTheme.Line, RAVTheme.Mat, 6f);
            Rect listInner = listRect.ContractedBy(6f);
            if (filtered.Count == 0)
            {
                RAVTheme.Label(listInner, "RAV_PromptTools_EmptyPicker".Translate(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
                return;
            }

            float rowH = 36f;
            float rowGap = 3f;
            Rect viewRect = new Rect(0f, 0f, listInner.width - 16f, Mathf.Max(listInner.height, filtered.Count * (rowH + rowGap)));
            Widgets.BeginScrollView(listInner, ref traitPickerScroll, viewRect);
            float y = 0f;
            foreach (TraitPickerItem item in filtered)
            {
                Rect row = new Rect(0f, y, viewRect.width, rowH);
                bool hover = Mouse.IsOver(row);
                RAVTheme.RoundOutline(row, hover ? RAVTheme.Accent : RAVTheme.Line, hover ? RAVTheme.PanelAlt : RAVTheme.Mat, 4f);
                if (Widgets.ButtonInvisible(row))
                {
                    SelectTraitFromPicker(item);
                    break;
                }
                RAVTheme.Label(new Rect(row.x + 8f, row.y + 2f, row.width - 180f, 18f), item.Label, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                RAVTheme.Label(new Rect(row.x + 8f, row.y + 19f, row.width - 180f, 15f), item.SubLabel, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                TraitOverrideEntry existing = traitEntries.FirstOrDefault(e => string.Equals(e.Key, item.Key, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    bool ignore = IsIgnorePhrase(existing.Phrase);
                    string badge = ignore ? "RAV_PromptTools_BadgeIgnore".Translate() : "RAV_PromptTools_BadgeSaved".Translate();
                    Color bg = ignore ? RAVTheme.Danger : RAVTheme.Positive;
                    float w = BadgeWidth(badge);
                    RAVTheme.Badge(new Rect(row.xMax - w - 8f, row.y + 9f, w, 18f), badge, bg, RAVTheme.Mat);
                }
                y += rowH + rowGap;
            }
            Widgets.EndScrollView();
        }

        private void SelectTraitFromPicker(TraitPickerItem item)
        {
            traitPickerOpen = false;
            int idx = traitEntries.FindIndex(e => string.Equals(e.Key, item.Key, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                ApplyTraitSelection(idx);
            }
            else
            {
                traitSelected = -1;
                traitOriginalKey = null;
                traitKey = item.Key;
                traitPhrase = "";
                traitIgnore = false;
            }
        }

        private static void ParseTraitKey(string rawKey, out string defName, out int? degree)
        {
            defName = (rawKey ?? "").Trim();
            degree = null;
            int colon = defName.LastIndexOf(':');
            if (colon > 0 && colon < defName.Length - 1)
            {
                int d;
                if (int.TryParse(defName.Substring(colon + 1).Trim(), out d))
                {
                    defName = defName.Substring(0, colon).Trim();
                    degree = d;
                }
            }
        }

        private void SaveTraitEntry()
        {
            string key = (traitKey ?? "").Trim();
            string phrase = traitIgnore ? "IGNORE" : (traitPhrase ?? "").Trim();
            if (key.Length == 0 || phrase.Length == 0)
            {
                Messages.Message("RAV_PromptTools_EmptyKey".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            string defName;
            int? degree;
            ParseTraitKey(key, out defName, out degree);
            if (defName.Length == 0)
            {
                Messages.Message("RAV_PromptTools_EmptyKey".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<TraitOverrideEntry> list = TraitOverrideStore.GetEntries();
            if (!string.IsNullOrEmpty(traitOriginalKey))
            {
                string oldDef;
                int? oldDeg;
                ParseTraitKey(traitOriginalKey, out oldDef, out oldDeg);
                list.RemoveAll(e => e.Degree == oldDeg && string.Equals(e.DefName, oldDef, StringComparison.OrdinalIgnoreCase));
            }
            list.RemoveAll(e => e.Degree == degree && string.Equals(e.DefName, defName, StringComparison.OrdinalIgnoreCase));
            list.Add(new TraitOverrideEntry { DefName = defName, Degree = degree, Phrase = phrase });
            TraitOverrideStore.SaveAll(list);
            List<TraitOverrideEntry> reloaded = TraitOverrideStore.GetEntries();
            int idx = reloaded.FindIndex(e => e.Degree == degree && string.Equals(e.DefName, defName, StringComparison.OrdinalIgnoreCase));
            traitEntries = reloaded;
            ReloadTraits(idx);
            Messages.Message("RAV_PromptTools_Saved".Translate(), MessageTypeDefOf.TaskCompletion, false);
        }

        private void DeleteTraitEntry()
        {
            if (string.IsNullOrEmpty(traitOriginalKey)) return;
            string oldDef;
            int? oldDeg;
            ParseTraitKey(traitOriginalKey, out oldDef, out oldDeg);
            List<TraitOverrideEntry> list = TraitOverrideStore.GetEntries();
            list.RemoveAll(e => e.Degree == oldDeg && string.Equals(e.DefName, oldDef, StringComparison.OrdinalIgnoreCase));
            TraitOverrideStore.SaveAll(list);
            ReloadTraits();
            Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }

        // ================= 角色覆盖页 =================
        private void ReloadPawns()
        {
            pawnEntries = PawnOverrideStore.GetEntries();
        }

        private void DrawPawnTab(Rect rect)
        {
            bool showList = targetPawn == null;
            float listW = showList ? 246f : 0f;
            if (showList)
            {
                ReloadPawnsIfNeeded();
                Rect listRect = new Rect(rect.x, rect.y, listW, rect.height);
                RAVTheme.RoundOutline(listRect, RAVTheme.Line, RAVTheme.Mat, 6f);
                Rect listInner = listRect.ContractedBy(6f);
                RAVTheme.Label(new Rect(listInner.x + 4f, listInner.y + 2f, listInner.width - 8f, 20f),
                    "RAV_PromptTools_PawnListHint".Translate() + " (" + pawnEntries.Count + ")", GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                Rect scrollRect = new Rect(listInner.x, listInner.y + 26f, listInner.width, listInner.height - 26f);
                if (pawnEntries.Count == 0)
                {
                    RAVTheme.Label(scrollRect, "RAV_PromptTools_PawnListEmpty".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
                }
                else
                {
                    float rowH = 44f;
                    Rect viewRect = new Rect(0f, 0f, scrollRect.width - 16f, Mathf.Max(scrollRect.height, pawnEntries.Count * (rowH + 4f)));
                    Widgets.BeginScrollView(scrollRect, ref pawnListScroll, viewRect);
                    float rowY = 0f;
                    for (int i = 0; i < pawnEntries.Count; i++)
                    {
                        PawnOverrideEntry e = pawnEntries[i];
                        Rect row = new Rect(0f, rowY, viewRect.width, rowH);
                        bool selected = string.Equals(e.Key, pawnEditKey, StringComparison.OrdinalIgnoreCase);
                        bool hover = Mouse.IsOver(row);
                        RAVTheme.RoundOutline(row, selected ? RAVTheme.Accent : (hover ? RAVTheme.LineStrong : RAVTheme.Line),
                            selected ? RAVTheme.PanelAlt : RAVTheme.Mat, 4f, selected ? 2f : 1f);
                        if (Widgets.ButtonInvisible(row))
                        {
                            pawnEditKey = e.Key;
                            pawnEditName = string.IsNullOrEmpty(e.Name) ? e.Key : e.Name;
                            pawnAppearance = e.Appearance ?? "";
                            pawnApparel = e.Apparel ?? "";
                        }
                        string name = string.IsNullOrEmpty(e.Name) ? e.Key : e.Name;
                        RAVTheme.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 16f, 18f), name, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                        bool hasAppearance = !string.IsNullOrWhiteSpace(e.Appearance);
                        bool hasApparel = !string.IsNullOrWhiteSpace(e.Apparel);
                        string sub = (hasAppearance ? "RAV_PromptTools_Appearance".Translate().ToString() : "") +
                            (hasAppearance && hasApparel ? " / " : "") +
                            (hasApparel ? "RAV_PromptTools_Apparel".Translate().ToString() : "");
                        RAVTheme.Label(new Rect(row.x + 8f, row.y + 22f, row.width - 16f, 17f), sub, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                        rowY += rowH + 4f;
                    }
                    Widgets.EndScrollView();
                }
            }

            Rect editorRect = new Rect(rect.x + (showList ? listW + 10f : 0f), rect.y,
                rect.width - (showList ? listW + 10f : 0f), rect.height);
            RAVTheme.Card(editorRect, false, false);
            Rect ri = editorRect.ContractedBy(12f);

            bool locked = pawnFromTarget && targetPawn != null;
            if (showList && string.IsNullOrEmpty(pawnEditKey))
            {
                RAVTheme.Label(ri, "RAV_PromptTools_NoPawn".Translate(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
                return;
            }

            PawnOverrideEntry savedEntry = null;
            if (locked)
            {
                savedEntry = PawnOverrideStore.GetForPawn(targetPawn);
            }
            else
            {
                savedEntry = PawnOverrideStore.GetEntries().FirstOrDefault(e => string.Equals(e.Key, pawnEditKey, StringComparison.OrdinalIgnoreCase));
            }
            bool hasSaved = savedEntry != null && !savedEntry.IsEmpty;

            Rect infoRect = new Rect(ri.x, ri.y, ri.width, 54f);
            RAVTheme.RoundOutline(infoRect, RAVTheme.Line, RAVTheme.Mat, 6f);
            string pawnTitle = string.IsNullOrEmpty(pawnEditName)
                ? "RAV_PromptTools_PawnTitleUnknown".Translate()
                : "RAV_PromptTools_PawnTitle".Translate(pawnEditName, pawnEditKey);
            RAVTheme.Label(new Rect(infoRect.x + 10f, infoRect.y + 6f, infoRect.width - 130f, 22f), pawnTitle, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(infoRect.x + 10f, infoRect.y + 27f, infoRect.width - 20f, 18f), "RAV_PromptTools_PawnHint".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            string stateText = hasSaved ? "RAV_PromptTools_BadgeSaved".Translate() : "RAV_PromptTools_BadgeAuto".Translate();
            float badgeW = BadgeWidth(stateText);
            RAVTheme.Badge(new Rect(infoRect.xMax - badgeW - 10f, infoRect.y + 8f, badgeW, 18f), stateText,
                hasSaved ? RAVTheme.Positive : RAVTheme.Line, hasSaved ? RAVTheme.Mat : RAVTheme.InkSoft);

            float y = ri.y + 66f;
            float bottomReserved = 42f;
            float avail = ri.yMax - y - bottomReserved;
            float eachH = Mathf.Max(70f, (avail - 52f) / 2f);
            RAVTheme.Label(new Rect(ri.x, y, ri.width, 18f), "RAV_PromptTools_Appearance".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            y += 20f;
            pawnAppearance = RAVTheme.PaperTextArea(new Rect(ri.x, y, ri.width, eachH), pawnAppearance ?? "");
            y += eachH + 12f;
            RAVTheme.Label(new Rect(ri.x, y, ri.width, 18f), "RAV_PromptTools_Apparel".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
            y += 20f;
            pawnApparel = RAVTheme.PaperTextArea(new Rect(ri.x, y, ri.width, eachH), pawnApparel ?? "");

            float btnY = ri.yMax - 28f;
            float btnW = 96f;
            if (RAVTheme.ButtonFilled(new Rect(ri.x, btnY, btnW, 28f), "RAV_PromptTools_Save".Translate(), RAVTheme.Accent, RAVTheme.Mat)) SavePawnOverride(showList);
            if (RAVTheme.ButtonText(new Rect(ri.x + btnW + 8f, btnY, 138f, 28f), "RAV_PromptTools_Clear".Translate(), false, hasSaved || !string.IsNullOrEmpty(pawnAppearance) || !string.IsNullOrEmpty(pawnApparel))) ClearPawnOverride(showList);
        }

        private void ReloadPawnsIfNeeded()
        {
            pawnEntries = PawnOverrideStore.GetEntries();
        }

        private void SavePawnOverride(bool listMode)
        {
            if (pawnFromTarget && targetPawn != null)
            {
                PawnOverrideStore.SetForPawn(targetPawn, pawnAppearance, pawnApparel);
                PawnOverrideEntry saved = PawnOverrideStore.GetForPawn(targetPawn);
                if (saved == null)
                {
                    pawnAppearance = "";
                    pawnApparel = "";
                }
            }
            else
            {
                if (string.IsNullOrEmpty(pawnEditKey))
                {
                    Messages.Message("RAV_PromptTools_SelectFirst".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                string key = pawnEditKey;
                if (string.IsNullOrWhiteSpace(pawnAppearance) && string.IsNullOrWhiteSpace(pawnApparel))
                {
                    PawnOverrideStore.RemoveByKey(key);
                    pawnEditKey = "";
                    pawnEditName = "";
                    pawnAppearance = "";
                    pawnApparel = "";
                    ReloadPawns();
                    Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
                    return;
                }
                PawnOverrideStore.SetByKey(key, pawnEditName, pawnAppearance, pawnApparel);
                PawnOverrideEntry saved = PawnOverrideStore.GetEntries().FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
                ReloadPawns();
                if (saved == null)
                {
                    pawnEditKey = "";
                    pawnEditName = "";
                    pawnAppearance = "";
                    pawnApparel = "";
                }
                else
                {
                    pawnEditKey = saved.Key;
                    pawnEditName = string.IsNullOrEmpty(saved.Name) ? saved.Key : saved.Name;
                    pawnAppearance = saved.Appearance ?? "";
                    pawnApparel = saved.Apparel ?? "";
                }
            }
            Messages.Message("RAV_PromptTools_Saved".Translate(), MessageTypeDefOf.TaskCompletion, false);
        }

        private void ClearPawnOverride(bool listMode)
        {
            if (pawnFromTarget && targetPawn != null)
            {
                PawnOverrideStore.SetForPawn(targetPawn, "", "");
            }
            else
            {
                if (string.IsNullOrEmpty(pawnEditKey))
                {
                    Messages.Message("RAV_PromptTools_SelectFirst".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                PawnOverrideStore.RemoveByKey(pawnEditKey);
                pawnEditKey = "";
                pawnEditName = "";
            }
            pawnAppearance = "";
            pawnApparel = "";
            ReloadPawns();
            Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
