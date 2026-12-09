using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class Dialog_CloudUpload : Window
    {
        private readonly ArtData art;
        private readonly Pawn pawn;
        private Texture2D sourceTexture;

        private string title;
        private string author;
        private string tags = "";
        private string note = "";
        private string prompt = "";
        private bool isOriginal = true;
        private bool consented;
        private bool uploading;
        private string statusText = "";

        private Vector2 scroll = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(760f, 660f);

        public Dialog_CloudUpload(ArtData artData, Pawn owner)
        {
            this.art = artData;
            this.pawn = owner;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = false;
            this.absorbInputAroundWindow = true;

            this.title = artData != null && !string.IsNullOrEmpty(artData.title) && artData.title != "Untitled" ? artData.title : "";
            this.author = SteamIdentity.DisplayName;
            this.prompt = artData != null && artData.prompt != "User Uploaded" ? (artData.prompt ?? "") : "";

            if (artData != null)
            {
                this.sourceTexture = ArtFileSystem.LoadTextureFromDisk(artData.relativePath);
            }
        }

        public override void PostClose()
        {
            base.PostClose();
            if (sourceTexture != null) { UnityEngine.Object.Destroy(sourceTexture); sourceTexture = null; }
        }

        public override void DoWindowContents(Rect inRect)
        {
            CloudService.Pump();

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, inRect.width, 32), "RAV_Cloud_Upload_Title".Translate());
            Text.Font = GameFont.Small;

            if (!CloudConfig.IsReady)
            {
                Widgets.Label(new Rect(0, 50, inRect.width, 60), "RAV_Cloud_NotConfigured".Translate());
                if (Widgets.ButtonText(new Rect(inRect.width - 120, inRect.height - 40, 120, 32), "RAV_Cloud_Close".Translate())) Close();
                return;
            }

            if (sourceTexture == null)
            {
                Widgets.Label(new Rect(0, 50, inRect.width, 60), "RAV_Cloud_Upload_NoTexture".Translate());
                if (Widgets.ButtonText(new Rect(inRect.width - 120, inRect.height - 40, 120, 32), "RAV_Cloud_Close".Translate())) Close();
                return;
            }

            float leftWidth = 230f;
            Rect previewRect = new Rect(0, 44, leftWidth, leftWidth);
            Widgets.DrawBoxSolid(previewRect, new Color(0.16f, 0.16f, 0.18f));
            Widgets.DrawTextureFitted(previewRect, sourceTexture, 1f);

            Rect metaRect = new Rect(0, previewRect.yMax + 10, leftWidth, 140);
            DrawLocalMeta(metaRect);

            Rect rightRect = new Rect(leftWidth + 20, 44, inRect.width - leftWidth - 20, inRect.height - 44 - 50);
            Widgets.DrawMenuSection(rightRect);
            Rect inner = rightRect.ContractedBy(10);

            float viewHeight = inner.height;
            Rect viewRect = new Rect(0, 0, inner.width - 16, viewHeight);
            Widgets.BeginScrollView(inner, ref scroll, viewRect);

            float y = 0f;
            float width = viewRect.width;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_TitleLabel", "RAV_Cloud_Upload_TitleHint");
            title = Widgets.TextField(new Rect(0, y, width, 26), title ?? "");
            title = TrimTo(title, 60);
            y += 34f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_AuthorLabel", "RAV_Cloud_Upload_AuthorHint");
            author = Widgets.TextField(new Rect(0, y, width, 26), author ?? "");
            author = TrimTo(author, 32);
            y += 34f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_TagsLabel", "RAV_Cloud_Upload_TagsHint");
            tags = Widgets.TextField(new Rect(0, y, width, 26), tags ?? "");
            tags = TrimTo(tags, 120);
            y += 34f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Prompt", "RAV_Cloud_Upload_PromptHint");
            prompt = Widgets.TextArea(new Rect(0, y, width, 90), prompt ?? "");
            prompt = TrimTo(prompt, 4000);
            y += 100f;

            bool oldOriginal = isOriginal;
            Widgets.CheckboxLabeled(new Rect(0, y, width, 26), "RAV_Cloud_Upload_Original".Translate(), ref isOriginal);
            y += 30f;
            if (oldOriginal != isOriginal && !isOriginal)
            {
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                Widgets.Label(new Rect(0, y, width, 20), "RAV_Cloud_Upload_RepostHint".Translate());
                GUI.color = Color.white;
                y += 22f;
            }

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_Note", isOriginal ? "RAV_Cloud_Upload_NoteOptional" : "RAV_Cloud_Upload_NoteRequired");
            note = Widgets.TextArea(new Rect(0, y, width, 62), note ?? "");
            note = TrimTo(note, 200);
            y += 70f;

            Widgets.CheckboxLabeled(new Rect(0, y, width, 26), "RAV_Cloud_Upload_Consent".Translate(), ref consented);
            y += 32f;

            if (!string.IsNullOrEmpty(statusText))
            {
                GUI.color = uploading ? new Color(0.8f, 0.8f, 0.8f) : Color.red;
                Widgets.Label(new Rect(0, y, width, 40), statusText);
                GUI.color = Color.white;
            }

            Widgets.EndScrollView();

            bool canUpload = !uploading && consented && !string.IsNullOrEmpty(prompt.Trim()) &&
                             (isOriginal || !string.IsNullOrEmpty(note.Trim()));

            Rect uploadRect = new Rect(inRect.width - 220, inRect.height - 40, 120, 32);
            Rect closeRect = new Rect(inRect.width - 90, inRect.height - 40, 90, 32);

            if (Widgets.ButtonText(uploadRect, uploading ? "RAV_Cloud_Upload_Running".Translate() : "RAV_Cloud_Upload_Button".Translate(), true, false, canUpload))
            {
                StartUpload();
            }

            if (Widgets.ButtonText(closeRect, "RAV_Cloud_Close".Translate())) Close();
        }

        private void DrawLocalMeta(Rect rect)
        {
            Text.Font = GameFont.Tiny;
            float y = rect.y;
            GUI.color = new Color(0.65f, 0.65f, 0.65f);
            Widgets.Label(new Rect(rect.x, y, rect.width, 16), "RAV_Cloud_Upload_LocalMeta".Translate());
            GUI.color = Color.white;
            y += 18f;

            string provider = art != null ? art.provider : "";
            string model = art != null ? art.model : "";
            string style = art != null ? art.style : "";

            if (string.IsNullOrEmpty(provider) && string.IsNullOrEmpty(model))
            {
                GUI.color = new Color(0.75f, 0.6f, 0.4f);
                Widgets.Label(new Rect(rect.x, y, rect.width, 32), "RAV_Cloud_Upload_MetaMissing".Translate());
                GUI.color = Color.white;
                return;
            }

            Widgets.Label(new Rect(rect.x, y, rect.width, 16), "Provider: " + provider);
            y += 16f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 16), "Model: " + model);
            y += 16f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 16), "Style: " + style);
            Text.Font = GameFont.Small;
        }

        private float DrawFieldLabel(float y, float width, string labelKey, string hintKey)
        {
            Widgets.Label(new Rect(0, y, width, 20), labelKey.Translate());
            y += 20f;
            GUI.color = new Color(0.62f, 0.62f, 0.62f);
            Widgets.Label(new Rect(0, y, width, 18), hintKey.Translate());
            GUI.color = Color.white;
            return y + 20f;
        }

        private static string TrimTo(string value, int max)
        {
            if (value == null) return "";
            return value.Length <= max ? value : value.Substring(0, max);
        }

        private void StartUpload()
        {
            if (uploading) return;

            uploading = true;
            statusText = "RAV_Cloud_Upload_Running".Translate();

            string error;
            byte[] thumb = CloudImageUtil.EncodeThumb(sourceTexture, out error);
            if (thumb == null)
            {
                uploading = false;
                statusText = "RAV_Cloud_Upload_EncodeFailed".Translate(error ?? "");
                return;
            }

            byte[] previewJpg = CloudImageUtil.EncodePreview(sourceTexture, out error);
            if (previewJpg == null)
            {
                uploading = false;
                statusText = "RAV_Cloud_Upload_EncodeFailed".Translate(error ?? "");
                return;
            }

            string race = pawn != null && pawn.def != null ? pawn.def.defName : "";
            string gender = pawn != null ? pawn.gender.ToString() : "";

            CloudUploadRequest request = new CloudUploadRequest
            {
                steam_id64 = SteamIdentity.SteamId64,
                title = title != null ? title.Trim() : "",
                author = author != null ? author.Trim() : "",
                tags = NormalizeTags(tags),
                note = note != null ? note.Trim() : "",
                prompt = prompt != null ? prompt.Trim() : "",
                negative = art != null ? (art.negative ?? "") : "",
                provider = art != null ? (art.provider ?? "") : "",
                model = art != null ? (art.model ?? "") : "",
                style = art != null ? (art.style ?? "") : "",
                mode = art != null ? art.mode : 0,
                i2i_strength = art != null ? art.i2iStrength : 0f,
                pawn_type = art != null ? (int)art.pawnType : 0,
                race = race,
                gender = gender,
                state = 0,
                is_original = isOriginal,
                thumb_b64 = Convert.ToBase64String(thumb),
                preview_b64 = Convert.ToBase64String(previewJpg)
            };

            CloudService.Upload(request, (ok, serverError, entryId) =>
            {
                uploading = false;
                if (ok)
                {
                    CloudUploadHistory.Add(entryId, title);
                    Messages.Message("RAV_Cloud_Upload_OK".Translate(), MessageTypeDefOf.TaskCompletion);
                    Close();
                }
                else
                {
                    statusText = "RAV_Cloud_Upload_Failed".Translate(Window_CloudLibrary.CloudErrorText(serverError));
                }
            });
        }

        private static string NormalizeTags(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string[] parts = raw.Split(new char[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> kept = new List<string>();
            for (int i = 0; i < parts.Length && kept.Count < 3; i++)
            {
                string t = parts[i].Trim();
                if (t.Length > 0) kept.Add(t);
            }
            string joined = string.Join(", ", kept.ToArray());
            return joined.Length > 120 ? joined.Substring(0, 120) : joined;
        }
    }
}
