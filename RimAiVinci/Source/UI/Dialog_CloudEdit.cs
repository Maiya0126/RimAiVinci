using System;
using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    // 作者修改自己云端作品的标题、标签与提示词。
    public class Dialog_CloudEdit : Window
    {
        private readonly CloudEntryDetail detail;
        private readonly Action onSaved;

        private string title;
        private string tags;
        private string prompt;
        private string negative;
        private string note;

        private bool isOriginal;
        private int mode;
        private bool saving;
        private string statusText = "";
        private bool statusIsError;
        private Vector2 scroll = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(760f, 720f);

        public Dialog_CloudEdit(CloudEntryDetail detail, Action onSaved)
        {
            this.detail = detail;
            this.onSaved = onSaved;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
            this.absorbInputAroundWindow = true;

            title = detail != null ? (detail.title ?? "") : "";
            tags = detail != null ? (detail.tags ?? "") : "";
            prompt = detail != null ? (detail.prompt ?? "") : "";
            negative = detail != null ? (detail.negative ?? "") : "";
            note = detail != null ? (detail.note ?? "") : "";
            isOriginal = detail != null && detail.is_original;
            mode = detail != null ? Mathf.Clamp(detail.mode, 0, 2) : 0;
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);
            CloudService.Pump();

            Rect header = new Rect(0f, 0f, inRect.width, 64f);
            RAVTheme.HeaderBand(header, "RAV_Cloud_EditTitle".Translate().ToString(),
                "RAV_Cloud_EditHint".Translate().ToString(),
                new Rect(inRect.width - 96f, 0f, 96f, 64f));

            if (RAVTheme.ButtonText(new Rect(inRect.width - 96f, 18f, 84f, 30f), "RAV_Cloud_Close".Translate()))
            {
                Close();
            }

            float bodyTop = 78f;
            float bottomHeight = 60f;
            float bodyHeight = inRect.height - bodyTop - bottomHeight;

            Rect body = new Rect(0f, bodyTop, inRect.width, bodyHeight);
            RAVTheme.Card(body, false, false);
            Rect inner = body.ContractedBy(14f);

            float contentHeight = 18f + 34f + 14f
                + 18f + 34f + 14f
                + 18f + 28f + 14f
                + 18f + 164f + 14f
                + 18f + 124f + 14f
                + 18f + 24f + 14f
                + 18f + (isOriginal ? 24f : 74f) + 14f;

            Rect viewRect = new Rect(0f, 0f, inner.width - 16f, contentHeight);
            Widgets.BeginScrollView(inner, ref scroll, viewRect);

            float y = 0f;
            y = DrawField(viewRect.width, y, "RAV_Cloud_Upload_TitleLabel", ref title, 34f, false);
            y = DrawField(viewRect.width, y, "RAV_Cloud_Upload_TagsLabel", ref tags, 34f, false);

            RAVTheme.SectionTitle(new Rect(0f, y, viewRect.width, 18f), "RAV_Cloud_Mode".Translate().ToString());
            y += 22f;
            float modeGap = 6f;
            float modeWidth = (viewRect.width - modeGap * 2f) / 3f;
            if (RAVTheme.Toggle(new Rect(0f, y, modeWidth, 26f), "RAV_Cloud_Mode_T2I".Translate(), mode == 0, GameFont.Tiny)) mode = 0;
            if (RAVTheme.Toggle(new Rect(modeWidth + modeGap, y, modeWidth, 26f), "RAV_Cloud_Mode_I2I".Translate(), mode == 1, GameFont.Tiny)) mode = 1;
            if (RAVTheme.Toggle(new Rect((modeWidth + modeGap) * 2f, y, modeWidth, 26f), "RAV_Cloud_Mode_Import".Translate(), mode == 2, GameFont.Tiny)) mode = 2;
            y += 26f + 14f;

            y = DrawField(viewRect.width, y, "RAV_Cloud_Prompt", ref prompt, 164f, true);
            y = DrawField(viewRect.width, y, "RAV_Cloud_NegativePrompt", ref negative, 124f, true);

            RAVTheme.SectionTitle(new Rect(0f, y, viewRect.width, 18f), "RAV_Cloud_Upload_SectionSource".Translate().ToString());
            y += 22f;
            RAVTheme.CheckboxLabeled(new Rect(0f, y, viewRect.width, 24f),
                "RAV_Cloud_Upload_Original".Translate(), ref isOriginal, GameFont.Tiny);
            y += 24f + 14f;

            RAVTheme.SectionTitle(new Rect(0f, y, viewRect.width, 18f), "RAV_Cloud_Source".Translate().ToString());
            y += 22f;
            if (isOriginal)
            {
                RAVTheme.Label(new Rect(0f, y, viewRect.width, 22f), "RAV_Cloud_EditNoteOriginal".Translate().ToString(),
                    GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            }
            else
            {
                note = RAVTheme.PaperTextArea(new Rect(0f, y, viewRect.width, 70f), note ?? "", false, GameFont.Tiny);
            }

            Widgets.EndScrollView();

            Rect bottom = new Rect(0f, inRect.height - bottomHeight, inRect.width, bottomHeight);
            RAVTheme.Fill(bottom, RAVTheme.Page);
            RAVTheme.Fill(new Rect(bottom.x, bottom.y, bottom.width, 1f), RAVTheme.LineStrong);

            if (!string.IsNullOrEmpty(statusText))
            {
                RAVTheme.Label(new Rect(16f, bottom.y + 14f, inRect.width - 320f, 32f), statusText,
                    GameFont.Tiny, statusIsError ? RAVTheme.Danger : RAVTheme.Positive, TextAnchor.MiddleLeft);
            }

            bool canSave = !saving && detail != null;
            if (RAVTheme.ButtonText(new Rect(inRect.width - 276f, bottom.y + 14f, 128f, 32f), "RAV_Cloud_EditSave".Translate(), true, canSave))
            {
                Save();
            }
            if (RAVTheme.ButtonText(new Rect(inRect.width - 140f, bottom.y + 14f, 124f, 32f), "RAV_Cloud_Cancel".Translate()))
            {
                Close();
            }
        }

        private float DrawField(float width, float y, string labelKey, ref string value, float height, bool multiline)
        {
            RAVTheme.SectionTitle(new Rect(0f, y, width, 18f), labelKey.Translate().ToString());
            y += 22f;

            Rect fieldRect = new Rect(0f, y, width, height);
            if (multiline)
            {
                value = RAVTheme.PaperTextArea(fieldRect, value ?? "", false, GameFont.Tiny);
            }
            else
            {
                value = Widgets.TextField(fieldRect, value ?? "");
            }
            return y + height + 14f;
        }

        private void Save()
        {
            if (saving || detail == null) return;

            string cleanTitle = (title ?? "").Trim();
            string cleanTags = (tags ?? "").Trim();
            string cleanPrompt = (prompt ?? "").Trim();
            string cleanNegative = (negative ?? "").Trim();
            string cleanNote = (note ?? "").Trim();

            if (cleanPrompt.Length == 0)
            {
                Fail("RAV_Cloud_Error_prompt_required");
                return;
            }
            if (cleanTitle.Length > 60) { Fail("RAV_Cloud_Error_title_long"); return; }
            if (cleanTags.Length > 120) { Fail("RAV_Cloud_Error_tags_long"); return; }
            if (cleanNegative.Length > 2000) { Fail("RAV_Cloud_Error_negative_long"); return; }
            if (!isOriginal && cleanNote.Length == 0) { Fail("RAV_Cloud_Error_note_required_for_repost"); return; }
            if (!isOriginal && cleanNote.Length > 200) { Fail("RAV_Cloud_Error_note_long"); return; }

            saving = true;
            statusText = "RAV_Cloud_Loading".Translate().ToString();
            statusIsError = false;

            CloudService.UpdateEntry(detail.id, cleanTitle, cleanTags, cleanPrompt, cleanNegative,
                isOriginal ? "" : cleanNote, isOriginal, mode, (ok, error) =>
                {
                    saving = false;
                    if (!ok)
                    {
                        statusText = "RAV_Cloud_Upload_Failed".Translate(Window_CloudLibrary.CloudErrorText(error)).ToString();
                        statusIsError = true;
                        return;
                    }

                    detail.title = cleanTitle;
                    detail.tags = cleanTags;
                    detail.prompt = cleanPrompt;
                    detail.negative = cleanNegative;
                    detail.note = isOriginal ? "" : cleanNote;
                    detail.is_original = isOriginal;
                    detail.mode = mode;

                    Messages.Message("RAV_Cloud_EditSaved".Translate(), MessageTypeDefOf.TaskCompletion);
                    if (onSaved != null) onSaved();
                    Close();
                });
        }

        private void Fail(string key)
        {
            statusText = key.Translate().ToString();
            statusIsError = true;
        }
    }
}
