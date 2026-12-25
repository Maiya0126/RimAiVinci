using UnityEngine;
using Verse;
using RimWorld;
using Verse.Sound;
using System.Collections.Generic;
using System.IO;

namespace RimAiVinci
{
    public enum GenerationMode { TextToImage, ImageToImage }

    public class Window_ArtCreator : Window
    {
        private Pawn targetPawn;
        private PromptOptions options = new PromptOptions();
        private Texture2D generatedTexture = null;
        private Texture2D referenceTexture = null;
        private bool referenceFromInGameSprite = false;
        private Texture2D uploadedTexture = null;
        private Texture2D cachedMemorialTexture = null;
        private bool memorialTextureChecked = false;
        private bool isGenerating = false;
        private bool hasSavedCurrent = false;
        private GenerationMode currentMode = GenerationMode.TextToImage;
        private ArtStyle lastStyle = ArtStyle.Standard;
        private PortraitState? targetState = null;

        private string lastProvider = "";
        private string lastModel = "";
        private string lastStyleKey = "";
        private int lastMode = 0;
        private float lastStrength = 0f;

        private Vector2 scrollPosRight = Vector2.zero;
        private bool lockSeed = false;
        private string seedInput = "";
        private int lastUsedSeed = 0;
        private Rot4 currentRotation = Rot4.South;
        private Texture2D bgRemovalBackup = null;
        private bool isExtractingTags = false;

        private bool IsStateEditMode => targetState != null && options.editState != null;
        private float EffectiveI2iStrength => IsStateEditMode
            ? (targetState.Value == PortraitState.Sleeping ? 0.7f : 0.4f)
            : RimAiVinciMod.settings.i2iStrength;

        public override Vector2 InitialSize => new Vector2(950f, 950f);

        public Window_ArtCreator(Pawn p)
        {
            this.targetPawn = p;
            this.doCloseButton = false;
            this.doCloseX = true;
            this.draggable = true;
            this.resizeable = false;
        }

        public Window_ArtCreator(Pawn p, PortraitState state)
        {
            this.targetPawn = p;
            this.targetState = state;
            this.options.editState = state;
            this.options.style = ArtStyle.BustPortrait;
            this.lastStyle = ArtStyle.BustPortrait;
            // 状态立绘改为在基础肖像上编辑，只替换面部表情
            string fragment = PortraitStateHelper.GetStatePromptFragment(state);
            if (!string.IsNullOrEmpty(fragment)) options.extraPrompt = fragment;
            this.currentMode = GenerationMode.ImageToImage;
            this.options.isImg2ImgMode = true;
            try
            {
                var store = Find.World?.GetComponent<ArtDataStore>();
                string baseRel = store != null ? store.FindBasePortraitPath(p) : null;
                if (!string.IsNullOrEmpty(baseRel))
                {
                    Texture2D baseTex = ArtFileSystem.LoadTextureFromDisk(baseRel);
                    if (baseTex != null)
                    {
                        SetReferenceImage(PadToSquare1024(baseTex));
                        UnityEngine.Object.Destroy(baseTex);
                    }
                }
            }
            catch { }
            this.doCloseButton = false;
            this.doCloseX = true;
            this.draggable = true;
            this.resizeable = false;
        }

        // 从云端套用提示词：把整段提示词当作自定义主提示词，不叠加当前小人的种族/服装等碎片
        public Window_ArtCreator(Pawn p, string presetPrompt)
        {
            this.targetPawn = p;
            this.options.style = ArtStyle.Custom;
            this.options.extraPrompt = presetPrompt ?? "";
            this.options.readAge = false;
            this.options.readRace = false;
            this.options.readGender = false;
            this.options.readApparel = false;
            this.options.readHairStyle = false;
            this.options.readHairColor = false;
            this.options.readTraits = false;
            this.options.readBackground = false;
            this.options.readHealth = false;
            this.options.readQuality = false;
            this.options.readSkinColor = false;
            this.options.readEyeColor = false;
            this.options.readBodyType = false;
            this.options.readWeapon = false;
            this.options.readRimTalkPersona = false;
            this.lastStyle = ArtStyle.Custom;
            this.doCloseButton = false;
            this.doCloseX = true;
            this.draggable = true;
            this.resizeable = false;
        }

        private string BuildFinalPrompt()
        {
            return PawnPromptBuilder.BuildPromptFromPawn(targetPawn, options);
        }

        public override void PostClose()
        {
            base.PostClose();
            if (generatedTexture != null) { UnityEngine.Object.Destroy(generatedTexture); generatedTexture = null; }
            if (referenceTexture != null) { UnityEngine.Object.Destroy(referenceTexture); referenceTexture = null; }
            if (uploadedTexture != null) { UnityEngine.Object.Destroy(uploadedTexture); uploadedTexture = null; }
            if (bgRemovalBackup != null) { UnityEngine.Object.Destroy(bgRemovalBackup); bgRemovalBackup = null; }
            if (cachedMemorialTexture != null) { UnityEngine.Object.Destroy(cachedMemorialTexture); cachedMemorialTexture = null; }
        }

        private bool IsUploadOnlyMode => !PawnPortraitTypeHelper.CanAIGenerate(targetPawn);
        private bool IsDeadPawn => targetPawn != null && targetPawn.Dead;

        private Texture2D LoadMemorialTexture()
        {
            if (memorialTextureChecked) return cachedMemorialTexture;
            memorialTextureChecked = true;
            var store = Find.World.GetComponent<ArtDataStore>();
            var arts = store?.GetArtForPawn(targetPawn);
            if (arts == null || arts.Count == 0) return null;
            for (int i = arts.Count - 1; i >= 0; i--)
            {
                Texture2D t = ArtFileSystem.LoadTextureFromDisk(arts[i].relativePath);
                if (t != null)
                {
                    cachedMemorialTexture = t;
                    return cachedMemorialTexture;
                }
            }
            return null;
        }

        public override void DoWindowContents(Rect inRect)
        {
            RAVTheme.Fill(inRect, RAVTheme.Page);

            string pawnName = targetPawn.Name != null ? targetPawn.Name.ToStringShort : targetPawn.def.label;

            if (IsUploadOnlyMode)
            {
                DrawUploadOnlyWindow(inRect);
                return;
            }

            if (options.style != lastStyle)
            {
                bool bustToggled = (options.style == ArtStyle.BustPortrait) != (lastStyle == ArtStyle.BustPortrait);
                if (options.style == ArtStyle.BustPortrait)
                {
                    // 半身肖像：只默认勾选对胸像有用的项
                    options.ApplyBustDefaults(currentMode == GenerationMode.ImageToImage);
                }
                else if (options.style == ArtStyle.Custom)
                {
                    options.readAge = false; options.readRace = false; options.readGender = false;
                    options.readApparel = false; options.readHairStyle = false; options.readHairColor = false;
                    options.readTraits = false; options.readBackground = false; options.readHealth = false;
                    options.readQuality = false; options.readSkinColor = false; options.readEyeColor = false;
                    options.readBodyType = false; options.readWeapon = false; options.readRimTalkPersona = false;
                }
                else if (lastStyle == ArtStyle.BustPortrait)
                {
                    // 离开半身肖像：恢复当前模式的通用默认勾选
                    options.ApplyModeDefaults(currentMode == GenerationMode.ImageToImage);
                }
                lastStyle = options.style;
                // 图生图点到半身肖像时立即按上半身方式提取或重抓底图；手动上传/粘贴的底图保持不动
                if (bustToggled && !IsStateEditMode && currentMode == GenerationMode.ImageToImage)
                {
                    if (referenceTexture == null)
                    {
                        if (options.style == ArtStyle.BustPortrait) CaptureInGameReference();
                    }
                    else if (referenceFromInGameSprite)
                    {
                        CaptureInGameReference();
                    }
                }
            }

            RAVTheme.Fill(new Rect(1f, 8f, 3f, 26f), RAVTheme.Accent);
            RAVTheme.Label(new Rect(12f, 0f, inRect.width - 320f, 40f), "RAV_ArtCreator_Title".Translate(pawnName), GameFont.Medium, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Fill(new Rect(0f, 42f, inRect.width, 1f), RAVTheme.LineStrong);

            float modeBtnWidth = 150f;
            Rect btnModeTxt = new Rect(inRect.width - modeBtnWidth * 2 - 10, 6, modeBtnWidth, 26);
            Rect btnModeImg = new Rect(inRect.width - modeBtnWidth, 6, modeBtnWidth, 26);

            if (IsStateEditMode)
            {
                currentMode = GenerationMode.ImageToImage;
            }
            else
            {
                if (RAVTheme.Toggle(btnModeTxt, "RAV_Mode_Txt2Img".Translate(), currentMode == GenerationMode.TextToImage, GameFont.Tiny))
                {
                    if (currentMode != GenerationMode.TextToImage)
                    {
                        currentMode = GenerationMode.TextToImage;
                        if (options.style == ArtStyle.CharacterSheet) options.style = ArtStyle.Standard;
                        options.ApplyModeDefaults(false);
                    }
                }

                if (RAVTheme.Toggle(btnModeImg, "RAV_Mode_Img2Img".Translate(), currentMode == GenerationMode.ImageToImage, GameFont.Tiny))
                {
                    if (currentMode != GenerationMode.ImageToImage)
                    {
                        currentMode = GenerationMode.ImageToImage;
                        options.ApplyModeDefaults(true);
                        // 半身肖像切入图生图且尚无底图时立即提取上半身底图；来自游戏立绘的底图按当前样式重抓
                        if (!IsStateEditMode &&
                            (referenceFromInGameSprite || (referenceTexture == null && options.style == ArtStyle.BustPortrait)))
                        {
                            CaptureInGameReference();
                        }
                    }
                }
            }
            options.isImg2ImgMode = (currentMode == GenerationMode.ImageToImage);

            float margin = 10f;
            float leftWidth = 350f;
            float bottomHeight = 60f;
            float panelHeight = inRect.height - 50 - bottomHeight;

            Rect rectLeft = new Rect(0, 50, leftWidth, panelHeight);
            Rect rectRight = new Rect(leftWidth + margin, 50, inRect.width - leftWidth - margin, panelHeight);

            DrawLeftPanel(rectLeft);
            DrawRightPanel(rectRight);
            DrawBottomButtons(inRect, rectRight.x);
        }

        private void DrawLeftPanel(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect frameRect = rect.ContractedBy(10); frameRect.height = frameRect.width;
            Rect imgRect = RAVTheme.Frame(frameRect, 8f);

            Texture2D displayTex = generatedTexture;
            bool showLivePreview = (displayTex == null);
            if (currentMode == GenerationMode.ImageToImage && referenceTexture != null && displayTex == null)
            {
                displayTex = referenceTexture;
                showLivePreview = false;
            }
            if (IsDeadPawn) showLivePreview = false;
            if (IsDeadPawn && displayTex == null) displayTex = LoadMemorialTexture();

            if (showLivePreview)
            {
                RenderTexture portrait = PortraitsCache.Get(targetPawn, new Vector2(512, 512), currentRotation);
                GUI.DrawTexture(imgRect, portrait, ScaleMode.ScaleToFit);

                if (!isGenerating)
                {
                    Rect btnRotLeft = new Rect(imgRect.x + 5, imgRect.y + 5, 24, 24);
                    Rect btnRotRight = new Rect(imgRect.xMax - 29, imgRect.y + 5, 24, 24);

                    RAVTheme.FillRound(btnRotLeft, Mouse.IsOver(btnRotLeft) ? RAVTheme.PanelAlt : RAVTheme.Panel, 5f);
                    Widgets.DrawTextureFitted(btnRotLeft.ContractedBy(4f), TexUI.RotLeftTex, 1f);
                    RAVTheme.FillRound(btnRotRight, Mouse.IsOver(btnRotRight) ? RAVTheme.PanelAlt : RAVTheme.Panel, 5f);
                    Widgets.DrawTextureFitted(btnRotRight.ContractedBy(4f), TexUI.RotRightTex, 1f);

                    if (Widgets.ButtonInvisible(btnRotLeft))
                    {
                        currentRotation.Rotate(RotationDirection.Counterclockwise);
                        SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    }
                    if (Widgets.ButtonInvisible(btnRotRight))
                    {
                        currentRotation.Rotate(RotationDirection.Clockwise);
                        SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    }
                }
            }
            else
            {
                Widgets.DrawTextureFitted(imgRect, displayTex, 1.0f);
                if (!isGenerating && displayTex != null)
                {
                    TooltipHandler.TipRegion(imgRect, "RAV_ArtCreator_ClickZoom".Translate());
                    if (Widgets.ButtonInvisible(imgRect))
                    {
                        if (displayTex == generatedTexture && generatedTexture != null)
                        {
                            Find.WindowStack.Add(new Dialog_ShowImage(displayTex, null, null, (result) =>
                            {
                                if (result == null) return;
                                if (bgRemovalBackup != null && result == bgRemovalBackup)
                                {
                                    generatedTexture = result;
                                    bgRemovalBackup = null;
                                }
                                else if (result != generatedTexture)
                                {
                                    if (bgRemovalBackup == null) bgRemovalBackup = generatedTexture;
                                    generatedTexture = result;
                                }
                            }));
                        }
                        else
                        {
                            Find.WindowStack.Add(new Dialog_ShowImage(displayTex));
                        }
                    }
                }
            }

            if (isGenerating) { Widgets.DrawBoxSolid(imgRect, new Color(0, 0, 0, 0.5f)); Text.Anchor = TextAnchor.MiddleCenter; Widgets.Label(imgRect, "RAV_ArtCreator_Generating".Translate()); Text.Anchor = TextAnchor.UpperLeft; }

            float y = imgRect.yMax + 6;
            float sw = rect.width - 20;

            if (generatedTexture != null && !isGenerating)
            {
                if (RAVTheme.ButtonFilled(new Rect(rect.x + 10, y, sw, 26), "RAV_ArtCreator_UseAsRef".Translate(), RAVTheme.Accent, RAVTheme.Mat, GameFont.Tiny))
                {
                    SetReferenceImage(generatedTexture);
                    generatedTexture = null;
                    if (currentMode != GenerationMode.ImageToImage)
                    {
                        currentMode = GenerationMode.ImageToImage;
                        options.ApplyModeDefaults(true);
                    }
                    SoundDefOf.Click.PlayOneShotOnCamera();
                }
                y += 30;
            }

            if (generatedTexture != null && !isGenerating)
            {
                float halfW = (sw - 4f) / 2f;
                if (bgRemovalBackup == null)
                {
                    if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, halfW, 26), "RAV_BgRemoval_Btn".Translate(), false, true, GameFont.Tiny))
                    {
                        Texture2D srcForBg = generatedTexture;
                        Find.WindowStack.Add(new Dialog_RemoveBackground(srcForBg, (result) =>
                        {
                            if (result == null) return;
                            if (bgRemovalBackup == null) bgRemovalBackup = srcForBg;
                            generatedTexture = result;
                        }));
                    }
                }
                else
                {
                    if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, halfW, 26), "RAV_BgRemoval_Undo".Translate(), false, true, GameFont.Tiny))
                    {
                        Texture2D processed = generatedTexture;
                        generatedTexture = bgRemovalBackup;
                        bgRemovalBackup = null;
                        if (processed != null) UnityEngine.Object.Destroy(processed);
                    }
                }
                if (RAVTheme.ButtonText(new Rect(rect.x + 10 + halfW + 4f, y, halfW, 26), "RAV_TagExtract_Btn".Translate(), false, true, GameFont.Tiny))
                {
                    ExtractTagsFrom(generatedTexture);
                }
                y += 30;
            }
            else if (referenceTexture != null && !isGenerating)
            {
                if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, sw, 26), "RAV_TagExtract_Btn".Translate(), false, true, GameFont.Tiny))
                {
                    ExtractTagsFrom(referenceTexture);
                }
                y += 30;
            }

            int provIdx = RimAiVinciMod.settings.providerIndex;
            bool isLocal = ApiProviders.IsLocalProvider(provIdx);
            string provName = ApiProviders.TranslationKeys[provIdx].Translate();

            float settingsBtnW = 78f;
            Rect provBtnRect = new Rect(rect.x + 10, y, sw - settingsBtnW - 4f, 24);
            Rect apiSetBtnRect = new Rect(provBtnRect.xMax + 4f, y, settingsBtnW, 24);

            if (RAVTheme.ButtonText(provBtnRect, "RAV_ArtCreator_Provider".Translate() + " " + provName + " ▾", false, true, GameFont.Tiny))
            {
                List<FloatMenuOption> provOpts = new List<FloatMenuOption>();
                for (int i = 0; i < ApiProviders.Count; i++)
                {
                    int idx = i;
                    provOpts.Add(new FloatMenuOption(ApiProviders.TranslationKeys[idx].Translate(), () =>
                    {
                        int prev = RimAiVinciMod.settings.providerIndex;
                        RimAiVinciMod.settings.providerIndex = idx;
                        if (prev != idx)
                        {
                            ApiProviders.ApplyProviderDefaults(idx);
                            RimAiVinciMod.settings.Write();
                        }
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(provOpts));
            }
            if (RAVTheme.ButtonText(apiSetBtnRect, "RAV_ArtCreator_OpenSettings".Translate(), false, true, GameFont.Tiny))
            {
                var mod = LoadedModManager.GetMod<RimAiVinciMod>();
                if (mod != null) Find.WindowStack.Add(new Dialog_ModSettings(mod));
            }
            y += 28;

            string currentModel = currentMode == GenerationMode.ImageToImage ? RimAiVinciMod.settings.modelNameI2I : RimAiVinciMod.settings.modelName;
            string modelLabel = isLocal ? "RAV_Label_ModelFile".Translate() : "RAV_Label_ModelName".Translate();
            if (provIdx == ApiProviders.ComfyUI && RimAiVinciMod.settings.comfyWorkflowMode == 1) modelLabel = "RAV_Label_ComfyUNET".Translate();
            string modelDisplay = currentModel;
            if (string.IsNullOrEmpty(modelDisplay)) modelDisplay = isLocal ? "(Default)" : "Flux";
            if (modelDisplay.Length > 26) modelDisplay = modelDisplay.Substring(0, 24) + "..";
            RAVTheme.Label(new Rect(rect.x + 10, y, sw, 18), modelLabel + " " + modelDisplay, GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            y += 20;

            if (currentMode == GenerationMode.ImageToImage && !isGenerating)
            {
                if (referenceTexture != null)
                {
                    if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, rect.width - 20, 26), "RAV_ArtCreator_ResetReference".Translate(), false, true, GameFont.Tiny))
                    {
                        if (referenceTexture != null) { UnityEngine.Object.Destroy(referenceTexture); referenceTexture = null; }
                        referenceFromInGameSprite = false;
                        if (generatedTexture != null) { UnityEngine.Object.Destroy(generatedTexture); generatedTexture = null; }
                        SoundDefOf.Click.PlayOneShotOnCamera();
                    }
                }
                else
                {
                    if (RAVTheme.ButtonFilled(new Rect(rect.x + 10, y, rect.width - 20, 26), "RAV_ArtCreator_SetReference".Translate(), RAVTheme.Accent, RAVTheme.Mat, GameFont.Tiny))
                    {
                        CaptureInGameReference();
                        generatedTexture = null;
                        SoundDefOf.Click.PlayOneShotOnCamera();
                    }
                }
                y += 30;

                if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, rect.width - 20, 26), "RAV_ArtCreator_PastePath".Translate(), false, true, GameFont.Tiny)) { PasteFromClipboard(); generatedTexture = null; }
                y += 30;

                if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, (rect.width - 25) / 2, 26), "RAV_Btn_OpenFolder".Translate(), false, true, GameFont.Tiny)) Application.OpenURL(ArtFileSystem.GetImportDir());
                if (RAVTheme.ButtonText(new Rect(rect.x + 15 + (rect.width - 25) / 2, y, (rect.width - 25) / 2, 26), "RAV_ArtCreator_PickFile".Translate(), false, true, GameFont.Tiny)) OpenImportFloatMenu();
                y += 30;

                if (IsStateEditMode)
                {
                    RAVTheme.Label(new Rect(rect.x + 10, y, sw, 18), "RAV_State_EditStrength".Translate(EffectiveI2iStrength.ToString("P0")), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                    y += 22;
                }
                else
                {
                    RAVTheme.Label(new Rect(rect.x + 10, y, sw, 18), "RAV_Label_Strength".Translate(RimAiVinciMod.settings.i2iStrength.ToString("P0")), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.MiddleLeft);
                    y += 20;
                    RimAiVinciMod.settings.i2iStrength = Widgets.HorizontalSlider(new Rect(rect.x + 10, y, sw, 18), RimAiVinciMod.settings.i2iStrength, 0.1f, 1.0f);
                    y += 22;
                }
            }

            var store = Find.World?.GetComponent<ArtDataStore>();
            int portraitCount = store != null ? store.GetArtForPawn(targetPawn).Count : 0;
            RAVTheme.Label(new Rect(rect.x + 10, y, sw, 22), "RAV_ArtCreator_PortraitCount".Translate(portraitCount), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleLeft);
            y += 26;

            if (!IsDeadPawn && targetPawn != null)
            {
                float halfW = (sw - 4f) / 2f;
                Rect threeViewRect = new Rect(rect.x + 10, y, halfW, 26f);
                Rect currentViewRect = new Rect(rect.x + 10 + halfW + 4f, y, halfW, 26f);
                if (RAVTheme.ButtonText(threeViewRect, "RAV_Export_ThreeView".Translate(), false, true, GameFont.Tiny)) ExportThreeViews();
                TooltipHandler.TipRegion(threeViewRect, "RAV_Export_ThreeViewTip".Translate());
                if (RAVTheme.ButtonText(currentViewRect, "RAV_Export_CurrentView".Translate(), false, true, GameFont.Tiny)) ExportCurrentView();
                TooltipHandler.TipRegion(currentViewRect, "RAV_Export_CurrentViewTip".Translate());
                y += 30f;

                if (RAVTheme.ButtonText(new Rect(rect.x + 10, y, sw, 24f), "RAV_Export_OpenFolder".Translate(), false, true, GameFont.Tiny))
                    Application.OpenURL(ArtFileSystem.GetExportDir());
            }
        }

        private void DrawRightPanel(Rect rect)
        {
            RAVTheme.Card(rect, false, false);
            Rect viewOuter = rect.ContractedBy(8f);
            Rect viewRect = new Rect(0, 0, viewOuter.width - 16, 1770f);
            Widgets.BeginScrollView(viewOuter, ref scrollPosRight, viewRect);

            Color oldColor = GUI.color;
            GUI.color = RAVTheme.Ink;

            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            if (targetState != null)
            {
                GUI.color = RAVTheme.Accent;
                listing.Label("<b>" + "RAV_State_ModeHint".Translate(PortraitStateHelper.GetStateLabelKey(targetState.Value).Translate()) + "</b>");
                GUI.color = RAVTheme.TextMuted;
                listing.Label("RAV_State_EditHint".Translate());
                if (referenceTexture == null)
                {
                    GUI.color = RAVTheme.Danger;
                    listing.Label("RAV_State_NoBaseHint".Translate());
                }
                GUI.color = RAVTheme.Ink;
                listing.GapLine();
            }

            if (!IsStateEditMode)
            {
            listing.Label("<b>" + "RAV_ArtCreator_PresetStyles".Translate() + "</b>");
            DrawStyleRadioPair(listing, "RAV_Style_Standard".Translate(), ArtStyle.Standard, "RAV_Style_Realistic".Translate(), ArtStyle.Realistic);
            DrawStyleRadioPair(listing, "RAV_Style_Miyazaki".Translate(), ArtStyle.Miyazaki, "RAV_Style_Chibi".Translate(), ArtStyle.Chibi);
            DrawStyleRadioPair(listing, "RAV_Style_Storyteller".Translate(), ArtStyle.Storyteller, "RAV_Style_EasternInk".Translate(), ArtStyle.EasternInk);
            DrawStyleRadioPair(listing, "RAV_Style_DarkGothic".Translate(), ArtStyle.DarkGothic, "<b>" + "RAV_Style_Custom".Translate() + "</b>", ArtStyle.Custom);

            Rect bustRow = listing.GetRect(26f);
            if (RAVTheme.RadioLabeled(bustRow, "<b>" + "RAV_Style_Bust".Translate() + "</b>", options.style == ArtStyle.BustPortrait))
                options.style = ArtStyle.BustPortrait;
            TooltipHandler.TipRegion(bustRow, GetStyleTooltipKey(ArtStyle.BustPortrait).Translate());

            if (currentMode == GenerationMode.ImageToImage)
            {
                Rect csRow = listing.GetRect(26f);
                if (RAVTheme.RadioLabeled(csRow, "<b>" + "RAV_Style_CharacterSheet".Translate() + "</b>", options.style == ArtStyle.CharacterSheet))
                    options.style = ArtStyle.CharacterSheet;
                TooltipHandler.TipRegion(csRow, GetStyleTooltipKey(ArtStyle.CharacterSheet).Translate());
            }
            listing.GapLine();

            string constraintLabel = options.style == ArtStyle.Custom
                ? "<b>" + "RAV_ArtCreator_ConstraintCustom".Translate() + "</b>"
                : "<b>" + "RAV_ArtCreator_Constraint".Translate() + "</b>";
            listing.Label(constraintLabel);
            RAVTheme.CheckboxLabeled(listing.GetRect(24f), "RAV_Constraint_FullBody".Translate(), ref options.forceFullBody);
            RAVTheme.CheckboxLabeled(listing.GetRect(24f), "RAV_Constraint_CinematicLighting".Translate(), ref options.useCinematicLighting);
            listing.GapLine();

            Rect infoHeaderRow = listing.GetRect(24f);
            Widgets.Label(new Rect(infoHeaderRow.x, infoHeaderRow.y, infoHeaderRow.width - 136f, 24f), "<b>" + "RAV_ArtCreator_InfoRead".Translate() + "</b>");
            if (RAVTheme.ButtonText(new Rect(infoHeaderRow.xMax - 130f, infoHeaderRow.y, 62f, 22f), "RAV_ArtCreator_SelectAll".Translate(), false, true, GameFont.Tiny))
            {
                options.readRace = true; options.readAge = true; options.readHealth = true;
                options.readApparel = true; options.readQuality = true; options.readTraits = true;
                options.readSkinColor = true; options.readEyeColor = true; options.readHairStyle = true;
                options.readHairColor = true; options.readGender = true; options.readBodyType = true;
                options.readWeapon = true; options.readBackground = true;
                if (RimTalkPersonaReader.IsRimTalkInstalled) options.readRimTalkPersona = true;
            }
            if (RAVTheme.ButtonText(new Rect(infoHeaderRow.xMax - 64f, infoHeaderRow.y, 62f, 22f), "RAV_ArtCreator_SelectNone".Translate(), false, true, GameFont.Tiny))
            {
                options.readRace = false; options.readAge = false; options.readHealth = false;
                options.readApparel = false; options.readQuality = false; options.readTraits = false;
                options.readSkinColor = false; options.readEyeColor = false; options.readHairStyle = false;
                options.readHairColor = false; options.readGender = false; options.readBodyType = false;
                options.readWeapon = false; options.readBackground = false;
                options.readRimTalkPersona = false;
            }
            // 角色外观与服装覆盖入口
            {
                string overridePawnName = targetPawn != null
                    ? (targetPawn.Name != null ? targetPawn.Name.ToStringShort : (targetPawn.def != null ? targetPawn.def.label : ""))
                    : "";
                Rect overrideRow = listing.GetRect(24f);
                GUI.color = RAVTheme.TextMuted;
                Widgets.Label(new Rect(overrideRow.x, overrideRow.y, overrideRow.width - 110f, 24f), "RAV_Override_PawnRow".Translate(overridePawnName));
                GUI.color = RAVTheme.Ink;
                if (RAVTheme.ButtonText(new Rect(overrideRow.xMax - 100f, overrideRow.y, 100f, 22f), "RAV_Override_EditBtn".Translate(), false, true, GameFont.Tiny))
                    Find.WindowStack.Add(new Window_PromptOverrideEditor(targetPawn));
            }
            Rect row1 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row1.x, row1.y, row1.width / 2, 24), "RAV_Read_Race".Translate(), ref options.readRace);
            RAVTheme.CheckboxLabeled(new Rect(row1.x + row1.width / 2, row1.y, row1.width / 2, 24), "RAV_Read_Gender".Translate(), ref options.readGender);
            if (options.readRace && targetPawn.def != null && targetPawn.def.defName != "Human")
            {
                bool hasCustom = CustomRacePromptStore.HasCustom(targetPawn);
                bool hasBuiltIn = RaceDescriptionMapper.HasBuiltIn(targetPawn);
                if (hasCustom || hasBuiltIn)
                {
                    Rect detRow = listing.GetRect(24);
                    string statusKey = hasCustom ? "RAV_RaceEditor_StatusCustom" : "RAV_Read_Detected";
                    GUI.color = hasCustom ? RAVTheme.Positive : RAVTheme.TextMuted;
                    Widgets.Label(new Rect(detRow.x + 8, detRow.y, detRow.width - 110, 24), "    " + statusKey.Translate(targetPawn.def.label));
                    GUI.color = RAVTheme.Ink;
                    if (RAVTheme.ButtonText(new Rect(detRow.xMax - 100, detRow.y, 100, 22), "RAV_RaceEditor_EditBtn".Translate(), false, true, GameFont.Tiny))
                        Find.WindowStack.Add(new Window_RacePromptEditor(targetPawn.def));
                }
                else if (currentMode == GenerationMode.TextToImage)
                {
                    // 方案D：mod种族无描述时建议图生图（游戏立绘是最准的种族参照）
                    GUI.color = RAVTheme.Accent;
                    listing.Label("    " + "RAV_Race_I2ISuggest".Translate(targetPawn.def.label));
                    GUI.color = RAVTheme.Ink;
                }
            }

            Rect row2 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row2.x, row2.y, row2.width / 2, 24), "RAV_Read_Age".Translate(), ref options.readAge);
            RAVTheme.CheckboxLabeled(new Rect(row2.x + row2.width / 2, row2.y, row2.width / 2, 24), "RAV_Read_Body".Translate(), ref options.readBodyType);

            Rect row3 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row3.x, row3.y, row3.width / 2, 24), "RAV_Read_Skin".Translate(), ref options.readSkinColor);
            RAVTheme.CheckboxLabeled(new Rect(row3.x + row3.width / 2, row3.y, row3.width / 2, 24), "RAV_Read_Eye".Translate(), ref options.readEyeColor);

            Rect row4 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row4.x, row4.y, row4.width / 2, 24), "RAV_Read_HairStyle".Translate(), ref options.readHairStyle);
            RAVTheme.CheckboxLabeled(new Rect(row4.x + row4.width / 2, row4.y, row4.width / 2, 24), "RAV_Read_HairColor".Translate(), ref options.readHairColor);

            Rect row5 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row5.x, row5.y, row5.width / 2, 24), "RAV_Read_Apparel".Translate(), ref options.readApparel);
            RAVTheme.CheckboxLabeled(new Rect(row5.x + row5.width / 2, row5.y, row5.width / 2, 24), "RAV_Read_Weapon".Translate(), ref options.readWeapon);

            Rect row6 = listing.GetRect(24);
            if (options.readApparel) RAVTheme.CheckboxLabeled(new Rect(row6.x, row6.y, row6.width / 2, 24), "RAV_Read_Quality".Translate(), ref options.readQuality);
            RAVTheme.CheckboxLabeled(new Rect(row6.x + row6.width / 2, row6.y, row6.width / 2, 24), "RAV_Read_Health".Translate(), ref options.readHealth);

            Rect row7 = listing.GetRect(24);
            RAVTheme.CheckboxLabeled(new Rect(row7.x, row7.y, row7.width / 2, 24), "RAV_Read_Traits".Translate(), ref options.readTraits);
            RAVTheme.CheckboxLabeled(new Rect(row7.x + row7.width / 2, row7.y, row7.width / 2, 24), "RAV_Read_Background".Translate(), ref options.readBackground);

            listing.Gap(5);
            Rect row8 = listing.GetRect(24);
            if (RimTalkPersonaReader.IsRimTalkInstalled)
            {
                RAVTheme.CheckboxLabeled(new Rect(row8.x, row8.y, row8.width / 2, 24), "RAV_Read_RimTalkPersona".Translate(), ref options.readRimTalkPersona);
            }
            if (options.readRimTalkPersona && RimTalkPersonaReader.IsRimTalkInstalled)
            {
                string persona = RimTalkPersonaReader.GetPersonaText(targetPawn);
                if (!string.IsNullOrEmpty(persona))
                {
                    string snippet = persona.Length > 42 ? persona.Substring(0, 42) + "..." : persona;
                    GUI.color = RAVTheme.TextMuted;
                    listing.Label("    " + "RAV_Read_PersonaPreview".Translate(snippet));
                    GUI.color = RAVTheme.Ink;
                }
            }

            listing.GapLine();
            } // end !IsStateEditMode

            if (IsStateEditMode) { listing.Label("<b>" + "RAV_State_ExpressionLabel".Translate() + "</b>"); }
            else if (options.style == ArtStyle.Custom) { GUI.color = RAVTheme.Accent; listing.Label("<b>" + "RAV_ArtCreator_MasterPrompt".Translate() + "</b>"); GUI.color = RAVTheme.Ink; }
            else if (options.style == ArtStyle.CharacterSheet) { GUI.color = RAVTheme.TextMuted; listing.Label("<b>" + "RAV_ArtCreator_ExtraDetailCS".Translate() + "</b>"); GUI.color = RAVTheme.Ink; }
            else { listing.Label("<b>" + "RAV_ArtCreator_ExtraDetail".Translate() + "</b>"); }

            options.extraPrompt = RAVTheme.PaperTextArea(listing.GetRect(80), options.extraPrompt, false, GameFont.Small);

            listing.Gap(5);
            listing.Label("<b>" + "RAV_ArtCreator_NegativePrompt".Translate() + "</b>");
            if (options.negativePrompt == null) options.negativePrompt = "";
            options.negativePrompt = RAVTheme.PaperTextArea(listing.GetRect(60), options.negativePrompt, false, GameFont.Small);

            listing.Gap(6);
            Rect seedHeadRow = listing.GetRect(24f);
            RAVTheme.CheckboxLabeled(new Rect(seedHeadRow.x, seedHeadRow.y, 200f, 24f), "RAV_Seed_Lock".Translate(), ref lockSeed);
            if (lockSeed && string.IsNullOrWhiteSpace(seedInput))
                seedInput = UnityEngine.Random.Range(1, 99999998).ToString();
            Rect seedRow = listing.GetRect(28f);
            float seedBtnW = 88f;
            seedInput = RAVTheme.PaperTextField(new Rect(seedRow.x, seedRow.y, seedRow.width - seedBtnW - 6f, 28f), seedInput);
            if (RAVTheme.ButtonText(new Rect(seedRow.xMax - seedBtnW, seedRow.y + 2f, seedBtnW, 24f), "RAV_Seed_Random".Translate(), false, true, GameFont.Tiny))
            {
                seedInput = UnityEngine.Random.Range(1, 99999998).ToString();
                lockSeed = true;
            }
            GUI.color = RAVTheme.TextMuted;
            listing.Label("    " + "RAV_Seed_Hint".Translate());
            if (lastUsedSeed > 0) listing.Label("    " + "RAV_Seed_LastUsed".Translate(lastUsedSeed));
            GUI.color = oldColor;

            listing.Gap(5);
            options.isImg2ImgMode = (currentMode == GenerationMode.ImageToImage);
            // 预览同步使用当前供应商的语法模式
            options.naturalLanguageMode = PromptSyntaxHelper.NeedsNaturalLanguage(RimAiVinciMod.settings.providerIndex, false);
            string preview = BuildFinalPrompt();

            Rect promptHeaderRow = listing.GetRect(24f);
            Widgets.Label(new Rect(promptHeaderRow.x, promptHeaderRow.y, promptHeaderRow.width - 110f, 24f), "<b>" + "RAV_ArtCreator_FinalPrompt".Translate() + "</b>");
            if (RAVTheme.ButtonText(new Rect(promptHeaderRow.xMax - 105f, promptHeaderRow.y, 105f, 22f), "RAV_ArtCreator_CopyPrompt".Translate(), false, true, GameFont.Tiny))
            {
                GUIUtility.systemCopyBuffer = preview ?? "";
                Messages.Message("RAV_ArtCreator_CopiedPrompt".Translate(), MessageTypeDefOf.TaskCompletion, false);
            }

            RAVTheme.PaperTextArea(listing.GetRect(130), preview, true, GameFont.Small);

            listing.End();
            GUI.color = oldColor;
            Widgets.EndScrollView();
        }

        private void DrawStyleRadioPair(Listing_Standard listing, string labelLeft, ArtStyle styleLeft, string labelRight, ArtStyle styleRight)
        {
            Rect row = listing.GetRect(26f);
            float colW = (row.width - 14f) / 2f;
            Rect leftRect = new Rect(row.x, row.y, colW, 24f);
            Rect rightRect = new Rect(row.x + colW + 14f, row.y, colW, 24f);
            if (RAVTheme.RadioLabeled(leftRect, labelLeft, options.style == styleLeft)) options.style = styleLeft;
            TooltipHandler.TipRegion(leftRect, GetStyleTooltipKey(styleLeft).Translate());
            if (RAVTheme.RadioLabeled(rightRect, labelRight, options.style == styleRight)) options.style = styleRight;
            TooltipHandler.TipRegion(rightRect, GetStyleTooltipKey(styleRight).Translate());
        }

        private static string GetStyleTooltipKey(ArtStyle style)
        {
            switch (style)
            {
                case ArtStyle.Standard: return "RAV_StyleTip_Standard";
                case ArtStyle.Realistic: return "RAV_StyleTip_Realistic";
                case ArtStyle.Miyazaki: return "RAV_StyleTip_Miyazaki";
                case ArtStyle.Chibi: return "RAV_StyleTip_Chibi";
                case ArtStyle.Storyteller: return "RAV_StyleTip_Storyteller";
                case ArtStyle.EasternInk: return "RAV_StyleTip_EasternInk";
                case ArtStyle.DarkGothic: return "RAV_StyleTip_DarkGothic";
                case ArtStyle.CharacterSheet: return "RAV_StyleTip_CharacterSheet";
                case ArtStyle.Custom: return "RAV_StyleTip_Custom";
                case ArtStyle.BustPortrait: return "RAV_StyleTip_Bust";
                default: return "RAV_StyleTip_Standard";
            }
        }

        private bool CaptureInGameReference()
        {
            if (IsDeadPawn)
            {
                Texture2D memorial = LoadMemorialTexture();
                if (memorial != null)
                {
                    SetReferenceImage(PadToSquare1024(memorial));
                    return true;
                }
                Messages.Message("RAV_Gallery_FileLost".Translate(), MessageTypeDefOf.RejectInput);
                return false;
            }

            RenderTexture rt = PortraitsCache.Get(targetPawn, new Vector2(512, 512), currentRotation);
            Texture2D rawTex = AdjustRenderTextureToTexture2D(rt);
            Texture2D refTex = rawTex;
            // 半身肖像：先把全身立绘裁成头肩到上胸，再作为参考图送给图生图模型
            if (options.style == ArtStyle.BustPortrait && !IsStateEditMode)
            {
                Texture2D bustTex = CropBustFromSprite(rawTex);
                if (bustTex != null) refTex = bustTex;
            }
            SetReferenceImage(PadToSquare1024(refTex), true);
            if (refTex != rawTex) UnityEngine.Object.Destroy(refTex);
            UnityEngine.Object.Destroy(rawTex);
            return referenceTexture != null;
        }

        /// <summary>
        /// 把透明底游戏全身立绘裁成头肩到上胸的半身方图，供半身肖像图生图使用。
        /// 包围盒已接近方图/横向时返回 null，不重复裁切。
        /// </summary>
        private Texture2D CropBustFromSprite(Texture2D src)
        {
            if (src == null) return null;
            int w = src.width;
            int h = src.height;
            Color[] px = src.GetPixels();
            int minX = w, maxX = -1, minY = h, maxY = -1;
            int opaque = 0;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (px[row + x].a <= 0.03f) continue;
                    opaque++;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            // 无透明背景或无明显角色包围盒时不裁切
            if (maxX < 0 || opaque > w * h * 0.98f) return null;

            int bodyW = maxX - minX + 1;
            int bodyH = maxY - minY + 1;
            if (bodyH < bodyW * 1.15f) return null;

            // 水平中心取头肩段（包围盒顶部向下 35%）的 alpha 中心，避免尾巴、武器带偏
            int bandBottom = Mathf.Max(minY, maxY - Mathf.RoundToInt(bodyH * 0.35f));
            int headMinX = w, headMaxX = -1;
            for (int y = bandBottom; y <= maxY; y++)
            {
                int row = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    if (px[row + x].a <= 0.03f) continue;
                    if (x < headMinX) headMinX = x;
                    if (x > headMaxX) headMaxX = x;
                }
            }
            int centerX = headMaxX >= headMinX ? (headMinX + headMaxX) / 2 : (minX + maxX) / 2;

            int cropH = Mathf.Max(1, Mathf.RoundToInt(bodyH * 0.55f));
            int side = Mathf.RoundToInt(Mathf.Max(cropH * 1.15f, Mathf.Min(bodyW * 1.12f, cropH * 1.4f)));
            if (side < 2) return null;

            // 头顶上方留一点边距，防止头饰、角被切掉
            int topY = maxY + Mathf.RoundToInt(side * 0.06f);
            int x0 = centerX - side / 2;
            int y0 = topY - side + 1;

            Color[] dst = new Color[side * side];
            for (int dy = 0; dy < side; dy++)
            {
                int sy = y0 + dy;
                for (int dx = 0; dx < side; dx++)
                {
                    int sx = x0 + dx;
                    if (sx >= 0 && sx < w && sy >= 0 && sy < h)
                        dst[dy * side + dx] = px[sy * w + sx];
                    else
                        dst[dy * side + dx] = new Color(0f, 0f, 0f, 0f);
                }
            }
            Texture2D result = new Texture2D(side, side, TextureFormat.ARGB32, false);
            result.SetPixels(dst);
            result.Apply();
            return result;
        }

        private void DrawBottomButtons(Rect inRect, float btnX)
        {
            RAVTheme.Fill(new Rect(0f, inRect.height - 52f, inRect.width, 52f), RAVTheme.Page);
            RAVTheme.Fill(new Rect(0f, inRect.height - 52f, inRect.width, 1f), RAVTheme.LineStrong);

            float btnHeight = 40f;
            float bottomY = inRect.height - 50f;
            float totalBtnWidth = inRect.width - btnX;
            float gap = 6f;
            float btnWidth = (totalBtnWidth - gap * 2) / 3f;

            Rect btnFree = new Rect(btnX, bottomY, btnWidth, btnHeight);
            Rect btnP2 = new Rect(btnX + btnWidth + gap, bottomY, btnWidth, btnHeight);
            Rect btnPro = new Rect(btnX + (btnWidth + gap) * 2, bottomY, btnWidth, btnHeight);

            if (isGenerating)
            {
                RAVTheme.Label(btnFree, "RAV_ArtCreator_Generating".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                RAVTheme.Label(btnP2, "RAV_ArtCreator_Generating".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
                RAVTheme.Label(btnPro, "RAV_ArtCreator_Generating".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
            }
            else
            {
                if (currentMode == GenerationMode.ImageToImage && !PollinationsClient.HasUserKey)
                {
                    RAVTheme.ButtonFilled(btnFree, "RAV_ArtCreator_FreeNoImg2Img".Translate(), RAVTheme.Positive, RAVTheme.Mat, GameFont.Tiny, false);
                }
                else if (PollinationsClient.HasUserKey)
                {
                    if (RAVTheme.ButtonFilled(btnFree, "RAV_ArtCreator_PollinationsKey".Translate(), RAVTheme.Positive, RAVTheme.Mat, GameFont.Tiny)) StartGeneration(true, false);
                }
                else
                {
                    int cooldown; bool isCoolingDown = PollinationsClient.IsCoolingDown(out cooldown);
                    if (isCoolingDown)
                    {
                        RAVTheme.ButtonText(btnFree, "RAV_ArtCreator_Cooldown".Translate(cooldown), false, false, GameFont.Tiny);
                    }
                    else if (RAVTheme.ButtonFilled(btnFree, "RAV_ArtCreator_FreeTrial".Translate(), RAVTheme.Positive, RAVTheme.Mat, GameFont.Tiny))
                    {
                        StartGeneration(true, false);
                    }
                }

                if (!Player2Client.IsAvailable)
                {
                    RAVTheme.ButtonText(btnP2, "RAV_Player2_BtnOffline".Translate(), false, false, GameFont.Tiny);
                }
                else
                {
                    string p2ModeLabel = currentMode == GenerationMode.ImageToImage
                        ? "RAV_Player2_BtnImg2Img".Translate()
                        : "RAV_Player2_BtnTxt2Img".Translate();
                    if (RAVTheme.ButtonFilled(btnP2, p2ModeLabel, RAVTheme.InkSoft, RAVTheme.Mat, GameFont.Tiny)) StartGeneration(false, true);
                }

                int provIdx = RimAiVinciMod.settings.providerIndex;
                string provLabel = ApiProviders.IsLocalProvider(provIdx) ? "RAV_Provider_Local".Translate() : "RAV_ArtCreator_ProGen".Translate();
                string currentModel = currentMode == GenerationMode.ImageToImage ? RimAiVinciMod.settings.modelNameI2I : RimAiVinciMod.settings.modelName;
                if (string.IsNullOrEmpty(currentModel)) currentModel = ApiProviders.IsLocalProvider(provIdx) ? "Local" : "Flux";
                if (currentModel.Length > 18) currentModel = currentModel.Substring(0, 16) + "..";
                if (RAVTheme.ButtonFilled(btnPro, provLabel + "\n(" + currentModel + ")", RAVTheme.Accent, RAVTheme.Mat, GameFont.Tiny)) StartGeneration(false, false);
            }

            bool canSave = generatedTexture != null || (currentMode == GenerationMode.ImageToImage && referenceTexture != null);
            if (canSave && !isGenerating)
            {
                Rect btnSave = new Rect(btnX - btnWidth - gap, bottomY, btnWidth, btnHeight);
                if (hasSavedCurrent) RAVTheme.ButtonFilled(btnSave, "RAV_ArtCreator_Saved".Translate(), RAVTheme.Positive, RAVTheme.Mat, GameFont.Tiny);
                else if (RAVTheme.ButtonFilled(btnSave, "RAV_ArtCreator_SaveToAlbum".Translate(), RAVTheme.Accent, RAVTheme.Mat, GameFont.Tiny)) SaveCurrentArt();
            }
        }

        private void OpenImportFloatMenu()
        {
            var files = ArtFileSystem.GetImportFiles();
            List<FloatMenuOption> opts = new List<FloatMenuOption>();
            if (files.Count == 0)
                opts.Add(new FloatMenuOption("RAV_ArtCreator_ImportEmpty".Translate(), null));
            else
            {
                foreach (var f in files)
                {
                    string path = f.FullName;
                    opts.Add(new FloatMenuOption(f.Name, () =>
                    {
                        Texture2D tex = ArtFileSystem.LoadTextureFromDisk(path);
                        if (tex != null) SetReferenceImage(tex);
                    }));
                }
            }
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        private void PasteFromClipboard()
        {
            string path = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(path))
            {
                Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_ClipboardEmpty".Translate()));
                return;
            }
            path = path.Trim().Trim('"');
            Texture2D loaded = ArtFileSystem.LoadTextureFromDisk(path);
            if (loaded != null)
            {
                SetReferenceImage(loaded);
                Messages.Message("RAV_ArtCreator_LoadSuccess".Translate(), MessageTypeDefOf.TaskCompletion);
            }
            else
                Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_LoadFail".Translate(path)));
        }

        private void ExtractTagsFrom(Texture2D source)
        {
            if (isExtractingTags) return;
            if (RimAiVinciMod.settings == null || string.IsNullOrWhiteSpace(RimAiVinciMod.settings.tagExtractorModel))
            {
                Messages.Message("RAV_TagExtract_NoModel".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            if (source == null)
            {
                Messages.Message("RAV_TagExtract_NoImage".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }
            isExtractingTags = true;
            Messages.Message("RAV_TagExtract_Running".Translate(), MessageTypeDefOf.NeutralEvent, false);
            TagExtractor.ExtractTagsFromTexture(source, (res) =>
            {
                isExtractingTags = false;
                if (res == null)
                {
                    Messages.Message("RAV_TagExtract_Failed".Translate(""), MessageTypeDefOf.RejectInput);
                    return;
                }
                if (!res.success)
                {
                    if (res.errorType == "NoModel") Messages.Message("RAV_TagExtract_NoModel".Translate(), MessageTypeDefOf.RejectInput);
                    else if (res.errorType == "Http405") Messages.Message("RAV_Error_Http405".Translate(), MessageTypeDefOf.RejectInput);
                    else if (res.errorType == "Parse") Messages.Message("RAV_TagExtract_ParseFail".Translate(), MessageTypeDefOf.RejectInput);
                    else Messages.Message("RAV_TagExtract_Failed".Translate(res.errorDetail ?? ""), MessageTypeDefOf.RejectInput);
                    return;
                }
                if (!string.IsNullOrEmpty(res.positive)) options.extraPrompt = res.positive;
                if (!string.IsNullOrEmpty(res.negative)) options.negativePrompt = res.negative;
                Messages.Message("RAV_TagExtract_Done".Translate(), MessageTypeDefOf.TaskCompletion);
            });
        }

        private void StartGeneration(bool free, bool player2 = false)
        {
            if (generatedTexture != null) { UnityEngine.Object.Destroy(generatedTexture); generatedTexture = null; }
            isGenerating = true;
            hasSavedCurrent = false;
            options.isImg2ImgMode = (currentMode == GenerationMode.ImageToImage);

            // 未识别种族引导：勾选了种族读取但无任何描述时，一次性询问
            if (!IsStateEditMode && options.readRace && targetPawn != null && targetPawn.def != null &&
                targetPawn.def.defName != "Human" && !RaceDescriptionMapper.HasDescription(targetPawn))
            {
                if (!askedMissingRaceThisSession)
                {
                    askedMissingRaceThisSession = true;
                    isGenerating = false;
                    Dialog_MessageBox dlg = new Dialog_MessageBox(
                        "RAV_RaceMissing_Desc".Translate(targetPawn.def.label),
                        "RAV_RaceMissing_Ignore".Translate(), // A: 继续生成
                        () => { StartGenerationCore(free, player2); },
                        "RAV_RaceMissing_Add".Translate(),     // B: 打开编辑器
                        () => { Find.WindowStack.Add(new Window_RacePromptEditor(targetPawn.def)); });
                    Find.WindowStack.Add(dlg);
                    return;
                }
            }

            StartGenerationCore(free, player2);
        }

        private bool askedMissingRaceThisSession = false;

        private void StartGenerationCore(bool free, bool player2)
        {
            isGenerating = true;

            // 图生图模式下若玩家尚未手动设置底图，自动抓取当前角度的游戏立绘作为 1024x1024 底图
            if (currentMode == GenerationMode.ImageToImage && referenceTexture == null)
            {
                if (!CaptureInGameReference())
                {
                    isGenerating = false;
                    return;
                }
            }

            // 按渠道适配提示词语法模式 + 设置种族负面词上下文
            int providerIdx = RimAiVinciMod.settings.providerIndex;
            CaptureGenerationMeta(free, player2, providerIdx);
            options.naturalLanguageMode = PromptSyntaxHelper.NeedsNaturalLanguage(providerIdx, player2);
            PromptContext.Begin(targetPawn, options.negativePrompt, options.style == ArtStyle.CharacterSheet && !IsStateEditMode, options.style == ArtStyle.BustPortrait && !IsStateEditMode);

            string finalPrompt = BuildFinalPrompt();

            int genSeed = 0;
            if (lockSeed && int.TryParse((seedInput ?? "").Trim(), out int parsedSeed) && parsedSeed > 0)
            {
                genSeed = parsedSeed;
            }
            else
            {
                genSeed = UnityEngine.Random.Range(1, 99999998);
                if (lockSeed) seedInput = genSeed.ToString();
            }
            lastUsedSeed = genSeed;

            if (free)
            {
                if (currentMode == GenerationMode.ImageToImage && PollinationsClient.HasUserKey)
                {
                    if (referenceTexture == null) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedReference".Translate())); isGenerating = false; return; }
                    SiliconClient.GenerateImageToImageAsync(finalPrompt, referenceTexture, EffectiveI2iStrength, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                }
                else
                {
                    PollinationsClient.GenerateFreeImageAsync(finalPrompt, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                }
            }
            else if (player2)
            {
                if (!Player2Client.IsAvailable)
                {
                    Find.WindowStack.Add(new Dialog_MessageBox("RAV_Player2_NoApp".Translate()));
                    isGenerating = false;
                    return;
                }
                if (currentMode == GenerationMode.ImageToImage)
                {
                    if (referenceTexture == null) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedReference".Translate())); isGenerating = false; return; }
                    Player2Client.EditImageAsync(finalPrompt, referenceTexture, (tex) => { generatedTexture = tex; isGenerating = false; });
                }
                else
                {
                    Player2Client.GenerateImageAsync(finalPrompt, (tex) => { generatedTexture = tex; isGenerating = false; });
                }
            }
            else
            {
                int provIdx = RimAiVinciMod.settings.providerIndex;

                if (provIdx == ApiProviders.ComfyUI)
                {
                    if (currentMode == GenerationMode.ImageToImage)
                    {
                        if (referenceTexture == null) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedReference".Translate())); isGenerating = false; return; }
                        ComfyUIClient.GenerateImageToImageAsync(finalPrompt, referenceTexture, EffectiveI2iStrength, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                    else
                    {
                        ComfyUIClient.GenerateImageAsync(finalPrompt, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                }
                else if (provIdx == ApiProviders.SDWebUI)
                {
                    if (currentMode == GenerationMode.ImageToImage)
                    {
                        if (referenceTexture == null) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedReference".Translate())); isGenerating = false; return; }
                        SDWebUIClient.GenerateImageToImageAsync(finalPrompt, referenceTexture, EffectiveI2iStrength, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                    else
                    {
                        SDWebUIClient.GenerateImageAsync(finalPrompt, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                }
                else
                {
                    if (string.IsNullOrEmpty(RimAiVinciMod.settings.apiKey)) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedApiKey".Translate())); isGenerating = false; return; }
                    if (currentMode == GenerationMode.ImageToImage)
                    {
                        if (referenceTexture == null) { Find.WindowStack.Add(new Dialog_MessageBox("RAV_ArtCreator_NeedReference".Translate())); isGenerating = false; return; }
                        SiliconClient.GenerateImageToImageAsync(finalPrompt, referenceTexture, EffectiveI2iStrength, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                    else
                    {
                        SiliconClient.GenerateImageAsync(finalPrompt, (tex) => { generatedTexture = tex; isGenerating = false; }, genSeed);
                    }
                }
            }
        }

        private void CaptureGenerationMeta(bool free, bool player2, int providerIdx)
        {
            lastMode = currentMode == GenerationMode.ImageToImage ? 1 : 0;
            lastStrength = EffectiveI2iStrength;
            lastStyleKey = options.style.ToString();

            if (player2)
            {
                lastProvider = "Player2";
                lastModel = "player2";
                return;
            }

            if (free)
            {
                if (currentMode == GenerationMode.ImageToImage && PollinationsClient.HasUserKey)
                {
                    lastProvider = "SiliconFlow";
                    lastModel = RimAiVinciMod.settings.modelNameI2I;
                }
                else
                {
                    lastProvider = "Pollinations";
                    lastModel = "flux";
                }
                return;
            }

            lastProvider = providerIdx >= 0 && providerIdx < ApiProviders.Count ? ApiProviders.Names[providerIdx] : "Custom";
            if (providerIdx == ApiProviders.ComfyUI || providerIdx == ApiProviders.SDWebUI)
            {
                lastModel = RimAiVinciMod.settings.modelName;
            }
            else
            {
                lastModel = currentMode == GenerationMode.ImageToImage
                    ? RimAiVinciMod.settings.modelNameI2I
                    : RimAiVinciMod.settings.modelName;
            }
        }

        private void SetReferenceImage(Texture2D t) { SetReferenceImage(t, false); }
        private void SetReferenceImage(Texture2D t, bool fromInGameSprite) { if (referenceTexture != null && referenceTexture != t) UnityEngine.Object.Destroy(referenceTexture); referenceTexture = t; referenceFromInGameSprite = fromInGameSprite; }
        private Texture2D AdjustRenderTextureToTexture2D(RenderTexture r) { RenderTexture currentActive = RenderTexture.active; RenderTexture.active = r; Texture2D tex = new Texture2D(r.width, r.height, TextureFormat.ARGB32, false); tex.ReadPixels(new Rect(0, 0, r.width, r.height), 0, 0); tex.Apply(); RenderTexture.active = currentActive; return tex; }

        // 抓取指定朝向的游戏内小人视图（透明背景）
        private Texture2D CapturePawnView(Rot4 rotation, int size)
        {
            try
            {
                // supersample 与 UIScale 补偿会让返回纹理大于请求尺寸，三视图拼图必须拿到精确尺寸
                RenderTexture rt = PortraitsCache.Get(targetPawn, new Vector2(size, size), rotation, default(Vector3), 1f, false, false);
                if (rt == null) return null;
                return AdjustRenderTextureToTexture2D(rt);
            }
            catch { return null; }
        }

        // 把透明像素压到白底上，避免外部工具把透明区显示成黑色
        private static Color32[] FlattenOnWhite(Color32[] src)
        {
            Color32[] dst = new Color32[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                float a = src[i].a / 255f;
                dst[i] = new Color32(
                    (byte)Mathf.RoundToInt(src[i].r * a + 255f * (1f - a)),
                    (byte)Mathf.RoundToInt(src[i].g * a + 255f * (1f - a)),
                    (byte)Mathf.RoundToInt(src[i].b * a + 255f * (1f - a)),
                    255);
            }
            return dst;
        }

        // 按比例缩放并居中叠到白底画布上，源纹理尺寸与目标格不一致也不会写错位
        private static void BlitFitOnWhite(Color32[] src, int srcW, int srcH, Color32[] dst, int dstW, int cellW, int cellH, int offsetX, int offsetY)
        {
            if (src == null || srcW <= 0 || srcH <= 0) return;

            float scale = Mathf.Min((float)cellW / srcW, (float)cellH / srcH);
            int drawW = Mathf.Min(cellW, Mathf.Max(1, Mathf.RoundToInt(srcW * scale)));
            int drawH = Mathf.Min(cellH, Mathf.Max(1, Mathf.RoundToInt(srcH * scale)));
            int padX = offsetX + (cellW - drawW) / 2;
            int padY = offsetY + (cellH - drawH) / 2;

            for (int y = 0; y < drawH; y++)
            {
                int srcY = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / scale), 0, srcH - 1);
                int rowDst = (padY + y) * dstW + padX;
                int rowSrc = srcY * srcW;
                for (int x = 0; x < drawW; x++)
                {
                    int srcX = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) / scale), 0, srcW - 1);
                    Color32 c = src[rowSrc + srcX];
                    float a = c.a / 255f;
                    dst[rowDst + x] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * a + 255f * (1f - a)),
                        (byte)Mathf.RoundToInt(c.g * a + 255f * (1f - a)),
                        (byte)Mathf.RoundToInt(c.b * a + 255f * (1f - a)),
                        255);
                }
            }
        }

        private void ExportThreeViews()
        {
            if (targetPawn == null) return;
            const int cell = 1024;
            Rot4[] rotations = { Rot4.South, Rot4.East, Rot4.North };
            int totalWidth = cell * rotations.Length;

            Color32[] canvas = new Color32[totalWidth * cell];
            Color32 white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < canvas.Length; i++) canvas[i] = white;

            try
            {
                for (int i = 0; i < rotations.Length; i++)
                {
                    Texture2D view = CapturePawnView(rotations[i], cell);
                    if (view == null) continue;
                    BlitFitOnWhite(view.GetPixels32(), view.width, view.height, canvas, totalWidth, cell, cell, i * cell, 0);
                    UnityEngine.Object.Destroy(view);
                }

                Texture2D sheet = new Texture2D(totalWidth, cell, TextureFormat.ARGB32, false);
                try
                {
                    sheet.SetPixels32(canvas);
                    sheet.Apply(false, false);

                    string path = ArtFileSystem.SaveExportTexture(sheet, targetPawn, "3views");
                    if (!string.IsNullOrEmpty(path))
                        Messages.Message("RAV_Export_ThreeViewDone".Translate(path), MessageTypeDefOf.TaskCompletion, false);
                    else
                        Messages.Message("RAV_Export_Failed".Translate(), MessageTypeDefOf.RejectInput, false);
                }
                finally
                {
                    UnityEngine.Object.Destroy(sheet);
                }
            }
            catch
            {
                Messages.Message("RAV_Export_Failed".Translate(), MessageTypeDefOf.RejectInput, false);
            }
        }

        private void ExportCurrentView()
        {
            if (targetPawn == null) return;
            Texture2D view = CapturePawnView(currentRotation, 1024);
            if (view == null)
            {
                Messages.Message("RAV_Export_Failed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            try
            {
                view.SetPixels32(FlattenOnWhite(view.GetPixels32()));
                view.Apply();
                string path = ArtFileSystem.SaveExportTexture(view, targetPawn, "view");
                if (!string.IsNullOrEmpty(path))
                    Messages.Message("RAV_Export_CurrentViewDone".Translate(path), MessageTypeDefOf.TaskCompletion, false);
                else
                    Messages.Message("RAV_Export_Failed".Translate(), MessageTypeDefOf.RejectInput, false);
            }
            finally
            {
                UnityEngine.Object.Destroy(view);
            }
        }

        private Texture2D PadToSquare1024(Texture2D source)
        {
            int targetSize = 1024;
            int srcW = source.width;
            int srcH = source.height;
            float scale = Mathf.Min((float)targetSize / srcW, (float)targetSize / srcH);
            int scaledW = Mathf.RoundToInt(srcW * scale);
            int scaledH = Mathf.RoundToInt(srcH * scale);

            Color[] srcPixels = source.GetPixels();
            Color[] dstPixels = new Color[targetSize * targetSize];

            int offsetX = (targetSize - scaledW) / 2;
            int offsetY = (targetSize - scaledH) / 2;

            for (int dy = 0; dy < scaledH; dy++)
            {
                float srcYf = (float)dy / scaledH * srcH;
                int srcY = Mathf.Min(Mathf.FloorToInt(srcYf), srcH - 1);
                for (int dx = 0; dx < scaledW; dx++)
                {
                    float srcXf = (float)dx / scaledW * srcW;
                    int srcX = Mathf.Min(Mathf.FloorToInt(srcXf), srcW - 1);
                    dstPixels[(offsetY + dy) * targetSize + (offsetX + dx)] = srcPixels[srcY * srcW + srcX];
                }
            }

            Texture2D result = new Texture2D(targetSize, targetSize, TextureFormat.ARGB32, false);
            result.SetPixels(dstPixels);
            result.Apply();
            return result;
        }

        private void SaveCurrentArt()
        {
            Texture2D texToSave = generatedTexture != null ? generatedTexture : referenceTexture;
            if (texToSave == null) return;

            options.isImg2ImgMode = (currentMode == GenerationMode.ImageToImage);
            string finalPrompt = BuildFinalPrompt();
            if (generatedTexture == null) finalPrompt = "User Uploaded";

            string relPath = ArtFileSystem.SaveTextureToDisk(texToSave, targetPawn, finalPrompt);

            if (!string.IsNullOrEmpty(relPath))
            {
                ArtData newData = new ArtData
                {
                    artID = System.Guid.NewGuid().ToString(),
                    pawnID = targetPawn.ThingID,
                    relativePath = relPath,
                    prompt = finalPrompt,
                    timestamp = System.DateTime.Now.Ticks,
                    authorName = targetPawn.Name != null ? targetPawn.Name.ToStringShort : targetPawn.def.label,
                    pawnType = PawnPortraitTypeHelper.GetPawnType(targetPawn),
                    isMemorial = IsDeadPawn,
                    provider = generatedTexture != null ? lastProvider : "",
                    model = generatedTexture != null ? lastModel : "",
                    style = !string.IsNullOrEmpty(lastStyleKey) ? lastStyleKey : options.style.ToString(),
                    mode = generatedTexture != null ? lastMode : 0,
                    i2iStrength = generatedTexture != null ? lastStrength : 0f,
                    negative = options.negativePrompt ?? "",
                    seed = generatedTexture != null ? lastUsedSeed : 0
                };
                ArtDataStore store = Find.World.GetComponent<ArtDataStore>();
                store.AddArt(newData, targetState == null);
                if (targetState == null)
                {
                    store.SetActivePortrait(targetPawn.ThingID, relPath);
                }
                else
                {
                    store.SetStatePortrait(targetPawn.ThingID, targetState.Value, relPath);
                    PortraitStateHelper.ClearStateCache();
                }
                hasSavedCurrent = true;
                Messages.Message("RAV_ArtCreator_SaveSuccess".Translate(), MessageTypeDefOf.TaskCompletion);

                if (targetPawn.needs?.mood != null)
                {
                    ThoughtDef thought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RAV_Thought_PortraitGenerated");
                    if (thought != null)
                    {
                        targetPawn.needs.mood.thoughts.memories.TryGainMemory(thought);
                    }
                }
            }
        }

        private void DrawUploadOnlyWindow(Rect inRect)
        {
            string pawnLabel = targetPawn.Name != null ? targetPawn.Name.ToStringShort : targetPawn.def.label;

            RAVTheme.Fill(new Rect(1f, 8f, 3f, 26f), RAVTheme.Accent);
            RAVTheme.Label(new Rect(12f, 0f, inRect.width - 12f, 40f), "RAV_UploadOnly_Title".Translate(pawnLabel), GameFont.Medium, RAVTheme.Ink, TextAnchor.MiddleLeft);
            RAVTheme.Fill(new Rect(0f, 42f, inRect.width, 1f), RAVTheme.LineStrong);

            RAVTheme.Label(new Rect(0f, 48f, inRect.width, 40f), "RAV_UploadOnly_Desc".Translate(), GameFont.Tiny, RAVTheme.TextMuted, TextAnchor.UpperLeft);

            float imgSize = Mathf.Min(350f, inRect.width * 0.4f);
            Rect imgRect = RAVTheme.Frame(new Rect(20, 100, imgSize, imgSize), 8f);

            Texture2D displayTex = uploadedTexture;
            if (displayTex == null && referenceTexture != null) displayTex = referenceTexture;

            if (displayTex != null)
            {
                Widgets.DrawTextureFitted(imgRect, displayTex, 1.0f);
            }
            else
            {
                RAVTheme.Label(imgRect, "RAV_UploadOnly_Placeholder".Translate(), GameFont.Tiny, RAVTheme.TextFaint, TextAnchor.MiddleCenter);
            }

            float btnX = imgRect.xMax + 20;
            float btnW = inRect.width - btnX - 20;
            float btnY = 100;

            if (RAVTheme.ButtonText(new Rect(btnX, btnY, btnW, 30), "RAV_UploadOnly_PastePath".Translate(), false, true, GameFont.Tiny))
            {
                PasteFromClipboard();
                uploadedTexture = referenceTexture;
                generatedTexture = null;
            }
            btnY += 38;

            if (RAVTheme.ButtonText(new Rect(btnX, btnY, btnW, 30), "RAV_UploadOnly_PickFile".Translate(), false, true, GameFont.Tiny))
            {
                OpenImportFloatMenu();
                uploadedTexture = referenceTexture;
                generatedTexture = null;
            }
            btnY += 38;

            if (RAVTheme.ButtonText(new Rect(btnX, btnY, btnW, 30), "RAV_Btn_OpenFolder".Translate(), false, true, GameFont.Tiny))
            {
                Application.OpenURL(ArtFileSystem.GetImportDir());
            }
            btnY += 50;

            if (displayTex != null)
            {
                if (RAVTheme.ButtonText(new Rect(btnX, btnY, btnW, 40), "RAV_UploadOnly_Save".Translate(), true, true, GameFont.Tiny))
                {
                    SaveUploadedArt(displayTex);
                }
            }
        }

        private void SaveUploadedArt(Texture2D tex)
        {
            if (tex == null) return;
            string relPath = ArtFileSystem.SaveTextureToDisk(tex, targetPawn, "User Uploaded");
            if (!string.IsNullOrEmpty(relPath))
            {
                ArtData newData = new ArtData
                {
                    artID = System.Guid.NewGuid().ToString(),
                    pawnID = targetPawn.ThingID,
                    relativePath = relPath,
                    prompt = "User Uploaded",
                    mode = 2,
                    timestamp = System.DateTime.Now.Ticks,
                    authorName = targetPawn.Name != null ? targetPawn.Name.ToStringShort : targetPawn.def.label,
                    pawnType = PawnPortraitTypeHelper.GetPawnType(targetPawn)
                };
                ArtDataStore upStore = Find.World.GetComponent<ArtDataStore>();
                upStore.AddArt(newData);
                upStore.SetActivePortrait(targetPawn.ThingID, relPath);
                hasSavedCurrent = true;
                Messages.Message("RAV_ArtCreator_SaveSuccess".Translate(), MessageTypeDefOf.TaskCompletion);

                if (targetPawn.needs?.mood != null)
                {
                    ThoughtDef thought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RAV_Thought_PortraitGenerated");
                    if (thought != null)
                    {
                        targetPawn.needs.mood.thoughts.memories.TryGainMemory(thought);
                    }
                }
            }
        }
    }
}
