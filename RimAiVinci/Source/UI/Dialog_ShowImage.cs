using UnityEngine;
using Verse;

namespace RimAiVinci
{
    public class Dialog_ShowImage : Window
    {
        private Texture2D image;
        private ArtData art;
        private Pawn pawn;

        public override Vector2 InitialSize => new Vector2(600f, 650f);

        public Dialog_ShowImage(Texture2D tex, ArtData artData = null, Pawn owner = null)
        {
            this.image = tex;
            this.art = artData;
            this.pawn = owner;
            this.doCloseX = true;
            this.doCloseButton = true;
            this.draggable = true;
            this.resizeable = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (image != null)
            {
                Rect imgRect = new Rect(0, 0, inRect.width, inRect.width);
                Widgets.DrawTextureFitted(imgRect, image, 1.0f);

                Rect labelRect = new Rect(0, inRect.width + 10, inRect.width, 30);
                Widgets.Label(labelRect, "RAV_ShowImage_Size".Translate(image.width, image.height));

                if (art != null && CloudConfig.IsReady && pawn != null)
                {
                    Rect uploadRect = new Rect(0, inRect.height - 40, 180, 32);
                    if (Widgets.ButtonText(uploadRect, "RAV_Cloud_UploadEntry".Translate()))
                    {
                        Find.WindowStack.Add(new Dialog_CloudUpload(art, pawn));
                    }
                }
            }
            else
            {
                Widgets.Label(inRect, "RAV_ShowImage_LoadFail".Translate());
            }
        }
    }
}
