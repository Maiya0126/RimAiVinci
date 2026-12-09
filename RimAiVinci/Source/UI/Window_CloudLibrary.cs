using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class Window_CloudLibrary : MainTabWindow
    {
        private const int PageSize = 24;
        private const float CardGap = 10f;
        private const float CardHeight = 200f;

        private static readonly Color CardBg = new Color(0.13f, 0.13f, 0.15f, 0.9f);
        private static readonly Color SelectedFilter = new Color(0.35f, 0.32f, 0.16f, 0.9f);

        private string search = "";
        private int originFilter = 0;   // 0 全部，1 原创，2 转载
        private int typeFilter = -1;    // -1 全部，0 人类，1 动物，2 机械
        private int page = 0;

        private Vector2 scrollCards = Vector2.zero;
        private bool requestedOnce;

        private List<CloudIndexEntry> filtered = new List<CloudIndexEntry>();
        private string filteredSignature = "";

        public override Vector2 InitialSize => new Vector2(1120f, 760f);

        public Window_CloudLibrary()
        {
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
        }

        public override void PreOpen()
        {
            base.PreOpen();
            CloudService.EnsureMirror(null);
        }

        public override void PostClose()
        {
            base.PostClose();
            CloudService.ClearCaches();
        }

        public override void DoWindowContents(Rect inRect)
        {
            CloudService.Pump();

            if (!CloudConfig.IsReady)
            {
                DrawNotConfigured(inRect);
                return;
            }

            EnsureIndex();

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, 320, 32), "RAV_Cloud_Title".Translate());
            Text.Font = GameFont.Small;

            Rect refreshRect = new Rect(inRect.width - 110, 2, 110, 28);
            if (Widgets.ButtonText(refreshRect, "RAV_Cloud_Refresh".Translate()))
            {
                page = 0;
                CloudService.RefreshIndex((ok) => { RefreshFiltered(true); });
            }

            Rect statusRect = new Rect(0, 32, inRect.width - 120, 22);
            GUI.color = string.IsNullOrEmpty(CloudService.LastError) ? new Color(0.7f, 0.7f, 0.7f) : Color.red;
            Widgets.Label(statusRect, StatusText());
            GUI.color = Color.white;

            float top = 60f;
            float leftWidth = 210f;
            Rect leftRect = new Rect(0, top, leftWidth, inRect.height - top - 34);
            DrawFilters(leftRect);

            Rect gridRect = new Rect(leftWidth + 10, top, inRect.width - leftWidth - 10, inRect.height - top - 34);
            DrawGrid(gridRect);

            DrawPagination(new Rect(0, inRect.height - 30, inRect.width, 30));
        }

        private void DrawNotConfigured(Rect inRect)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(inRect.ContractedBy(40), "RAV_Cloud_NotConfigured".Translate());
            Text.Anchor = TextAnchor.UpperLeft;

            string hint = "RAV_Cloud_ConfigHint".Translate();
            Rect hintRect = new Rect(inRect.width * 0.1f, inRect.height * 0.55f, inRect.width * 0.8f, 60f);
            GUI.color = new Color(0.7f, 0.7f, 0.7f);
            Widgets.Label(hintRect, hint);
            GUI.color = Color.white;
        }

        private void EnsureIndex()
        {
            if (!CloudService.IsLoaded && !CloudService.IsLoading && !requestedOnce)
            {
                requestedOnce = true;
                CloudService.RefreshIndex((ok) => { RefreshFiltered(true); });
            }
        }

        private string StatusText()
        {
            if (CloudService.IsLoading) return "RAV_Cloud_Loading".Translate();

            if (!string.IsNullOrEmpty(CloudService.LastError))
            {
                return "RAV_Cloud_LoadFailed".Translate(CloudErrorText(CloudService.LastError));
            }

            string mirror = string.IsNullOrEmpty(CloudService.MirrorName) ? "GitHub" : CloudService.MirrorName;
            string latency = CloudService.MirrorLatency >= 0 ? (CloudService.MirrorLatency + " ms") : "-";
            return "RAV_Cloud_Status".Translate(mirror, latency, CloudService.Count);
        }

        public static string CloudErrorText(string code)
        {
            if (string.IsNullOrEmpty(code)) return "RAV_Cloud_Error_Unknown".Translate();
            if (code.StartsWith("http_")) return "RAV_Cloud_Error_Http".Translate(code.Substring(5));

            string key = "RAV_Cloud_Error_" + code;
            string text = key.Translate();
            if (text == key) return "RAV_Cloud_Error_Unknown".Translate(code);
            return text;
        }

        private void DrawFilters(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8);

            float y = inner.y;
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 20), "RAV_Cloud_Search".Translate());
            GUI.color = Color.white;
            y += 20f;
            search = Widgets.TextField(new Rect(inner.x, y, inner.width, 26), search ?? "");
            y += 34f;

            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 20), "RAV_Cloud_Filter".Translate());
            GUI.color = Color.white;
            y += 20f;

            if (DrawFilterButton(new Rect(inner.x, y, inner.width, 24), "RAV_Cloud_Filter_All".Translate(), originFilter == 0)) originFilter = 0;
            y += 26f;
            if (DrawFilterButton(new Rect(inner.x, y, inner.width, 24), "RAV_Cloud_Filter_Original".Translate(), originFilter == 1)) originFilter = 1;
            y += 26f;
            if (DrawFilterButton(new Rect(inner.x, y, inner.width, 24), "RAV_Cloud_Filter_Repost".Translate(), originFilter == 2)) originFilter = 2;
            y += 32f;

            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 20), "RAV_Cloud_Type".Translate());
            GUI.color = Color.white;
            y += 20f;

            float bw = (inner.width - 6) / 2f;
            if (DrawFilterButton(new Rect(inner.x, y, bw, 24), "RAV_Cloud_Type_All".Translate(), typeFilter == -1)) typeFilter = -1;
            if (DrawFilterButton(new Rect(inner.x + bw + 6, y, bw, 24), "RAV_Cloud_Type_Human".Translate(), typeFilter == 0)) typeFilter = 0;
            y += 26f;
            if (DrawFilterButton(new Rect(inner.x, y, bw, 24), "RAV_Cloud_Type_Animal".Translate(), typeFilter == 1)) typeFilter = 1;
            if (DrawFilterButton(new Rect(inner.x + bw + 6, y, bw, 24), "RAV_Cloud_Type_Mechanoid".Translate(), typeFilter == 2)) typeFilter = 2;
            y += 32f;

            GUI.color = new Color(0.65f, 0.65f, 0.65f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 40), "RAV_Cloud_PromptFirstHint".Translate());
            GUI.color = Color.white;

            RefreshFiltered(false);
        }

        private bool DrawFilterButton(Rect rect, string label, bool selected)
        {
            if (selected) Widgets.DrawBoxSolid(rect, SelectedFilter);
            else Widgets.DrawHighlightIfMouseover(rect);
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = selected ? new Color(1f, 0.85f, 0.3f) : Color.white;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.ButtonInvisible(rect);
        }

        private void DrawGrid(Rect rect)
        {
            if (filtered.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.7f, 0.7f, 0.7f);
                string key = CloudService.IsLoaded ? "RAV_Cloud_NoMatch" : "RAV_Cloud_Empty";
                Widgets.Label(rect, key.Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            int cols = Mathf.Max(2, Mathf.FloorToInt(rect.width / 210f));
            float cardW = (rect.width - (cols - 1) * CardGap) / cols;
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);
            int start = page * PageSize;
            int end = Mathf.Min(filtered.Count, start + PageSize);
            int rows = Mathf.CeilToInt((end - start) / (float)cols);

            Rect viewRect = new Rect(0, 0, rect.width - 16, rows * (CardHeight + CardGap));
            Widgets.BeginScrollView(rect, ref scrollCards, viewRect);

            for (int i = start; i < end; i++)
            {
                int index = i - start;
                int col = index % cols;
                int row = index / cols;
                Rect cardRect = new Rect(col * (cardW + CardGap), row * (CardHeight + CardGap), cardW, CardHeight);
                DrawCard(cardRect, filtered[i]);
            }

            Widgets.EndScrollView();
        }

        private void DrawCard(Rect rect, CloudIndexEntry entry)
        {
            Widgets.DrawBoxSolid(rect, CardBg);
            Widgets.DrawHighlightIfMouseover(rect);

            Rect thumbRect = new Rect(rect.x + (rect.width - 128) / 2f, rect.y + 8, 128, 128);
            Texture2D tex;
            if (CloudService.TryGetThumb(entry.i, out tex) && tex != null)
            {
                Widgets.DrawTextureFitted(thumbRect, tex, 1f);
            }
            else
            {
                Widgets.DrawBoxSolid(thumbRect, new Color(0.19f, 0.19f, 0.21f));
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.5f, 0.5f, 0.5f);
                Widgets.Label(thumbRect, "RAV_Cloud_Loading".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                CloudService.RequestThumb(entry, null);
            }

            if (!entry.IsOriginal)
            {
                Rect badge = new Rect(rect.x + 6, rect.y + 6, 52, 20);
                Widgets.DrawBoxSolid(badge, new Color(0.35f, 0.35f, 0.35f, 0.95f));
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.85f, 0.85f, 0.85f);
                Widgets.Label(badge, "RAV_Cloud_RepostShort".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }

            string title = string.IsNullOrEmpty(entry.t) ? "RAV_Cloud_Untitled".Translate().ToString() : entry.t;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(rect.x + 4, rect.y + 140, rect.width - 8, 20), title);

            GUI.color = new Color(0.75f, 0.75f, 0.75f);
            Widgets.Label(new Rect(rect.x + 4, rect.y + 160, rect.width - 8, 18), entry.a ?? "");
            GUI.color = Color.white;

            GUI.color = new Color(0.6f, 0.6f, 0.6f);
            Widgets.Label(new Rect(rect.x + 4, rect.y + 178, rect.width - 8, 18), "RAV_Cloud_Stats".Translate(entry.l, entry.d));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonInvisible(rect))
            {
                Find.WindowStack.Add(new Dialog_CloudEntry(entry));
            }
        }

        private void DrawPagination(Rect rect)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);

            Rect prev = new Rect(0, rect.y + 2, 80, 26);
            Rect next = new Rect(90, rect.y + 2, 80, 26);
            if (page > 0 && Widgets.ButtonText(prev, "RAV_Cloud_Prev".Translate())) page--;
            if (page < pages - 1 && Widgets.ButtonText(next, "RAV_Cloud_Next".Translate())) page++;

            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = new Color(0.75f, 0.75f, 0.75f);
            Widgets.Label(new Rect(next.xMax + 10, rect.y + 2, 260, 24), "RAV_Cloud_Page".Translate(page + 1, pages, filtered.Count));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void RefreshFiltered(bool resetPage)
        {
            string signature = (search ?? "") + "|" + originFilter + "|" + typeFilter + "|" + CloudService.Count;
            if (!resetPage && signature == filteredSignature) return;
            filteredSignature = signature;

            filtered.Clear();
            string key = (search ?? "").Trim().ToLowerInvariant();

            List<CloudIndexEntry> all = CloudService.Entries;
            if (all == null) return;

            for (int i = 0; i < all.Count; i++)
            {
                CloudIndexEntry e = all[i];
                if (e == null) continue;
                if (originFilter == 1 && !e.IsOriginal) continue;
                if (originFilter == 2 && e.IsOriginal) continue;
                if (typeFilter >= 0 && e.pt != typeFilter) continue;

                if (key.Length > 0 && !Matches(e, key)) continue;
                filtered.Add(e);
            }

            if (resetPage) page = 0;
        }

        private bool Matches(CloudIndexEntry e, string key)
        {
            if (!string.IsNullOrEmpty(e.t) && e.t.ToLowerInvariant().Contains(key)) return true;
            if (!string.IsNullOrEmpty(e.a) && e.a.ToLowerInvariant().Contains(key)) return true;
            if (!string.IsNullOrEmpty(e.r) && e.r.ToLowerInvariant().Contains(key)) return true;
            if (!string.IsNullOrEmpty(e.s) && e.s.ToLowerInvariant().Contains(key)) return true;
            if (!string.IsNullOrEmpty(e.m) && e.m.ToLowerInvariant().Contains(key)) return true;
            if (!string.IsNullOrEmpty(e.n) && e.n.ToLowerInvariant().Contains(key)) return true;
            return false;
        }
    }
}
