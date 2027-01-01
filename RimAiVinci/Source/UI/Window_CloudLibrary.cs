using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class Window_CloudLibrary : Window
    {
        private const int PageSize = 24;
        private const float CardGap = 16f;
        private const float CardHeight = 242f;
        private const float CardMinWidth = 196f;

        private string search = "";
        private int originFilter = 0;   // 0 全部，1 原创，2 转载
        private int typeFilter = -1;    // -1 全部，0 人类，1 动物，2 机械
        private int page = 0;

        private Vector2 scrollCards = Vector2.zero;
        private bool requestedOnce;

        private List<CloudIndexEntry> filtered = new List<CloudIndexEntry>();
        private string filteredSignature = "";
        private readonly Pawn initialPawn;

        public override Vector2 InitialSize => new Vector2(1140f, 790f);

        public Window_CloudLibrary(Pawn initialPawn = null)
        {
            this.initialPawn = initialPawn;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
            this.absorbInputAroundWindow = true;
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
            RAVTheme.Fill(inRect, RAVTheme.Page);

            CloudService.Pump();

            if (!CloudConfig.IsReady)
            {
                DrawNotConfigured(inRect);
                return;
            }

            EnsureIndex();

            Rect header = new Rect(0f, 0f, inRect.width, 62f);
            Rect refreshRect = new Rect(inRect.width - 118f, 15f, 106f, 30f);
            RAVTheme.HeaderBand(header, "RAV_Cloud_Title".Translate().ToString(), StatusText(), refreshRect);

            if (RAVTheme.ButtonText(refreshRect, "RAV_Cloud_Refresh".Translate()))
            {
                page = 0;
                CloudService.RefreshIndex((ok) => { RefreshFiltered(true); });
            }

            float top = 74f;
            float footerHeight = 44f;
            float leftWidth = 224f;
            float bodyHeight = inRect.height - top - footerHeight;

            Rect leftRect = new Rect(0f, top, leftWidth, bodyHeight);
            DrawFilters(leftRect);

            Rect gridRect = new Rect(leftWidth + 18f, top, inRect.width - leftWidth - 18f, bodyHeight);
            DrawGrid(gridRect);

            DrawPagination(new Rect(0f, inRect.height - footerHeight, inRect.width, footerHeight));
        }

        private void DrawNotConfigured(Rect inRect)
        {
            Rect card = new Rect(inRect.width * 0.5f - 260f, inRect.height * 0.35f, 520f, 178f);
            RAVTheme.Card(card, false, false);
            RAVTheme.Label(new Rect(card.x + 22f, card.y + 24f, card.width - 44f, 30f), "RAV_Cloud_NotConfigured".Translate().ToString(), GameFont.Medium, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(card.x + 22f, card.y + 62f, card.width - 44f, 80f), "RAV_Cloud_ConfigHint".Translate().ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.UpperLeft);
            if (RAVTheme.ButtonText(new Rect(card.x + card.width - 132f, card.yMax - 48f, 110f, 32f), "RAV_Cloud_Close".Translate()))
            {
                Close();
            }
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
            if (CloudService.IsLoading) return "RAV_Cloud_Loading".Translate().ToString();

            if (!string.IsNullOrEmpty(CloudService.LastError))
            {
                return "RAV_Cloud_LoadFailed".Translate(CloudErrorText(CloudService.LastError)).ToString();
            }

            string mirror = string.IsNullOrEmpty(CloudService.MirrorName) ? "GitHub" : CloudService.MirrorName;
            string latency = CloudService.MirrorLatency >= 0 ? (CloudService.MirrorLatency + " ms") : "-";
            return "RAV_Cloud_Status".Translate(mirror, latency, CloudService.Count).ToString();
        }

        public static string CloudErrorText(string code)
        {
            if (string.IsNullOrEmpty(code)) return "RAV_Cloud_Error_Unknown".Translate();
            if (code.StartsWith("http_")) return "RAV_Cloud_Error_Http".Translate(code.Substring(5));
            if (code.IndexOf("ssl", StringComparison.OrdinalIgnoreCase) >= 0)
                return "RAV_Cloud_Error_Ssl".Translate();

            string key = "RAV_Cloud_Error_" + code;
            string text = key.Translate();
            if (text == key) return "RAV_Cloud_Error_Unknown".Translate(code);
            return text;
        }

        private void DrawFilters(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect inner = rect.ContractedBy(16f);

            float y = inner.y;
            RAVTheme.SectionTitle(new Rect(inner.x, y, inner.width, 18f), "RAV_Cloud_Search".Translate().ToString());
            y += 23f;
            search = Widgets.TextField(new Rect(inner.x, y, inner.width, 28f), search ?? "");
            y += 44f;

            RAVTheme.Divider(new Rect(inner.x, y, inner.width, 1f));
            y += 16f;

            RAVTheme.SectionTitle(new Rect(inner.x, y, inner.width, 18f), "RAV_Cloud_Filter".Translate().ToString());
            y += 26f;

            if (RAVTheme.Pill(new Rect(inner.x, y, inner.width, 26f), "RAV_Cloud_Filter_All".Translate().ToString(), originFilter == 0)) originFilter = 0;
            y += 30f;
            if (RAVTheme.Pill(new Rect(inner.x, y, inner.width, 26f), "RAV_Cloud_Filter_Original".Translate().ToString(), originFilter == 1)) originFilter = 1;
            y += 30f;
            if (RAVTheme.Pill(new Rect(inner.x, y, inner.width, 26f), "RAV_Cloud_Filter_Repost".Translate().ToString(), originFilter == 2)) originFilter = 2;
            y += 42f;

            RAVTheme.SectionTitle(new Rect(inner.x, y, inner.width, 18f), "RAV_Cloud_Type".Translate().ToString());
            y += 26f;

            float bw = (inner.width - 8f) / 2f;
            if (RAVTheme.Pill(new Rect(inner.x, y, bw, 26f), "RAV_Cloud_Type_All".Translate().ToString(), typeFilter == -1)) typeFilter = -1;
            if (RAVTheme.Pill(new Rect(inner.x + bw + 8f, y, bw, 26f), "RAV_Cloud_Type_Human".Translate().ToString(), typeFilter == 0)) typeFilter = 0;
            y += 30f;
            if (RAVTheme.Pill(new Rect(inner.x, y, bw, 26f), "RAV_Cloud_Type_Animal".Translate().ToString(), typeFilter == 1)) typeFilter = 1;
            if (RAVTheme.Pill(new Rect(inner.x + bw + 8f, y, bw, 26f), "RAV_Cloud_Type_Mechanoid".Translate().ToString(), typeFilter == 2)) typeFilter = 2;
            y += 40f;

            RAVTheme.Divider(new Rect(inner.x, y, inner.width, 1f));
            y += 16f;
            RAVTheme.Label(new Rect(inner.x, y, inner.width, 90f), "RAV_Cloud_PromptFirstHint".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.UpperLeft);

            RefreshFiltered(false);
        }

        private void DrawGrid(Rect rect)
        {
            RefreshFiltered(false);

            if (filtered.Count == 0)
            {
                RAVTheme.Card(rect, false, false);
                string key = CloudService.IsLoaded ? "RAV_Cloud_NoMatch" : "RAV_Cloud_Empty";
                RAVTheme.Label(rect.ContractedBy(30f), key.Translate().ToString(), GameFont.Medium, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
                return;
            }

            int cols = Mathf.Max(2, Mathf.FloorToInt((rect.width + CardGap) / (CardMinWidth + CardGap)));
            float cardW = (rect.width - (cols - 1) * CardGap) / cols;
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);
            int start = page * PageSize;
            int end = Mathf.Min(filtered.Count, start + PageSize);
            int rows = Mathf.CeilToInt((end - start) / (float)cols);

            Rect viewRect = new Rect(0f, 0f, rect.width - 16f, rows * (CardHeight + CardGap));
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
            bool hover = Mouse.IsOver(rect);

            float thumbHeight = Mathf.Min(rect.width - 24f, CardHeight - 62f);
            Rect frameRect = new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, thumbHeight);
            Rect thumbRect = RAVTheme.Frame(frameRect, 8f);

            Texture2D tex;
            if (CloudService.TryGetThumb(entry.i, out tex) && tex != null)
            {
                RAVTheme.Fill(thumbRect, RAVTheme.ThumbBg);
                Widgets.DrawTextureFitted(thumbRect, tex, 1f);
            }
            else
            {
                RAVTheme.Fill(thumbRect, RAVTheme.ThumbBg);
                RAVTheme.Label(thumbRect, "RAV_Cloud_Loading".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                CloudService.RequestThumb(entry, null);
            }

            if (!entry.IsOriginal)
            {
                RAVTheme.Badge(new Rect(frameRect.xMax - 62f, frameRect.y + 8f, 54f, 20f), "RAV_Cloud_RepostShort".Translate().ToString(),
                    RAVTheme.InkSoft, RAVTheme.Mat);
            }

            if (hover) RAVTheme.Outline(frameRect, RAVTheme.Accent, 2f);

            string cardTitle = string.IsNullOrEmpty(entry.t) ? "RAV_Cloud_Untitled".Translate().ToString() : entry.t;
            RAVTheme.Label(new Rect(rect.x + 12f, frameRect.yMax + 8f, rect.width - 24f, 20f), cardTitle, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);

            RAVTheme.Label(new Rect(rect.x + 12f, frameRect.yMax + 28f, rect.width - 24f, 16f),
                string.IsNullOrEmpty(entry.a) ? "RAV_Cloud_Anonymous".Translate().ToString() : entry.a,
                GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);

            RAVTheme.Label(new Rect(rect.x + 12f, frameRect.yMax + 44f, rect.width - 24f, 14f),
                "RAV_Cloud_Stats".Translate(entry.l, entry.d).ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            if (Widgets.ButtonInvisible(frameRect))
            {
                Find.WindowStack.Add(new Dialog_CloudEntry(entry, initialPawn));
            }
        }

        private void DrawPagination(Rect rect)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(filtered.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);

            RAVTheme.Fill(rect, RAVTheme.Page);
            RAVTheme.Fill(new Rect(rect.x, rect.y, rect.width, 1f), RAVTheme.LineStrong);

            Rect prev = new Rect(rect.x + 4f, rect.y + 8f, 88f, 28f);
            Rect next = new Rect(prev.xMax + 8f, rect.y + 8f, 88f, 28f);
            if (RAVTheme.ButtonText(prev, "RAV_Cloud_Prev".Translate(), false, page > 0)) page--;
            if (RAVTheme.ButtonText(next, "RAV_Cloud_Next".Translate(), false, page < pages - 1)) page++;

            RAVTheme.Label(new Rect(next.xMax + 16f, rect.y + 8f, 320f, 28f),
                "RAV_Cloud_Page".Translate(page + 1, pages, filtered.Count).ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleLeft);

            RAVTheme.Label(new Rect(rect.xMax - 240f, rect.y + 8f, 232f, 28f),
                "RAV_Cloud_CountLabel".Translate(filtered.Count).ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleRight);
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
