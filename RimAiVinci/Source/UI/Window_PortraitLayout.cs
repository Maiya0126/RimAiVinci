using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    // 立绘排版窗口：拖动调整位置、滚轮缩放，支持仅当前小人或设为全局默认
    public class Window_PortraitLayout : Window
    {
        private const float PREVIEW_WIDTH = 356f;
        private const float PREVIEW_HEIGHT = 520f;
        private const float PREVIEW_TOP = 34f;
        private const float BASE_PORTRAIT_HEIGHT = 350f;
        private const float PREVIEW_BOTTOM_INSET = 30f;
        private const float PREVIEW_LEFT_INSET = 20f;

        private Pawn pawn;
        private PortraitLayout layout;
        private Texture2D portraitTex;
        private bool dragging;
        private bool canOperate;

        public override Vector2 InitialSize => new Vector2(600f, 700f);

        public Window_PortraitLayout(Pawn pawn)
        {
            this.pawn = pawn;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = false;
            this.absorbInputAroundWindow = true;

            layout = new PortraitLayout();
            canOperate = Current.ProgramState == ProgramState.Playing;
            if (!canOperate) return;

            layout.offsetX = RimAiVinciMod.settings.portraitOffsetX;
            layout.offsetY = RimAiVinciMod.settings.portraitOffsetY;
            layout.scale = RimAiVinciMod.settings.portraitScale;

            var store = Find.World != null ? Find.World.GetComponent<ArtDataStore>() : null;
            PortraitLayout saved;
            if (store != null && pawn != null && store.TryGetPortraitLayout(pawn.ThingID, out saved))
            {
                layout.CopyFrom(saved);
            }

            LoadPortraitTexture();
        }

        public override void PostClose()
        {
            base.PostClose();
            if (portraitTex != null)
            {
                Object.Destroy(portraitTex);
                portraitTex = null;
            }
        }

        private void LoadPortraitTexture()
        {
            if (pawn == null) return;
            var store = Find.World != null ? Find.World.GetComponent<ArtDataStore>() : null;
            if (store == null) return;

            string path = store.GetStatePortraitPath(pawn, PortraitStateHelper.GetCurrentState(pawn));
            if (string.IsNullOrEmpty(path)) path = store.GetActivePortraitPath(pawn);
            if (string.IsNullOrEmpty(path)) return;

            portraitTex = ArtFileSystem.LoadTextureFromDisk(path);
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);

            if (!canOperate)
            {
                RAVTheme.Label(inRect, "RAV_Layout_EntryHint".Translate().ToString(), GameFont.Small, RAVTheme.TextMuted, TextAnchor.MiddleCenter);
                return;
            }

            string pawnName = pawn != null ? (pawn.Name != null ? pawn.Name.ToStringShort : pawn.def.label) : "";
            RAVTheme.Fill(new Rect(0f, 7f, 3f, 22f), RAVTheme.Accent);
            RAVTheme.Label(new Rect(10f, 2f, inRect.width - 10f, 30f), "RAV_Layout_Title".Translate(pawnName).ToString(),
                GameFont.Medium, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Fill(new Rect(0f, 33f, inRect.width, 1f), RAVTheme.LineStrong);

            Rect previewRect = new Rect(0, PREVIEW_TOP, PREVIEW_WIDTH, PREVIEW_HEIGHT);
            DrawPreview(previewRect);

            Rect sideRect = new Rect(PREVIEW_WIDTH + 14f, PREVIEW_TOP, inRect.width - PREVIEW_WIDTH - 14f, PREVIEW_HEIGHT);
            DrawSidePanel(sideRect);

            DrawBottomButtons(inRect);
        }

        private void DrawPreview(Rect previewRect)
        {
            RAVTheme.Shadow(previewRect);
            RAVTheme.Fill(previewRect, RAVTheme.Mat);
            RAVTheme.Outline(previewRect, RAVTheme.LineStrong, 1f);

            if (portraitTex == null)
            {
                RAVTheme.Label(previewRect, "RAV_Layout_NoPortrait".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                return;
            }

            float displayedHeight = BASE_PORTRAIT_HEIGHT * layout.scale;
            float ratio = (float)portraitTex.width / portraitTex.height;
            float displayedWidth = displayedHeight * ratio;
            float localBottom = previewRect.height - PREVIEW_BOTTOM_INSET;

            GUI.BeginClip(previewRect);
            Rect localRect = new Rect(
                PREVIEW_LEFT_INSET + layout.offsetX * displayedHeight,
                localBottom - displayedHeight + layout.offsetY * displayedHeight,
                displayedWidth,
                displayedHeight
            );
            GUI.DrawTexture(localRect, portraitTex, ScaleMode.StretchToFill);

            // 参考线：信息面板底部
            RAVTheme.Fill(new Rect(0, previewRect.height - 2f, previewRect.width, 2f), new Color(0.663f, 0.616f, 0.545f, 0.9f));
            GUI.EndClip();

            RAVTheme.Label(new Rect(previewRect.x + 4f, previewRect.yMax + 3f, previewRect.width - 8f, 18f),
                "RAV_Layout_Hint".Translate().ToString(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);

            HandleDrag(previewRect, displayedHeight);
        }

        private void HandleDrag(Rect previewRect, float displayedHeight)
        {
            if (displayedHeight <= 0f) return;
            Event e = Event.current;

            if (e.type == EventType.MouseDown && e.button == 0 && previewRect.Contains(e.mousePosition))
            {
                dragging = true;
                e.Use();
            }
            else if (dragging && e.type == EventType.MouseDrag)
            {
                layout.offsetX = Mathf.Clamp(layout.offsetX + e.delta.x / displayedHeight, -3f, 3f);
                layout.offsetY = Mathf.Clamp(layout.offsetY - e.delta.y / displayedHeight, -3f, 3f);
                e.Use();
            }
            else if (dragging && (e.type == EventType.MouseUp || e.type == EventType.Ignore))
            {
                dragging = false;
                e.Use();
            }

            if ((e.type == EventType.ScrollWheel || e.type == EventType.MouseDown) && previewRect.Contains(e.mousePosition))
            {
                if (e.type == EventType.ScrollWheel)
                {
                    layout.scale = Mathf.Clamp(layout.scale - e.delta.y * 0.02f, 0.3f, 2.5f);
                    e.Use();
                }
            }
        }

        private void DrawSidePanel(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect inner = rect.ContractedBy(12f);
            float y = inner.y;

            RAVTheme.SectionTitle(new Rect(inner.x, y, inner.width, 16f), "RAV_Layout_OffsetX".Translate(layout.offsetX.ToString("P0")).ToString());
            y += 20f;
            RAVTheme.Label(new Rect(inner.x, y, inner.width, 18f), "RAV_Layout_OffsetY".Translate(layout.offsetY.ToString("P0")).ToString(),
                GameFont.Tiny, RAVTheme.Ink, TextAnchor.MiddleLeft);
            y += 18f;
            RAVTheme.Label(new Rect(inner.x, y, inner.width, 18f), "RAV_Layout_Scale".Translate(layout.scale.ToString("P0")).ToString(),
                GameFont.Tiny, RAVTheme.Ink, TextAnchor.MiddleLeft);
            y += 24f;

            float step = Event.current.shift ? 0.05f : 0.01f;
            float btnW = 52f;
            float btnH = 24f;
            float centerX = inner.x + (inner.width - btnW) / 2f;

            if (RAVTheme.ButtonText(new Rect(centerX, y, btnW, btnH), "↑", false, true, GameFont.Tiny)) layout.offsetY += step;
            y += btnH + 4f;
            if (RAVTheme.ButtonText(new Rect(centerX - btnW - 4f, y, btnW, btnH), "←", false, true, GameFont.Tiny)) layout.offsetX -= step;
            if (RAVTheme.ButtonText(new Rect(centerX, y, btnW, btnH), "•", false, true, GameFont.Tiny)) { layout.offsetX = 0f; layout.offsetY = 0f; }
            if (RAVTheme.ButtonText(new Rect(centerX + btnW + 4f, y, btnW, btnH), "→", false, true, GameFont.Tiny)) layout.offsetX += step;
            y += btnH + 4f;
            if (RAVTheme.ButtonText(new Rect(centerX, y, btnW, btnH), "↓", false, true, GameFont.Tiny)) layout.offsetY -= step;
            y += btnH + 10f;

            RAVTheme.Label(new Rect(inner.x, y, inner.width, 48f), "RAV_Layout_NudgeHint".Translate().ToString(),
                GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.UpperLeft);
            y += 52f;

            // 数值越界时也做一次夹紧，避免按钮微调把立绘推飞
            layout.offsetX = Mathf.Clamp(layout.offsetX, -3f, 3f);
            layout.offsetY = Mathf.Clamp(layout.offsetY, -3f, 3f);
            layout.scale = Mathf.Clamp(layout.scale, 0.3f, 2.5f);
        }

        private void DrawBottomButtons(Rect inRect)
        {
            float y = PREVIEW_TOP + PREVIEW_HEIGHT + 26f;
            float half = (inRect.width - 6f) / 2f;

            if (RAVTheme.ButtonText(new Rect(0, y, half, 28f), "RAV_Layout_ApplyPawn".Translate(), true, true, GameFont.Tiny))
            {
                var store = Find.World.GetComponent<ArtDataStore>();
                if (store != null && pawn != null)
                {
                    store.SetPortraitLayout(pawn.ThingID, layout);
                    Messages.Message("RAV_Layout_Saved".Translate(), MessageTypeDefOf.TaskCompletion, false);
                }
            }
            if (RAVTheme.ButtonText(new Rect(half + 6f, y, half, 28f), "RAV_Layout_ApplyGlobal".Translate(), false, true, GameFont.Tiny))
            {
                RimAiVinciMod.settings.portraitOffsetX = layout.offsetX;
                RimAiVinciMod.settings.portraitOffsetY = layout.offsetY;
                RimAiVinciMod.settings.portraitScale = layout.scale;
                RimAiVinciMod.settings.Write();
                var store = Find.World.GetComponent<ArtDataStore>();
                if (store != null) store.ClearAllPortraitLayouts();
                Messages.Message("RAV_Layout_GlobalSaved".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            y += 34f;
            if (RAVTheme.ButtonText(new Rect(0, y, half, 28f), "RAV_Layout_UseGlobal".Translate(), false, true, GameFont.Tiny))
            {
                var store = Find.World.GetComponent<ArtDataStore>();
                if (store != null && pawn != null) store.ClearPortraitLayout(pawn.ThingID);
                layout.offsetX = RimAiVinciMod.settings.portraitOffsetX;
                layout.offsetY = RimAiVinciMod.settings.portraitOffsetY;
                layout.scale = RimAiVinciMod.settings.portraitScale;
                Messages.Message("RAV_Layout_ResetDone".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }
            if (RAVTheme.ButtonText(new Rect(half + 6f, y, half, 28f), "RAV_Layout_Reset".Translate(), false, true, GameFont.Tiny))
            {
                layout.offsetX = 0f;
                layout.offsetY = 0f;
                layout.scale = 1f;
            }
        }
    }
}
