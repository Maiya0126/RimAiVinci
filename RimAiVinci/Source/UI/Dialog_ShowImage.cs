using System;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    public class Dialog_ShowImage : Window
    {
        private Texture2D image;
        private Texture2D backupImage;
        private ArtData art;
        private Pawn pawn;
        private Action<Texture2D> onApply;

        public override Vector2 InitialSize => new Vector2(600f, 700f);

        public Dialog_ShowImage(Texture2D tex, ArtData artData = null, Pawn owner = null, Action<Texture2D> applyCallback = null)
        {
            this.image = tex;
            this.art = artData;
            this.pawn = owner;
            this.onApply = applyCallback;
            this.doCloseX = true;
            this.doCloseButton = false;
            this.draggable = true;
            this.resizeable = true;
            this.absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);

            if (image == null)
            {
                RAVTheme.Label(inRect, "RAV_ShowImage_LoadFail".Translate().ToString(), GameFont.Small, RAVTheme.Danger, TextAnchor.MiddleCenter);
                return;
            }

            float bottom = 56f;
            float frameSide = Mathf.Min(inRect.width, inRect.height - bottom - 26f);
            Rect frameRect = new Rect((inRect.width - frameSide) * 0.5f, 0f, frameSide, frameSide);
            Rect imgRect = RAVTheme.Frame(frameRect, 10f);
            RAVTheme.Fill(imgRect, RAVTheme.ThumbBg);
            Widgets.DrawTextureFitted(imgRect, image, 1f);

            Rect captionRect = new Rect(frameRect.x, frameRect.yMax + 6f, frameRect.width, 18f);
            RAVTheme.Label(captionRect, "RAV_ShowImage_Size".Translate(image.width, image.height).ToString(),
                GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleCenter);

            Rect bar = new Rect(0f, inRect.height - 36f, inRect.width, 34f);
            RAVTheme.Fill(new Rect(bar.x, bar.y - 6f, bar.width, 1f), RAVTheme.LineStrong);

            float x = 2f;
            if (art != null && CloudConfig.IsReady && pawn != null)
            {
                if (RAVTheme.ButtonText(new Rect(x, bar.y, 168f, 32f), "RAV_Cloud_UploadEntry".Translate(), true, true, GameFont.Tiny))
                {
                    Find.WindowStack.Add(new Dialog_CloudUpload(art, pawn));
                }
                x += 176f;
            }

            if (RAVTheme.ButtonText(new Rect(x, bar.y, 124f, 32f), "RAV_BgRemoval_Btn".Translate(), false, true, GameFont.Tiny))
            {
                Find.WindowStack.Add(new Dialog_RemoveBackground(image, (result) =>
                {
                    if (result == null) return;
                    backupImage = image;
                    image = result;
                    onApply?.Invoke(result);
                }));
            }
            x += 132f;

            if (backupImage != null)
            {
                if (RAVTheme.ButtonText(new Rect(x, bar.y, 72f, 32f), "RAV_BgRemoval_Undo".Translate(), false, true, GameFont.Tiny))
                {
                    image = backupImage;
                    backupImage = null;
                    onApply?.Invoke(image);
                }
                x += 80f;
            }

            float closeX = Mathf.Max(x, inRect.width - 100f);
            if (RAVTheme.ButtonText(new Rect(closeX, bar.y, 96f, 32f), "RAV_Cloud_Close".Translate(), false, true, GameFont.Tiny))
            {
                Close();
            }
        }
    }
}
