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
        private volatile int uploadPercent;
        private volatile bool uploadSent;
        private string statusText = "";
        private bool statusIsError;

        private Vector2 scroll = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(900f, 800f);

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
            RAVTheme.Fill(inRect, RAVTheme.Page);

            CloudService.Pump();

            Rect header = new Rect(0f, 0f, inRect.width, 64f);
            RAVTheme.HeaderBand(header, "RAV_Cloud_Upload_Title".Translate().ToString(), "RAV_Cloud_Upload_HeaderHint".Translate().ToString(), new Rect(inRect.width - 160f, 0f, 160f, 64f));

            if (!CloudConfig.IsReady)
            {
                DrawCenterNotice(inRect, "RAV_Cloud_NotConfigured", "RAV_Cloud_ConfigHint");
                return;
            }

            if (sourceTexture == null)
            {
                DrawCenterNotice(inRect, "RAV_Cloud_Upload_NoTexture", null);
                return;
            }

            float bodyTop = 78f;
            float bottomBarHeight = 68f;
            float bodyHeight = inRect.height - bodyTop - bottomBarHeight;
            float leftWidth = 306f;

            Rect frameRect = new Rect(0f, bodyTop, leftWidth, leftWidth);
            Rect previewInner = RAVTheme.Frame(frameRect, 10f);
            RAVTheme.Fill(previewInner, RAVTheme.ThumbBg);
            Widgets.DrawTextureFitted(previewInner, sourceTexture, 1f);

            RAVTheme.Label(new Rect(frameRect.x + 2f, frameRect.yMax + 6f, frameRect.width, 16f),
                "RAV_Cloud_Upload_Preview".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            Rect metaCard = new Rect(0f, frameRect.yMax + 26f, leftWidth, bodyHeight - frameRect.height - 26f);
            RAVTheme.Card(metaCard, false, false);
            DrawLocalMeta(metaCard.ContractedBy(14f));

            Rect formCard = new Rect(leftWidth + 16f, bodyTop, inRect.width - leftWidth - 16f, bodyHeight);
            RAVTheme.Card(formCard, false, false);
            Rect formInner = formCard.ContractedBy(16f);

            string noticeText = "<b>" + "RAV_Cloud_Upload_NoticeTitle".Translate().ToString() + "</b>\n" +
                                "RAV_Cloud_Upload_Notice".Translate().ToString();
            float formViewWidth = formInner.width - 16f;
            GameFont oldNoticeFont = Text.Font;
            Text.Font = GameFont.Tiny;
            float noticeTextHeight = Text.CalcHeight(noticeText, formViewWidth - 24f);
            Text.Font = oldNoticeFont;
            float noticeHeight = noticeTextHeight + 24f;

            // 按各区块固定行高预算滚动内容高度，避免底部被裁切（规则21）。
            float contentHeight = noticeHeight + 14f
                + 26f
                + 81f * 3f
                + 163f
                + 14f + 26f + 32f
                + (isOriginal ? 0f : 38f)
                + 115f
                + 66f
                + 16f;
            Rect viewRect = new Rect(0f, 0f, formViewWidth, contentHeight);
            Widgets.BeginScrollView(formInner, ref scroll, viewRect);

            float y = 0f;
            float width = viewRect.width;

            Rect noticeRect = new Rect(0f, y, width, noticeHeight);
            RAVTheme.FillRound(noticeRect, RAVTheme.PanelAlt, 5f);
            RAVTheme.RoundOutline(noticeRect, RAVTheme.Accent, RAVTheme.PanelAlt, 5f);
            RAVTheme.Label(new Rect(noticeRect.x + 12f, noticeRect.y + 10f, noticeRect.width - 24f, noticeTextHeight + 4f),
                noticeText, GameFont.Tiny, RAVTheme.Ink, TextAnchor.UpperLeft);
            y += noticeHeight + 14f;

            RAVTheme.SectionTitle(new Rect(0f, y, width, 18f), "RAV_Cloud_Upload_SectionContent".Translate().ToString());
            y += 26f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_TitleLabel", "RAV_Cloud_Upload_TitleHint", false);
            title = Widgets.TextField(new Rect(0f, y, width, 28f), title ?? "");
            title = TrimTo(title, 60);
            y += 42f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_AuthorLabel", "RAV_Cloud_Upload_AuthorHint", false);
            author = Widgets.TextField(new Rect(0f, y, width, 28f), author ?? "");
            author = TrimTo(author, 32);
            y += 42f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_TagsLabel", "RAV_Cloud_Upload_TagsHint", false);
            tags = Widgets.TextField(new Rect(0f, y, width, 28f), tags ?? "");
            tags = TrimTo(tags, 120);
            y += 42f;

            y = DrawFieldLabel(y, width, "RAV_Cloud_Prompt", "RAV_Cloud_Upload_PromptHint", true);
            prompt = Widgets.TextArea(new Rect(0f, y, width, 112f), prompt ?? "");
            prompt = TrimTo(prompt, 4000);
            y += 124f;

            RAVTheme.Divider(new Rect(0f, y, width, 1f));
            y += 14f;
            RAVTheme.SectionTitle(new Rect(0f, y, width, 18f), "RAV_Cloud_Upload_SectionSource".Translate().ToString());
            y += 26f;

            RAVTheme.CheckboxLabeled(new Rect(0f, y, width, 24f), "RAV_Cloud_Upload_Original".Translate(), ref isOriginal, GameFont.Tiny);
            y += 32f;

            if (!isOriginal)
            {
                RAVTheme.Label(new Rect(0f, y, width, 34f), "RAV_Cloud_Upload_RepostHint".Translate().ToString(), GameFont.Tiny, RAVTheme.Accent, TextAnchor.UpperLeft);
                y += 38f;
            }

            y = DrawFieldLabel(y, width, "RAV_Cloud_Upload_Note", isOriginal ? "RAV_Cloud_Upload_NoteOptional" : "RAV_Cloud_Upload_NoteRequired", !isOriginal);
            note = Widgets.TextArea(new Rect(0f, y, width, 66f), note ?? "");
            note = TrimTo(note, 200);
            y += 76f;

            RAVTheme.CheckboxLabeled(new Rect(0f, y, width, 24f), "RAV_Cloud_Upload_ConsentShort".Translate(), ref consented, GameFont.Tiny);
            y += 28f;
            RAVTheme.Label(new Rect(0f, y, width, 38f), "RAV_Cloud_Upload_Consent".Translate().ToString(),
                GameFont.Tiny, consented ? RAVTheme.TextMuted : RAVTheme.TextFaint, TextAnchor.UpperLeft);

            Widgets.EndScrollView();

            DrawBottomBar(new Rect(0f, inRect.height - bottomBarHeight, inRect.width, bottomBarHeight));
        }

        private void DrawCenterNotice(Rect inRect, string labelKey, string hintKey)
        {
            RAVTheme.Label(new Rect(0f, inRect.height * 0.35f, inRect.width, 40f), labelKey.Translate().ToString(), GameFont.Medium, RAVTheme.Ink, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(hintKey))
            {
                RAVTheme.Label(new Rect(inRect.width * 0.15f, inRect.height * 0.45f, inRect.width * 0.7f, 60f), hintKey.Translate().ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
            }
            if (RAVTheme.ButtonText(new Rect(inRect.width - 132f, inRect.height - 46f, 120f, 32f), "RAV_Cloud_Close".Translate()))
            {
                Close();
            }
        }

        private void DrawBottomBar(Rect rect)
        {
            RAVTheme.Fill(rect, RAVTheme.Page);
            RAVTheme.Fill(new Rect(rect.x, rect.y, rect.width, 1f), RAVTheme.LineStrong);

            Rect statusRect = new Rect(16f, rect.y + 9f, rect.width - 310f, 22f);
            if (uploading)
            {
                int percent = uploadPercent;
                string stage = uploadSent ? "RAV_Cloud_Upload_Processing".Translate().ToString()
                                          : "RAV_Cloud_Upload_Running".Translate().ToString() + " " + percent + "%";
                RAVTheme.Label(statusRect, stage, GameFont.Small, RAVTheme.Ink, TextAnchor.MiddleLeft);
                RAVTheme.ProgressBar(new Rect(16f, rect.y + 36f, Mathf.Max(160f, rect.width - 330f), 10f), percent / 100f);
            }
            else if (!string.IsNullOrEmpty(statusText))
            {
                RAVTheme.Label(new Rect(16f, rect.y + 8f, rect.width - 310f, 50f), statusText, GameFont.Tiny,
                    statusIsError ? RAVTheme.Danger : RAVTheme.TextMuted, TextAnchor.UpperLeft);
            }
            else
            {
                RAVTheme.Label(statusRect, "RAV_Cloud_Upload_FooterHint".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }

            bool canUpload = !uploading && consented && !string.IsNullOrEmpty(prompt.Trim()) &&
                             (isOriginal || !string.IsNullOrEmpty(note.Trim()));

            Rect uploadRect = new Rect(rect.width - 274f, rect.y + 16f, 140f, 36f);
            Rect closeRect = new Rect(rect.width - 124f, rect.y + 16f, 108f, 36f);

            if (RAVTheme.ButtonText(uploadRect, uploading ? "RAV_Cloud_Upload_Running".Translate() : "RAV_Cloud_Upload_Button".Translate(), true, canUpload))
            {
                StartUpload();
            }

            if (RAVTheme.ButtonText(closeRect, "RAV_Cloud_Close".Translate(), false, !uploading))
            {
                Close();
            }
        }

        private void DrawLocalMeta(Rect rect)
        {
            RAVTheme.SectionTitle(new Rect(rect.x, rect.y, rect.width, 18f), "RAV_Cloud_Upload_LocalMeta".Translate().ToString());
            float y = rect.y + 26f;

            string provider = art != null ? art.provider : "";
            string model = art != null ? art.model : "";
            string style = art != null ? art.style : "";

            if (string.IsNullOrEmpty(provider) && string.IsNullOrEmpty(model))
            {
                RAVTheme.Label(new Rect(rect.x, y, rect.width, 54f), "RAV_Cloud_Upload_MetaMissing".Translate().ToString(), GameFont.Tiny, RAVTheme.Accent, TextAnchor.UpperLeft);
                return;
            }

            y = DrawMetaRow(rect, y, "RAV_Cloud_Provider", provider);
            y = DrawMetaRow(rect, y, "RAV_Cloud_Model", model);
            DrawMetaRow(rect, y, "RAV_Cloud_Style", style);
        }

        private float DrawMetaRow(Rect rect, float y, string labelKey, string value)
        {
            RAVTheme.Label(new Rect(rect.x, y, rect.width, 16f), labelKey.Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            RAVTheme.Label(new Rect(rect.x, y + 15f, rect.width, 18f), string.IsNullOrEmpty(value) ? "-" : value, GameFont.Tiny, RAVTheme.Ink, TextAnchor.MiddleLeft);
            return y + 38f;
        }

        private float DrawFieldLabel(float y, float width, string labelKey, string hintKey, bool required)
        {
            RAVTheme.Label(new Rect(0f, y, width, 18f), labelKey.Translate().ToString(), GameFont.Small, required ? RAVTheme.Accent : RAVTheme.Ink, TextAnchor.MiddleLeft);
            y += 19f;
            RAVTheme.Label(new Rect(0f, y, width, 16f), hintKey.Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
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
            uploadPercent = 0;
            uploadSent = false;
            statusText = "";
            statusIsError = false;

            string error;
            bool keepAlpha = CloudImageUtil.HasTransparency(sourceTexture);
            byte[] thumb = CloudImageUtil.EncodeThumb(sourceTexture, keepAlpha, out error);
            if (thumb == null)
            {
                uploading = false;
                statusText = "RAV_Cloud_Upload_EncodeFailed".Translate(error ?? "").ToString();
                statusIsError = true;
                return;
            }

            byte[] previewBytes = CloudImageUtil.EncodePreview(sourceTexture, keepAlpha, out error);
            if (previewBytes == null)
            {
                uploading = false;
                statusText = "RAV_Cloud_Upload_EncodeFailed".Translate(error ?? "").ToString();
                statusIsError = true;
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
                preview_b64 = Convert.ToBase64String(previewBytes)
            };

            CloudService.Upload(request, (progress) =>
            {
                int percent = Mathf.Clamp(Mathf.RoundToInt(progress * 100f), 0, 100);
                uploadPercent = percent;
                if (percent >= 100) uploadSent = true;
            }, (ok, serverError, entryId) =>
            {
                uploading = false;
                uploadSent = false;
                if (ok)
                {
                    CloudUploadHistory.Add(entryId, title);
                    Messages.Message("RAV_Cloud_Upload_OK".Translate(), MessageTypeDefOf.TaskCompletion);
                    Close();
                }
                else
                {
                    statusText = "RAV_Cloud_Upload_Failed".Translate(Window_CloudLibrary.CloudErrorText(serverError)).ToString();
                    statusIsError = true;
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
