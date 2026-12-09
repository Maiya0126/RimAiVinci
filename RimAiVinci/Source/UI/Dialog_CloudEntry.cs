using System;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class Dialog_CloudEntry : Window
    {
        private readonly CloudIndexEntry summary;
        private CloudEntryDetail detail;
        private Texture2D preview;
        private bool detailRequested;
        private bool detailFailed;
        private bool liked;
        private Vector2 scrollRight = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(780f, 660f);

        public Dialog_CloudEntry(CloudIndexEntry entry)
        {
            this.summary = entry;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
            this.absorbInputAroundWindow = true;
        }

        public override void PreOpen()
        {
            base.PreOpen();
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
            CloudService.Pump();

            Text.Font = GameFont.Medium;
            string title = summary != null && !string.IsNullOrEmpty(summary.t) ? summary.t : "RAV_Cloud_Untitled".Translate().ToString();
            bool isOwn = summary != null && CloudUploadHistory.Has(summary.i);
            float titleWidth = inRect.width - (isOwn ? 220f : 120f);
            Widgets.Label(new Rect(0, 0, titleWidth, 32), title);
            Text.Font = GameFont.Small;

            if (summary != null && !summary.IsOriginal)
            {
                Rect badge = new Rect(inRect.width - 110, 6, 80, 22);
                Widgets.DrawBoxSolid(badge, new Color(0.35f, 0.35f, 0.35f, 0.95f));
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.85f, 0.85f, 0.85f);
                Widgets.Label(badge, "RAV_Cloud_RepostBadge".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }

            if (isOwn)
            {
                if (Widgets.ButtonText(new Rect(inRect.width - 200, 4, 80, 24), "RAV_Cloud_Delete".Translate()))
                {
                    ConfirmDelete();
                }
            }

            float top = 40f;
            float leftWidth = 340f;
            float bottomHeight = 46f;
            float contentHeight = inRect.height - top - bottomHeight;

            Rect previewRect = new Rect(0, top, leftWidth, leftWidth);
            if (preview != null)
            {
                Widgets.DrawTextureFitted(previewRect, preview, 1f);
            }
            else
            {
                Widgets.DrawBoxSolid(previewRect, new Color(0.16f, 0.16f, 0.18f));
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.55f, 0.55f, 0.55f);
                Widgets.Label(previewRect, "RAV_Cloud_Loading".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }

            Rect infoRect = new Rect(0, top + leftWidth + 8, leftWidth, contentHeight - leftWidth - 8);
            DrawMeta(infoRect);

            Rect rightRect = new Rect(leftWidth + 14, top, inRect.width - leftWidth - 14, contentHeight);
            DrawPrompt(rightRect);

            DrawButtons(new Rect(0, inRect.height - bottomHeight + 6, inRect.width, 40));
        }

        private void DrawMeta(Rect rect)
        {
            if (detail == null)
            {
                Widgets.Label(rect, detailFailed ? "RAV_Cloud_DetailFailed".Translate() : "RAV_Cloud_Loading".Translate());
                return;
            }

            Text.Font = GameFont.Tiny;
            float y = rect.y;
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Author", detail.author);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Provider", detail.provider);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Model", detail.model);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Style", detail.style);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Mode", detail.mode == 1 ? "RAV_Cloud_Mode_I2I".Translate() : "RAV_Cloud_Mode_T2I".Translate());
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Strength", detail.i2i_strength.ToString("P0"));
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Race", detail.race);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Gender", detail.gender);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_Tags", detail.tags);
            DrawMetaLine(rect.x, ref y, rect.width, "RAV_Cloud_StatsLabel", "RAV_Cloud_Stats".Translate(summary != null ? summary.l : 0, summary != null ? summary.d : 0));
            Text.Font = GameFont.Small;
        }

        private void DrawMetaLine(float x, ref float y, float width, string labelKey, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            GUI.color = new Color(0.65f, 0.65f, 0.65f);
            Widgets.Label(new Rect(x, y, width, 18), labelKey.Translate());
            GUI.color = Color.white;
            Widgets.Label(new Rect(x + 96, y, width - 96, 18), value);
            y += 18;
        }

        private void DrawPrompt(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(10);

            if (detail == null)
            {
                Widgets.Label(inner, detailFailed ? "RAV_Cloud_DetailFailed".Translate() : "RAV_Cloud_Loading".Translate());
                return;
            }

            float y = inner.y;
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inner.x, y, inner.width, 20), "RAV_Cloud_Prompt".Translate());
            GUI.color = Color.white;
            y += 22f;

            float promptHeight = Mathf.Min(300f, Text.CalcHeight(detail.prompt ?? "", inner.width - 20));
            Rect promptRect = new Rect(inner.x, y, inner.width, Mathf.Max(60f, promptHeight));
            Widgets.Label(promptRect, detail.prompt ?? "");

            y += promptRect.height + 12f;

            if (!detail.is_original)
            {
                GUI.color = new Color(0.75f, 0.75f, 0.75f);
                Widgets.Label(new Rect(inner.x, y, inner.width, 20), "RAV_Cloud_Source".Translate());
                GUI.color = Color.white;
                y += 20f;
                float noteHeight = Mathf.Min(120f, Text.CalcHeight(detail.note ?? "", inner.width - 20));
                Widgets.Label(new Rect(inner.x, y, inner.width, Mathf.Max(36f, noteHeight)), detail.note ?? "");
            }
        }

        private void DrawButtons(Rect rect)
        {
            float w = 118f;
            float gap = 8f;
            float x = rect.x;

            if (Widgets.ButtonText(new Rect(x, rect.y, w, 32), liked ? "RAV_Cloud_Unlike".Translate() : "RAV_Cloud_Like".Translate()))
            {
                ToggleLike();
            }
            x += w + gap;

            if (Widgets.ButtonText(new Rect(x, rect.y, w, 32), "RAV_Cloud_CopyPrompt".Translate()))
            {
                if (detail != null && !string.IsNullOrEmpty(detail.prompt))
                {
                    GUIUtility.systemCopyBuffer = detail.prompt;
                    Messages.Message("RAV_Cloud_Copied".Translate(), MessageTypeDefOf.TaskCompletion);
                }
            }
            x += w + gap;

            if (Widgets.ButtonText(new Rect(x, rect.y, w + 20, 32), "RAV_Cloud_ApplyPrompt".Translate()))
            {
                ApplyPrompt();
            }
            x += w + 20 + gap;

            if (Widgets.ButtonText(new Rect(x, rect.y, w + 20, 32), "RAV_Cloud_SavePreview".Translate()))
            {
                SavePreview();
            }
            x += w + 20 + gap;

            if (Widgets.ButtonText(new Rect(x, rect.y, w, 32), "RAV_Cloud_Report".Translate()))
            {
                OpenReportMenu();
            }
            x += w + gap;

            if (Widgets.ButtonText(new Rect(rect.width - 100, rect.y, 100, 32), "RAV_Cloud_Close".Translate()))
            {
                Close();
            }
        }

        private Pawn SelectedPawn()
        {
            if (Current.ProgramState != ProgramState.Playing) return null;
            return Find.Selector.SingleSelectedThing as Pawn;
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
            Pawn pawn = SelectedPawn();
            if (pawn == null)
            {
                Messages.Message("RAV_Cloud_NeedPawn".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            Find.WindowStack.Add(new Window_ArtCreator(pawn, detail.prompt));
            CloudService.Interact(summary.i, "apply", null);
            Close();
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
            Pawn pawn = SelectedPawn();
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
