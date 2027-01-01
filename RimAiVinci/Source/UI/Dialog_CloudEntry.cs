using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class Dialog_CloudEntry : Window
    {
        private readonly CloudIndexEntry summary;
        private readonly Pawn preferredPawn;
        private Pawn targetPawn;
        private CloudEntryDetail detail;
        private Texture2D preview;
        private bool detailRequested;
        private bool detailFailed;
        private bool liked;
        private Vector2 scrollRight = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(860f, 700f);

        public Dialog_CloudEntry(CloudIndexEntry entry, Pawn preferredPawn = null)
        {
            this.summary = entry;
            this.preferredPawn = preferredPawn;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
            this.absorbInputAroundWindow = true;
        }

        public override void PreOpen()
        {
            base.PreOpen();
            if (targetPawn == null || targetPawn.Destroyed) targetPawn = ResolveDefaultPawn();
            RequestDetail();
        }

        private void RequestDetail()
        {
            if (detailRequested || summary == null) return;
            detailRequested = true;
            CloudService.RequestDetail(summary.i, (d) =>
            {
                detail = d;
                detailFailed = d == null;
                if (d != null && !string.IsNullOrEmpty(d.preview_path))
                {
                    CloudService.RequestPreview(d.preview_path, (tex) => { preview = tex; });
                }
            });

            if (!string.IsNullOrEmpty(summary.pv))
            {
                CloudService.RequestPreview(summary.pv, (tex) => { preview = tex; });
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);

            CloudService.Pump();

            string title = summary != null && !string.IsNullOrEmpty(summary.t) ? summary.t : "RAV_Cloud_Untitled".Translate().ToString();
            bool isOwn = summary != null && CloudUploadHistory.Has(summary.i);

            Rect header = new Rect(0f, 0f, inRect.width, 64f);
            string subtitle = summary == null ? "" : (string.IsNullOrEmpty(summary.a) ? "RAV_Cloud_Anonymous".Translate().ToString() : summary.a);
            float rightAreaWidth = isOwn ? 370f : 140f;
            RAVTheme.HeaderBand(header, title, subtitle, new Rect(inRect.width - rightAreaWidth, 0f, rightAreaWidth, 64f));

            if (summary != null && !summary.IsOriginal)
            {
                RAVTheme.Badge(new Rect(inRect.width - (isOwn ? 348f : 124f), 20f, 78f, 22f), "RAV_Cloud_RepostBadge".Translate().ToString(),
                    RAVTheme.PanelAlt, RAVTheme.TextMuted);
            }

            if (isOwn)
            {
                if (RAVTheme.ButtonText(new Rect(inRect.width - 234f, 15f, 96f, 30f), "RAV_Cloud_Edit".Translate(), false, detail != null))
                {
                    Find.WindowStack.Add(new Dialog_CloudEdit(detail, ApplyEdited));
                }
                if (RAVTheme.ButtonText(new Rect(inRect.width - 126f, 15f, 112f, 30f), "RAV_Cloud_Delete".Translate()))
                {
                    ConfirmDelete();
                }
            }

            float top = 78f;
            float bottomHeight = 60f;
            float leftWidth = 340f;
            float contentHeight = inRect.height - top - bottomHeight;

            Rect frameRect = new Rect(0f, top, leftWidth, leftWidth);
            Rect previewInner = RAVTheme.Frame(frameRect, 10f);
            RAVTheme.Fill(previewInner, RAVTheme.ThumbBg);
            if (preview != null)
            {
                Widgets.DrawTextureFitted(previewInner, preview, 1f);
            }
            else
            {
                RAVTheme.Label(previewInner, detailFailed ? "RAV_Cloud_DetailFailed".Translate().ToString() : "RAV_Cloud_Loading".Translate().ToString(),
                    GameFont.Small, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
            }

            Rect infoCard = new Rect(0f, frameRect.yMax + 12f, leftWidth, contentHeight - frameRect.height - 12f);
            RAVTheme.Card(infoCard, false, false);
            DrawMeta(infoCard.ContractedBy(14f));

            Rect rightCard = new Rect(leftWidth + 14f, top, inRect.width - leftWidth - 14f, contentHeight);
            RAVTheme.Card(rightCard, false, false);
            DrawPrompt(rightCard.ContractedBy(16f));

            Rect bottom = new Rect(0f, inRect.height - bottomHeight, inRect.width, bottomHeight);
            RAVTheme.Fill(bottom, RAVTheme.Page);
            RAVTheme.Fill(new Rect(bottom.x, bottom.y, bottom.width, 1f), RAVTheme.LineStrong);
            DrawButtons(new Rect(16f, bottom.y + 14f, inRect.width - 32f, 32f));
        }

        private static string ModeLabel(int mode)
        {
            if (mode == 1) return "RAV_Cloud_Mode_I2I".Translate().ToString();
            if (mode == 2) return "RAV_Cloud_Mode_Import".Translate().ToString();
            return "RAV_Cloud_Mode_T2I".Translate().ToString();
        }

        private void DrawMeta(Rect rect)
        {
            if (detail == null)
            {
                RAVTheme.Label(rect, detailFailed ? "RAV_Cloud_DetailFailed".Translate().ToString() : "RAV_Cloud_Loading".Translate().ToString(),
                    GameFont.Small, RAVTheme.TextFaint, TextAnchor.UpperLeft);
                return;
            }

            float y = 0f;
            y = DrawMetaLine(rect, y, "RAV_Cloud_Author", detail.author);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Provider", detail.provider);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Model", detail.model);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Style", detail.style);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Mode", ModeLabel(detail.mode));
            if (detail.mode == 1) y = DrawMetaLine(rect, y, "RAV_Cloud_Strength", detail.i2i_strength.ToString("P0"));
            y = DrawMetaLine(rect, y, "RAV_Cloud_Race", detail.race);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Gender", detail.gender);
            y = DrawMetaLine(rect, y, "RAV_Cloud_Tags", detail.tags);
            DrawMetaLine(rect, y, "RAV_Cloud_StatsLabel", "RAV_Cloud_Stats".Translate(summary != null ? summary.l : 0, summary != null ? summary.d : 0).ToString());
        }

        private float DrawMetaLine(Rect rect, float y, string labelKey, string value)
        {
            if (string.IsNullOrEmpty(value)) return y;
            RAVTheme.Label(new Rect(rect.x, rect.y + y, 86f, 18f), labelKey.Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(rect.x + 90f, rect.y + y, rect.width - 90f, 18f), value, GameFont.Tiny, RAVTheme.Ink, TextAnchor.MiddleLeft);
            return y + 19f;
        }

        private void DrawPrompt(Rect rect)
        {
            float pawnRowH = 36f;
            RAVTheme.Label(new Rect(rect.x, rect.y, 64f, 28f), "RAV_Cloud_PawnLabel".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            Rect pickRect = new Rect(rect.xMax - 72f, rect.y, 72f, 26f);
            string pawnName = targetPawn != null
                ? (targetPawn.Name != null ? targetPawn.Name.ToStringShort : targetPawn.def.label)
                : "RAV_Cloud_PawnNone".Translate().ToString();
            RAVTheme.Label(new Rect(rect.x + 68f, rect.y, pickRect.x - rect.x - 76f, 28f), pawnName, GameFont.Small,
                targetPawn != null ? RAVTheme.Ink : RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            if (RAVTheme.ButtonText(pickRect, "RAV_Cloud_PawnPick".Translate(), false, true, GameFont.Tiny)) OpenPawnPicker();
            RAVTheme.Divider(new Rect(rect.x, rect.y + pawnRowH - 2f, rect.width, 1f));

            Rect promptArea = new Rect(rect.x, rect.y + pawnRowH + 8f, rect.width, rect.height - pawnRowH - 8f);
            RAVTheme.SectionTitle(new Rect(promptArea.x, promptArea.y, promptArea.width, 18f), "RAV_Cloud_Prompt".Translate().ToString());

            if (detail == null)
            {
                RAVTheme.Label(new Rect(promptArea.x, promptArea.y + 28f, promptArea.width, 40f), detailFailed ? "RAV_Cloud_DetailFailed".Translate().ToString() : "RAV_Cloud_Loading".Translate().ToString(),
                    GameFont.Small, RAVTheme.TextFaint, TextAnchor.UpperLeft);
                return;
            }

            Rect viewRect = new Rect(promptArea.x, promptArea.y + 28f, promptArea.width, promptArea.height - 28f);
            float textWidth = viewRect.width - 16f;
            float promptHeight = Mathf.Max(60f, Text.CalcHeight(detail.prompt ?? "", textWidth));
            float negativeHeight = 0f;
            if (!string.IsNullOrEmpty(detail.negative))
            {
                negativeHeight = 38f + Mathf.Max(30f, Text.CalcHeight(detail.negative, textWidth));
            }
            float noteHeight = 0f;
            if (!detail.is_original && !string.IsNullOrEmpty(detail.note))
            {
                noteHeight = 38f + Mathf.Max(30f, Text.CalcHeight(detail.note, textWidth));
            }

            Rect contentRect = new Rect(0f, 0f, textWidth, promptHeight + negativeHeight + noteHeight + 8f);
            Widgets.BeginScrollView(viewRect, ref scrollRight, contentRect);

            float y = 0f;
            RAVTheme.Label(new Rect(0f, y, textWidth, promptHeight), detail.prompt ?? "", GameFont.Small, RAVTheme.Ink, TextAnchor.UpperLeft);
            y += promptHeight + 12f;

            if (negativeHeight > 0f)
            {
                RAVTheme.Divider(new Rect(0f, y, textWidth, 1f));
                y += 12f;
                RAVTheme.Label(new Rect(0f, y, textWidth, 18f), "RAV_Cloud_NegativePrompt".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
                y += 22f;
                RAVTheme.Label(new Rect(0f, y, textWidth, negativeHeight - 22f), detail.negative, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
                y += negativeHeight;
            }

            if (noteHeight > 0f)
            {
                RAVTheme.Divider(new Rect(0f, y, textWidth, 1f));
                y += 12f;
                RAVTheme.Label(new Rect(0f, y, textWidth, 18f), "RAV_Cloud_Source".Translate().ToString(), GameFont.Tiny, RAVTheme.Accent, TextAnchor.MiddleLeft);
                y += 22f;
                RAVTheme.Label(new Rect(0f, y, textWidth, noteHeight - 22f), detail.note, GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);
            }

            Widgets.EndScrollView();
        }

        private void DrawButtons(Rect rect)
        {
            float x = rect.x;

            if (RAVTheme.ButtonText(new Rect(x, rect.y, 100f, 32f), liked ? "RAV_Cloud_Unlike".Translate() : "RAV_Cloud_Like".Translate(), liked))
            {
                ToggleLike();
            }
            x += 108f;

            if (RAVTheme.ButtonText(new Rect(x, rect.y, 118f, 32f), "RAV_Cloud_CopyPrompt".Translate()))
            {
                if (detail != null && !string.IsNullOrEmpty(detail.prompt))
                {
                    GUIUtility.systemCopyBuffer = detail.prompt;
                    Messages.Message("RAV_Cloud_Copied".Translate(), MessageTypeDefOf.TaskCompletion);
                }
            }
            x += 126f;

            if (RAVTheme.ButtonText(new Rect(x, rect.y, 118f, 32f), "RAV_Cloud_ApplyPrompt".Translate(), true))
            {
                ApplyPrompt();
            }
            x += 126f;

            if (RAVTheme.ButtonText(new Rect(x, rect.y, 152f, 32f), "RAV_Cloud_SavePreview".Translate()))
            {
                SavePreview();
            }
            x += 160f;

            if (RAVTheme.ButtonText(new Rect(x, rect.y, 88f, 32f), "RAV_Cloud_Report".Translate()))
            {
                OpenReportMenu();
            }

            if (RAVTheme.ButtonText(new Rect(rect.xMax - 96f, rect.y, 96f, 32f), "RAV_Cloud_Close".Translate()))
            {
                Close();
            }
        }

        private Pawn ResolveDefaultPawn()
        {
            if (Current.ProgramState != ProgramState.Playing) return null;
            if (preferredPawn != null && !preferredPawn.Destroyed) return preferredPawn;
            Pawn selected = Find.Selector.SingleSelectedThing as Pawn;
            if (selected != null && !selected.Destroyed) return selected;
            if (Find.CurrentMap != null)
            {
                Pawn colonist = Find.CurrentMap.mapPawns.FreeColonistsAndPrisoners.FirstOrDefault(p => p != null && !p.Destroyed);
                if (colonist != null) return colonist;
                Pawn human = Find.CurrentMap.mapPawns.AllPawns.FirstOrDefault(p => p != null && !p.Destroyed && p.RaceProps != null && p.RaceProps.Humanlike);
                if (human != null) return human;
                return Find.CurrentMap.mapPawns.AllPawns.FirstOrDefault(p => p != null && !p.Destroyed);
            }
            return null;
        }

        private Pawn GetTargetPawn()
        {
            if (targetPawn == null || targetPawn.Destroyed) targetPawn = ResolveDefaultPawn();
            return targetPawn;
        }

        private List<Pawn> GetSelectablePawns()
        {
            List<Pawn> pawns = new List<Pawn>();
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null) return pawns;
            HashSet<int> added = new HashSet<int>();
            if (targetPawn != null && !targetPawn.Destroyed && added.Add(targetPawn.thingIDNumber)) pawns.Add(targetPawn);
            if (preferredPawn != null && !preferredPawn.Destroyed && added.Add(preferredPawn.thingIDNumber)) pawns.Add(preferredPawn);
            MapPawns mapPawns = Find.CurrentMap.mapPawns;
            foreach (Pawn p in mapPawns.FreeColonistsAndPrisoners)
            {
                if (p != null && !p.Destroyed && added.Add(p.thingIDNumber)) pawns.Add(p);
            }
            foreach (Pawn p in mapPawns.AllPawns)
            {
                if (p == null || p.Destroyed) continue;
                if (PawnPortraitTypeHelper.GetPawnType(p) != PawnPortraitType.Human &&
                    (p.Faction == Faction.OfPlayer || p.Faction == null) &&
                    added.Add(p.thingIDNumber))
                {
                    pawns.Add(p);
                }
            }
            return pawns;
        }

        private void OpenPawnPicker()
        {
            List<Pawn> pawns = GetSelectablePawns();
            if (pawns.Count == 0)
            {
                Messages.Message("RAV_Cloud_NoPawnAvailable".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in pawns)
            {
                Pawn captured = p;
                string name = captured.Name != null ? captured.Name.ToStringShort : captured.def.label;
                string typeLabel = PawnPortraitTypeHelper.GetPawnType(captured) == PawnPortraitType.Human
                    ? ""
                    : " [" + captured.def.label + "]";
                string label = name + typeLabel + (captured == targetPawn ? "  *" : "");
                options.Add(new FloatMenuOption(label, () => { targetPawn = captured; }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ToggleLike()
        {
            if (summary == null) return;
            string action = liked ? "unlike" : "like";
            CloudService.Interact(summary.i, action, (ok, error) =>
            {
                if (ok)
                {
                    liked = !liked;
                    if (summary != null) summary.l = Mathf.Max(0, summary.l + (liked ? 1 : -1));
                }
                else
                {
                    Messages.Message(Window_CloudLibrary.CloudErrorText(error), MessageTypeDefOf.RejectInput);
                }
            });
        }

        private void ApplyPrompt()
        {
            if (detail == null || string.IsNullOrEmpty(detail.prompt)) return;
            Pawn pawn = GetTargetPawn();
            if (pawn == null)
            {
                Messages.Message("RAV_Cloud_NeedPawn".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            if (!PawnPortraitTypeHelper.CanAIGenerate(pawn))
            {
                Messages.Message("RAV_Cloud_NeedHumanPawn".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            Find.WindowStack.Add(new Window_ArtCreator(pawn, detail.prompt));
            CloudService.Interact(summary.i, "apply", null);
            Close();
        }

        private void ApplyEdited()
        {
            if (detail == null || summary == null) return;
            summary.t = detail.title;
            summary.n = detail.note;
            summary.o = detail.is_original ? 1 : 0;
            CloudService.RefreshIndex(null);
        }

        private void ConfirmDelete()
        {
            string title = summary != null && !string.IsNullOrEmpty(summary.t) ? summary.t : "RAV_Cloud_Untitled".Translate().ToString();
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "RAV_Cloud_DeleteConfirm".Translate(title),
                () => DoDelete(title),
                true));
        }

        private void DoDelete(string title)
        {
            CloudService.Delete(summary.i, (ok, error) =>
            {
                if (!ok)
                {
                    Messages.Message(Window_CloudLibrary.CloudErrorText(error), MessageTypeDefOf.RejectInput);
                    return;
                }
                CloudUploadHistory.Remove(summary.i);
                Messages.Message("RAV_Cloud_DeleteDone".Translate(), MessageTypeDefOf.TaskCompletion);
                CloudService.RefreshIndex(null);
                Close();
            });
        }

        private void SavePreview()
        {
            if (detail == null) return;
            Pawn pawn = GetTargetPawn();
            if (pawn == null)
            {
                Messages.Message("RAV_Cloud_NeedPawn".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            if (preview == null)
            {
                Messages.Message("RAV_Cloud_Loading".Translate(), MessageTypeDefOf.NeutralEvent);
                return;
            }

            string relPath = ArtFileSystem.SaveTextureToDisk(preview, pawn, detail.prompt ?? "");
            if (string.IsNullOrEmpty(relPath))
            {
                Messages.Message("RAV_Cloud_SaveFailed".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            ArtData data = new ArtData
            {
                artID = Guid.NewGuid().ToString(),
                pawnID = pawn.ThingID,
                relativePath = relPath,
                prompt = detail.prompt ?? "",
                timestamp = DateTime.Now.Ticks,
                authorName = pawn.Name != null ? pawn.Name.ToStringShort : pawn.def.label,
                title = detail.title,
                pawnType = PawnPortraitTypeHelper.GetPawnType(pawn),
                isMemorial = pawn.Dead,
                provider = detail.provider,
                model = detail.model,
                style = detail.style,
                mode = detail.mode,
                i2iStrength = detail.i2i_strength
            };

            ArtDataStore store = Find.World.GetComponent<ArtDataStore>();
            if (store != null) store.AddArt(data);
            Messages.Message("RAV_Cloud_SaveDone".Translate(), MessageTypeDefOf.TaskCompletion);
            CloudService.Interact(summary.i, "download", null);
        }

        private void OpenReportMenu()
        {
            if (summary == null) return;
            string[] reasons = new string[] { "nsfw", "gore", "copyright", "spam", "other" };
            string[] keys = new string[] { "RAV_Cloud_Report_NSFW", "RAV_Cloud_Report_Gore", "RAV_Cloud_Report_Copyright", "RAV_Cloud_Report_Spam", "RAV_Cloud_Report_Other" };
            System.Collections.Generic.List<FloatMenuOption> options = new System.Collections.Generic.List<FloatMenuOption>();
            for (int i = 0; i < reasons.Length; i++)
            {
                string reason = reasons[i];
                options.Add(new FloatMenuOption(keys[i].Translate(), () => SendReport(reason)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SendReport(string reason)
        {
            CloudService.Report(summary.i, reason, "", (ok, error) =>
            {
                if (ok) Messages.Message("RAV_Cloud_ReportDone".Translate(), MessageTypeDefOf.TaskCompletion);
                else Messages.Message(Window_CloudLibrary.CloudErrorText(error), MessageTypeDefOf.RejectInput);
            });
        }
    }
}
