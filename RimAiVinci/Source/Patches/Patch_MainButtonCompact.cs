using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    // 原版 MainButtonsRoot.DoButtons 只支持 minimized 的半宽，没有“只占图标宽度”的开关。
    // 这里接管一次底栏布局，把本模组按钮固定成图标宽度，其余按钮按原版权重分配。
    // 若本模组按钮不可见，直接放行原版方法，避免影响其他模组。
    [HarmonyPatch(typeof(MainButtonsRoot), "DoButtons")]
    public static class MainButtonsRoot_DoButtons_CompactPatch
    {
        private const float IconButtonWidth = 44f;
        private const string OurDefName = "RAV_GalleryTab";

        public static bool Prefix(List<MainButtonDef> ___allButtonsInOrder)
        {
            if (___allButtonsInOrder == null || ___allButtonsInOrder.Count == 0) return true;

            int ourIndex = -1;
            int lastVisible = -1;
            float otherWeight = 0f;
            for (int i = 0; i < ___allButtonsInOrder.Count; i++)
            {
                MainButtonDef def = ___allButtonsInOrder[i];
                if (def == null || def.Worker == null || !def.Worker.Visible) continue;
                lastVisible = i;
                if (def.defName == OurDefName)
                {
                    ourIndex = i;
                    continue;
                }
                otherWeight += def.minimized ? 0.5f : 1f;
            }

            if (ourIndex < 0 || otherWeight <= 0f) return true;

            float unit = (UI.screenWidth - IconButtonWidth) / otherWeight;
            GUI.color = Color.white;
            float x = 0f;
            for (int i = 0; i < ___allButtonsInOrder.Count; i++)
            {
                MainButtonDef def = ___allButtonsInOrder[i];
                if (def == null || def.Worker == null || !def.Worker.Visible) continue;

                float width = i == ourIndex ? IconButtonWidth : (def.minimized ? unit * 0.5f : unit);
                // 原版让最后一个可见按钮吃掉余量，保持底栏贴边
                if (i == lastVisible && i != ourIndex) width = UI.screenWidth - x;

                Rect rect = new Rect(x, UI.screenHeight - 35f, width, 36f);
                def.Worker.DoButton(rect);
                x += width;
            }
            return false;
        }
    }
}
