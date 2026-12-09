using UnityEngine;
using Verse;
using RimWorld;

namespace RimAiVinci
{
    public class MainButtonWorker_Cloud : MainButtonWorker_ToggleTab
    {
        private Texture2D cachedIcon;

        public override bool Visible
        {
            get
            {
                if (RimAiVinciMod.settings != null && !RimAiVinciMod.settings.showCloudTab) return false;
                if (!CloudConfig.IsReady) return false;
                return base.Visible;
            }
        }

        private Texture2D Icon
        {
            get
            {
                if (cachedIcon == null && !def.iconPath.NullOrEmpty())
                {
                    cachedIcon = ContentFinder<Texture2D>.Get(def.iconPath, true);
                }
                return cachedIcon;
            }
        }

        public override void DoButton(Rect rect)
        {
            Widgets.DrawAtlas(rect, Widgets.ButtonSubtleAtlas);

            if (Find.WindowStack.IsOpen(def.TabWindow)) Widgets.DrawHighlightSelected(rect);
            else if (Mouse.IsOver(rect)) Widgets.DrawHighlightIfMouseover(rect);

            if (Icon != null) Widgets.DrawTextureFitted(rect, Icon, 0.85f);

            if (Widgets.ButtonInvisible(rect)) Activate();

            if (!def.description.NullOrEmpty()) TooltipHandler.TipRegion(rect, def.description);
        }
    }
}
