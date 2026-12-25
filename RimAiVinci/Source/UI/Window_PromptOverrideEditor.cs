using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    /// <summary>
    /// 提示词工具窗口：提示词词典、特性覆盖、角色覆盖三个页签。
    /// 所有内容保存在 RimAiVinci 用户数据目录，跨存档共享，工坊更新不会覆盖。
    /// </summary>
    public class Window_PromptOverrideEditor : Window
    {
        private enum EditorTab { Dictionary, Traits, Pawns }
        private EditorTab currentTab = EditorTab.Dictionary;
        private Pawn targetPawn;

        // 词典页签
        private List<KeyValuePair<string, string>> dictEntries = new List<KeyValuePair<string, string>>();
        private string dictSearch = "";
        private int dictSelected = -1;
        private string dictOriginalKey = null;
        private string dictKey = "";
        private string dictValue = "";
        private Vector2 dictListScroll = Vector2.zero;

        // 特性覆盖页签
        private List<TraitOverrideEntry> traitEntries = new List<TraitOverrideEntry>();
        private int traitSelected = -1;
        private string traitOriginalKey = null;
        private string traitKey = "";
        private string traitPhrase = "";
        private Vector2 traitListScroll = Vector2.zero;

        // 角色覆盖页签
        private List<PawnOverrideEntry> pawnEntries = new List<PawnOverrideEntry>();
        private string pawnEditKey = "";
        private string pawnEditName = "";
        private string pawnAppearance = "";
        private string pawnApparel = "";
        private Vector2 pawnListScroll = Vector2.zero;
        private bool pawnFromTarget = false;

        private bool initialized = false;

        public override Vector2 InitialSize => new Vector2(860f, 640f);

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
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width - 100f, 30f), "RAV_PromptTools_Title".Translate());
            Text.Font = GameFont.Small;

            float tabY = 34f;
            float tabW = 150f;
            if (Widgets.ButtonText(new Rect(0f, tabY, tabW, 28f), "RAV_PromptTools_TabDict".Translate())) currentTab = EditorTab.Dictionary;
            if (Widgets.ButtonText(new Rect(tabW + 8f, tabY, tabW, 28f), "RAV_PromptTools_TabTrait".Translate())) currentTab = EditorTab.Traits;
            if (Widgets.ButtonText(new Rect((tabW + 8f) * 2f, tabY, tabW, 28f), "RAV_PromptTools_TabPawn".Translate())) currentTab = EditorTab.Pawns;

            float contentTop = 70f;
            float bottomH = 38f;
            Rect contentRect = new Rect(0f, contentTop, inRect.width, inRect.height - contentTop - bottomH - 4f);

            if (currentTab == EditorTab.Dictionary) DrawDictionaryTab(contentRect);
            else if (currentTab == EditorTab.Traits) DrawTraitTab(contentRect);
            else DrawPawnTab(contentRect);

            Rect closeRect = new Rect(inRect.width - 130f, inRect.height - 32f, 130f, 28f);
            if (Widgets.ButtonText(closeRect, "RAV_PromptTools_Close".Translate())) Close();
        }

        // ================= 词典页签 =================
        private void ReloadDictionary(int selectIndex = -1)
        {
            dictEntries = PromptDictionaryStore.GetEntries();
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

        private void DrawDictionaryTab(Rect rect)
        {
            float leftW = 290f;
            Rect leftRect = new Rect(rect.x, rect.y, leftW, rect.height);
            Rect rightRect = new Rect(rect.x + leftW + 10f, rect.y, rect.width - leftW - 10f, rect.height);
            Widgets.DrawMenuSection(leftRect);
            Widgets.DrawMenuSection(rightRect);

            // 左侧：搜索 + 列表
            Rect inner = leftRect.ContractedBy(8f);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "RAV_PromptTools_DictHint".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            dictSearch = Widgets.TextField(new Rect(inner.x, inner.y + 22f, inner.width, 26f), dictSearch ?? "");
            List<KeyValuePair<string, string>> filtered = GetFilteredDictionary();
            Rect listRect = new Rect(inner.x, inner.y + 54f, inner.width, inner.height - 54f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, Mathf.Max(listRect.height, filtered.Count * 28f));
            Widgets.BeginScrollView(listRect, ref dictListScroll, viewRect);
            float y = 0f;
            for (int i = 0; i < filtered.Count; i++)
            {
                KeyValuePair<string, string> kv = filtered[i];
                int realIndex = dictEntries.FindIndex(e => string.Equals(e.Key, kv.Key, StringComparison.OrdinalIgnoreCase));
                Rect row = new Rect(0f, y, viewRect.width, 26f);
                if (realIndex == dictSelected) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawHighlightIfMouseover(row);
                if (Widgets.ButtonInvisible(row))
                {
                    ApplyDictionarySelection(realIndex);
                }
                string label = kv.Key + " = " + kv.Value;
                Widgets.Label(new Rect(4f, y + 3f, viewRect.width - 8f, 22f), label);
                y += 28f;
            }
            Widgets.EndScrollView();

            // 右侧：编辑
            Rect ri = rightRect.ContractedBy(10f);
            Widgets.Label(new Rect(ri.x, ri.y, ri.width, 22f), "RAV_PromptTools_Key".Translate());
            dictKey = Widgets.TextField(new Rect(ri.x, ri.y + 22f, ri.width, 26f), dictKey ?? "");
            Widgets.Label(new Rect(ri.x, ri.y + 54f, ri.width, 22f), "RAV_PromptTools_Value".Translate());
            dictValue = Widgets.TextField(new Rect(ri.x, ri.y + 76f, ri.width, 26f), dictValue ?? "");

            float btnY = ri.y + 114f;
            float btnW = 112f;
            if (Widgets.ButtonText(new Rect(ri.x, btnY, btnW, 28f), "RAV_PromptTools_New".Translate()))
            {
                dictSelected = -1;
                dictOriginalKey = null;
                dictKey = "";
                dictValue = "";
            }
            if (Widgets.ButtonText(new Rect(ri.x + btnW + 6f, btnY, btnW, 28f), "RAV_PromptTools_Save".Translate())) SaveDictionaryEntry();
            if (Widgets.ButtonText(new Rect(ri.x + (btnW + 6f) * 2f, btnY, btnW, 28f), "RAV_PromptTools_Delete".Translate())) DeleteDictionaryEntry();
            if (Widgets.ButtonText(new Rect(ri.x, btnY + 34f, btnW * 2f, 28f), "RAV_PromptTools_RestoreDefaults".Translate()))
            {
                PromptDictionaryStore.RestoreDefaults();
                ReloadDictionary();
                Messages.Message("RAV_PromptTools_Restored".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(ri.x, btnY + 72f, ri.width, 40f), "RAV_PromptTools_DictPath".Translate(PromptDictionaryStore.StorePath));
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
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
            List<KeyValuePair<string, string>> list = PromptDictionaryStore.GetEntries();
            list.RemoveAll(kv => string.Equals(kv.Key, dictOriginalKey, StringComparison.OrdinalIgnoreCase));
            PromptDictionaryStore.SaveAll(list);
            ReloadDictionary();
            Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }

        // ================= 特性覆盖页签 =================
        private void ReloadTraits(int selectIndex = -1)
        {
            traitEntries = TraitOverrideStore.GetEntries();
            traitSelected = -1;
            traitOriginalKey = null;
            traitKey = "";
            traitPhrase = "";
            if (selectIndex >= 0 && selectIndex < traitEntries.Count)
            {
                traitSelected = selectIndex;
                traitOriginalKey = traitEntries[selectIndex].Key;
                traitKey = traitEntries[selectIndex].Key;
                traitPhrase = traitEntries[selectIndex].Phrase;
            }
        }

        private void DrawTraitTab(Rect rect)
        {
            float leftW = 290f;
            Rect leftRect = new Rect(rect.x, rect.y, leftW, rect.height);
            Rect rightRect = new Rect(rect.x + leftW + 10f, rect.y, rect.width - leftW - 10f, rect.height);
            Widgets.DrawMenuSection(leftRect);
            Widgets.DrawMenuSection(rightRect);

            Rect inner = leftRect.ContractedBy(8f);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 36f), "RAV_PromptTools_TraitHint".Translate());
            Text.Font = GameFont.Small;
            GUI.color = Color.white;

            Rect listRect = new Rect(inner.x, inner.y + 40f, inner.width, inner.height - 40f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, Mathf.Max(listRect.height, traitEntries.Count * 28f));
            Widgets.BeginScrollView(listRect, ref traitListScroll, viewRect);
            float y = 0f;
            for (int i = 0; i < traitEntries.Count; i++)
            {
                Rect row = new Rect(0f, y, viewRect.width, 26f);
                if (i == traitSelected) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawHighlightIfMouseover(row);
                if (Widgets.ButtonInvisible(row))
                {
                    traitSelected = i;
                    traitOriginalKey = traitEntries[i].Key;
                    traitKey = traitEntries[i].Key;
                    traitPhrase = traitEntries[i].Phrase;
                }
                string label = traitEntries[i].Key + " = " + traitEntries[i].Phrase;
                Widgets.Label(new Rect(4f, y + 3f, viewRect.width - 8f, 22f), label);
                y += 28f;
            }
            Widgets.EndScrollView();

            Rect ri = rightRect.ContractedBy(10f);
            Widgets.Label(new Rect(ri.x, ri.y, ri.width, 22f), "RAV_PromptTools_TraitKey".Translate());
            traitKey = Widgets.TextField(new Rect(ri.x, ri.y + 22f, ri.width, 26f), traitKey ?? "");
            Widgets.Label(new Rect(ri.x, ri.y + 54f, ri.width, 22f), "RAV_PromptTools_TraitPhrase".Translate());
            traitPhrase = Widgets.TextField(new Rect(ri.x, ri.y + 76f, ri.width, 26f), traitPhrase ?? "");

            float btnY = ri.y + 114f;
            float btnW = 112f;
            if (Widgets.ButtonText(new Rect(ri.x, btnY, btnW, 28f), "RAV_PromptTools_New".Translate()))
            {
                traitSelected = -1;
                traitOriginalKey = null;
                traitKey = "";
                traitPhrase = "";
            }
            if (Widgets.ButtonText(new Rect(ri.x + btnW + 6f, btnY, btnW, 28f), "RAV_PromptTools_Save".Translate())) SaveTraitEntry();
            if (Widgets.ButtonText(new Rect(ri.x + (btnW + 6f) * 2f, btnY, btnW, 28f), "RAV_PromptTools_Delete".Translate())) DeleteTraitEntry();
            if (Widgets.ButtonText(new Rect(ri.x, btnY + 34f, btnW * 2f, 28f), "RAV_PromptTools_RestoreDefaults".Translate()))
            {
                TraitOverrideStore.RestoreDefaults();
                ReloadTraits();
                Messages.Message("RAV_PromptTools_Restored".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(ri.x, btnY + 72f, ri.width, 40f), "RAV_PromptTools_TraitPath".Translate(TraitOverrideStore.StorePath));
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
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
            string phrase = (traitPhrase ?? "").Trim();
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

        // ================= 角色覆盖页签 =================
        private void ReloadPawns()
        {
            pawnEntries = PawnOverrideStore.GetEntries();
        }

        private void DrawPawnTab(Rect rect)
        {
            bool showList = targetPawn == null;
            float leftW = showList ? 290f : 0f;
            if (showList)
            {
                Rect leftRect = new Rect(rect.x, rect.y, leftW, rect.height);
                Widgets.DrawMenuSection(leftRect);
                Rect inner = leftRect.ContractedBy(8f);
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                Widgets.Label(new Rect(inner.x, inner.y, inner.width, 36f), "RAV_PromptTools_PawnListHint".Translate());
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                Rect listRect = new Rect(inner.x, inner.y + 40f, inner.width, inner.height - 40f);
                Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, Mathf.Max(listRect.height, pawnEntries.Count * 28f));
                Widgets.BeginScrollView(listRect, ref pawnListScroll, viewRect);
                float rowY = 0f;
                for (int i = 0; i < pawnEntries.Count; i++)
                {
                    PawnOverrideEntry e = pawnEntries[i];
                    Rect row = new Rect(0f, rowY, viewRect.width, 26f);
                    if (string.Equals(e.Key, pawnEditKey, StringComparison.OrdinalIgnoreCase)) Widgets.DrawHighlightSelected(row);
                    else Widgets.DrawHighlightIfMouseover(row);
                    if (Widgets.ButtonInvisible(row))
                    {
                        pawnEditKey = e.Key;
                        pawnEditName = string.IsNullOrEmpty(e.Name) ? e.Key : e.Name;
                        pawnAppearance = e.Appearance ?? "";
                        pawnApparel = e.Apparel ?? "";
                    }
                    Widgets.Label(new Rect(4f, rowY + 3f, viewRect.width - 8f, 22f), string.IsNullOrEmpty(e.Name) ? e.Key : e.Name);
                    rowY += 28f;
                }
                Widgets.EndScrollView();
            }

            Rect rightRect = new Rect(rect.x + (showList ? leftW + 10f : 0f), rect.y,
                rect.width - (showList ? leftW + 10f : 0f), rect.height);
            Widgets.DrawMenuSection(rightRect);
            Rect ri = rightRect.ContractedBy(10f);

            if (showList && string.IsNullOrEmpty(pawnEditKey))
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(ri, "RAV_PromptTools_NoPawn".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            string title = string.IsNullOrEmpty(pawnEditName) ? "RAV_PromptTools_PawnTitleUnknown".Translate() : "RAV_PromptTools_PawnTitle".Translate(pawnEditName, pawnEditKey);
            Widgets.Label(new Rect(ri.x, ri.y, ri.width, 22f), title);
            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(ri.x, ri.y + 22f, ri.width, 34f), "RAV_PromptTools_PawnHint".Translate());
            Text.Font = GameFont.Small;
            GUI.color = Color.white;

            float y = ri.y + 60f;
            float bottomButtons = 64f;
            float areaH = ri.height - 60f - bottomButtons;
            float eachH = Mathf.Max(60f, (areaH - 54f) / 2f);

            Widgets.Label(new Rect(ri.x, y, ri.width, 22f), "RAV_PromptTools_Appearance".Translate());
            y += 24f;
            pawnAppearance = Widgets.TextArea(new Rect(ri.x, y, ri.width, eachH), pawnAppearance ?? "");
            y += eachH + 8f;

            Widgets.Label(new Rect(ri.x, y, ri.width, 22f), "RAV_PromptTools_Apparel".Translate());
            y += 24f;
            pawnApparel = Widgets.TextArea(new Rect(ri.x, y, ri.width, eachH), pawnApparel ?? "");

            float btnY = ri.yMax - 30f;
            float btnW = 150f;
            if (Widgets.ButtonText(new Rect(ri.x, btnY, btnW, 28f), "RAV_PromptTools_Save".Translate())) SavePawnOverride(showList);
            if (Widgets.ButtonText(new Rect(ri.x + btnW + 8f, btnY, btnW, 28f), "RAV_PromptTools_Clear".Translate())) ClearPawnOverride(showList);
        }

        private void SavePawnOverride(bool listMode)
        {
            if (pawnFromTarget && targetPawn != null)
            {
                PawnOverrideStore.SetForPawn(targetPawn, pawnAppearance, pawnApparel);
            }
            else
            {
                if (string.IsNullOrEmpty(pawnEditKey))
                {
                    Messages.Message("RAV_PromptTools_SelectFirst".Translate(), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                PawnOverrideStore.SetByKey(pawnEditKey, pawnEditName, pawnAppearance, pawnApparel);
            }
            PawnOverrideEntry saved = null;
            if (pawnFromTarget && targetPawn != null) saved = PawnOverrideStore.GetForPawn(targetPawn);
            else saved = PawnOverrideStore.GetEntries().FirstOrDefault(e => string.Equals(e.Key, pawnEditKey, StringComparison.OrdinalIgnoreCase));
            if (saved == null)
            {
                pawnAppearance = "";
                pawnApparel = "";
            }
            if (listMode)
            {
                string oldKey = pawnEditKey;
                ReloadPawns();
                if (saved == null) { pawnEditKey = ""; pawnEditName = ""; }
                else pawnEditKey = oldKey;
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
            if (listMode) ReloadPawns();
            Messages.Message("RAV_PromptTools_Deleted".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
