using UnityEngine;
using Verse;
using RimWorld;
using System;
using System.Collections.Generic;

namespace RimAiVinci
{
    public class RimAiVinciMod : Mod
    {
        public static RimAiVinciSettings settings;
        private Vector2 scrollPos;
        private string testResult = "";
        private bool testSuccess = false;
        private bool isTesting = false;

        private bool isFetchingModels = false;
        private string pendingModelField = null;
        private bool modelMenuPending = false;
        private List<string> pendingModelList = null;
        private string fetchModelError = "";

        public RimAiVinciMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<RimAiVinciSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            // 版本号显示（读取 About.xml 的 modVersion）
            string version = Content.ModMetaData.ModVersion;
            if (!string.IsNullOrEmpty(version))
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                Rect verRect = new Rect(inRect.x, inRect.y, inRect.width, 18f);
                Text.Anchor = TextAnchor.UpperRight;
                Widgets.Label(verRect, "v" + version);
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
            }

            float topBtnHeight = 36f;
            float topBtnW = (inRect.width - 30f) / 4f;
            if (Widgets.ButtonText(new Rect(inRect.x, inRect.y, topBtnW, topBtnHeight), "RAV_Btn_OpenGallery".Translate()))
            {
                Application.OpenURL(ArtFileSystem.GetActualSaveDir());
            }
            if (Widgets.ButtonText(new Rect(inRect.x + topBtnW + 10f, inRect.y, topBtnW, topBtnHeight), "RAV_Btn_OpenFolder".Translate()))
            {
                Application.OpenURL(ArtFileSystem.GetImportDir());
            }
            if (Widgets.ButtonText(new Rect(inRect.x + (topBtnW + 10f) * 2, inRect.y, topBtnW, topBtnHeight), "RAV_Btn_RaceEditor".Translate()))
            {
                Find.WindowStack.Add(new Window_RacePromptEditor());
            }
            if (Widgets.ButtonText(new Rect(inRect.x + (topBtnW + 10f) * 3, inRect.y, topBtnW, topBtnHeight), "RAV_Btn_PromptTools".Translate()))
            {
                Find.WindowStack.Add(new Window_PromptOverrideEditor(null));
            }

            float scrollY = inRect.y + topBtnHeight + 4f;
            float scrollHeight = inRect.height - topBtnHeight - 4f;
            Rect topRect = new Rect(inRect.x, scrollY, inRect.width, scrollHeight);
            Rect viewRect = new Rect(0, 0, inRect.width - 16f, 2320f);

            Widgets.BeginScrollView(topRect, ref scrollPos, viewRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            try
            {
                // === Player2 状态 ===
                listing.Label("<b>" + "RAV_Group_Player2".Translate() + "</b>");
                if (Player2Client.IsAvailable)
                {
                    GUI.color = Color.green;
                    listing.Label("RAV_Player2_Connected".Translate());
                    GUI.color = Color.white;
                }
                else
                {
                    GUI.color = Color.red;
                    listing.Label("RAV_Player2_Disconnected".Translate());
                    GUI.color = Color.gray;
                    listing.Label("RAV_Player2_InstallTip".Translate());
                    GUI.color = Color.white;
                }
                if (listing.ButtonText("RAV_Player2_RetryConnect".Translate()))
                {
                    Player2Client.TryConnect();
                }
                listing.GapLine();

                // === 生图 API 设置 ===
                listing.Label("<b>" + "RAV_Group_ProAPI".Translate() + "</b>");
                GUI.color = Color.cyan;
                listing.Label("RAV_Desc_ProAPI".Translate());
                GUI.color = Color.white;
                listing.Gap(5);

                // 供应商下拉框
                Rect dropdownRect = listing.GetRect(30f);
                Widgets.Label(new Rect(dropdownRect.x, dropdownRect.y, 120f, 30f), "RAV_Label_Provider".Translate());
                Rect btnRect = new Rect(dropdownRect.x + 125f, dropdownRect.y, dropdownRect.width - 125f, 30f);
                string currentLabel = ApiProviders.TranslationKeys[settings.providerIndex].Translate();
                if (Widgets.ButtonText(btnRect, currentLabel))
                {
                    List<FloatMenuOption> options = new List<FloatMenuOption>();
                    for (int i = 0; i < ApiProviders.Count; i++)
                    {
                        int idx = i;
                        options.Add(new FloatMenuOption(ApiProviders.TranslationKeys[idx].Translate(), () =>
                        {
                            int prev = settings.providerIndex;
                            settings.providerIndex = idx;
                                if (prev != idx)
                                {
                                    ApiProviders.ApplyProviderDefaults(idx);
                                    settings.apiKey = "";
                                    testResult = "";
                                    testSuccess = false;
                                }
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                listing.Gap(5);

                // 文档提示
                if (settings.providerIndex >= 0 && settings.providerIndex < ApiProviders.Count)
                {
                    GUI.color = Color.yellow;
                    listing.Label(ApiProviders.DocTips[settings.providerIndex].Translate());
                    GUI.color = Color.white;
                }
                listing.GapLine();

                // API Key
                if (!ApiProviders.IsLocalProvider(settings.providerIndex))
                {
                    listing.Label("RAV_Label_APIKey".Translate());
                    if (settings.apiKey == null) settings.apiKey = "";
                    settings.apiKey = listing.TextEntry(settings.apiKey);
                    listing.Gap(5);
                }

                // API URL
                listing.Label("RAV_Label_APIUrl".Translate());
                if (settings.apiUrl == null) settings.apiUrl = "";
                settings.apiUrl = listing.TextEntry(settings.apiUrl);
                listing.Gap(5);

                // 模型
                if (settings.providerIndex == ApiProviders.ComfyUI)
                {
                    Rect wfRect = listing.GetRect(30f);
                    Widgets.Label(new Rect(wfRect.x, wfRect.y, 150f, 30f), "RAV_Label_ComfyWorkflow".Translate());
                    Rect wfBtnRect = new Rect(wfRect.x + 155f, wfRect.y, wfRect.width - 155f, 30f);
                    string wfLabel = settings.comfyWorkflowMode == 1 ? "RAV_Comfy_Flux".Translate() : "RAV_Comfy_Standard".Translate();
                    if (Widgets.ButtonText(wfBtnRect, wfLabel))
                    {
                        List<FloatMenuOption> wfOpts = new List<FloatMenuOption>();
                        wfOpts.Add(new FloatMenuOption("RAV_Comfy_Standard".Translate(), () => { settings.comfyWorkflowMode = 0; }));
                        wfOpts.Add(new FloatMenuOption("RAV_Comfy_Flux".Translate(), () => { settings.comfyWorkflowMode = 1; }));
                        Find.WindowStack.Add(new FloatMenu(wfOpts));
                    }
                    listing.Gap(5);

                    if (settings.comfyWorkflowMode == 1)
                    {
                        DrawFieldLabelWithBrowse(listing, "RAV_Label_ComfyUNET".Translate(), "unet");
                        if (settings.modelName == null) settings.modelName = "";
                        settings.modelName = listing.TextEntry(settings.modelName);
                        listing.Gap(3);

                        DrawFieldLabelWithBrowse(listing, "RAV_Label_ComfyCLIP".Translate(), "clip");
                        if (settings.comfyFluxClipName == null) settings.comfyFluxClipName = "";
                        settings.comfyFluxClipName = listing.TextEntry(settings.comfyFluxClipName);
                        listing.Gap(3);

                        DrawFieldLabelWithBrowse(listing, "RAV_Label_ComfyVAE".Translate(), "vae");
                        if (settings.comfyFluxVaeName == null) settings.comfyFluxVaeName = "";
                        settings.comfyFluxVaeName = listing.TextEntry(settings.comfyFluxVaeName);
                        listing.Gap(3);
                    }
                    else
                    {
                        DrawFieldLabelWithBrowse(listing, "RAV_Label_CheckpointName".Translate(), "ckpt");
                        if (settings.modelName == null) settings.modelName = "";
                        settings.modelName = listing.TextEntry(settings.modelName);
                        listing.Gap(5);
                    }
                }
                else if (settings.providerIndex == ApiProviders.SDWebUI)
                {
                    DrawFieldLabelWithBrowse(listing, "RAV_Label_CheckpointName".Translate(), "ckpt");
                    if (settings.modelName == null) settings.modelName = "";
                    settings.modelName = listing.TextEntry(settings.modelName);
                    listing.Gap(5);
                }
                else
                {
                    listing.Label("RAV_Label_Txt2ImgModel".Translate());
                    if (settings.modelName == null) settings.modelName = "";
                    settings.modelName = listing.TextEntry(settings.modelName);
                    listing.Gap(5);

                    listing.Label("RAV_Label_Img2ImgModel".Translate());
                    if (settings.modelNameI2I == null) settings.modelNameI2I = "";
                    settings.modelNameI2I = listing.TextEntry(settings.modelNameI2I);
                }

                if (isFetchingModels)
                {
                    GUI.color = Color.gray;
                    listing.Label("RAV_ModelFetch_Running".Translate());
                    GUI.color = Color.white;
                }

                // 测试连接
                listing.Gap(5);
                if (isTesting)
                {
                    GUI.color = Color.gray;
                    listing.Label("RAV_Test_Running".Translate());
                    GUI.color = Color.white;
                }
                else
                {
                    if (listing.ButtonText("RAV_Btn_TestConnection".Translate()))
                    {
                        isTesting = true;
                        testResult = "";
                        testSuccess = false;
                        Action<string, bool> onTestDone = (result, ok) =>
                        {
                            testResult = result;
                            testSuccess = ok;
                            isTesting = false;
                        };
                        if (settings.providerIndex == ApiProviders.ComfyUI)
                            ComfyUIClient.TestConnection(onTestDone);
                        else if (settings.providerIndex == ApiProviders.SDWebUI)
                            SDWebUIClient.TestConnection(onTestDone);
                        else
                            SiliconClient.TestConnection(onTestDone);
                    }
                }

                if (!string.IsNullOrEmpty(testResult))
                {
                    GUI.color = testSuccess ? Color.green : Color.red;
                    listing.Label(testResult);
                    GUI.color = Color.white;
                }

                listing.Gap(5);
                if (listing.ButtonText("RAV_Btn_Reset".Translate())) settings.ResetToDefault();
                listing.GapLine();

                // === 图生图强度 ===
                listing.Label("<b>" + "RAV_Label_Strength".Translate(settings.i2iStrength.ToString("P0")) + "</b>");
                listing.Label("<color=grey>" + "RAV_Desc_Strength".Translate() + "</color>");
                settings.i2iStrength = listing.Slider(settings.i2iStrength, 0.1f, 1.0f);
                listing.GapLine();

                // === 网络与重试 ===
                listing.Label("<b>" + "RAV_Group_Network".Translate() + "</b>");
                listing.Label("<color=grey>" + "RAV_Desc_Network".Translate() + "</color>");
                settings.requestTimeoutSec = Mathf.RoundToInt(listing.Slider(settings.requestTimeoutSec, 30f, 600f));
                listing.Label("RAV_Label_RequestTimeout".Translate(settings.requestTimeoutSec));
                listing.Gap(3);
                settings.requestRetryCount = Mathf.RoundToInt(listing.Slider(settings.requestRetryCount, 0f, 3f));
                listing.Label("RAV_Label_RequestRetry".Translate(settings.requestRetryCount));
                listing.GapLine();

                // === 标签反推（TagExtractor） ===
                listing.Label("<b>" + "RAV_Group_TagExtractor".Translate() + "</b>");
                listing.Label("<color=grey>" + "RAV_Desc_TagExtractor".Translate() + "</color>");
                listing.Label("RAV_Label_TagModel".Translate());
                if (settings.tagExtractorModel == null) settings.tagExtractorModel = "";
                settings.tagExtractorModel = listing.TextEntry(settings.tagExtractorModel);
                listing.Gap(3);
                listing.Label("RAV_Label_TagApiUrl".Translate());
                if (settings.tagExtractorApiUrl == null) settings.tagExtractorApiUrl = "";
                settings.tagExtractorApiUrl = listing.TextEntry(settings.tagExtractorApiUrl);
                listing.Gap(3);
                listing.Label("RAV_Label_TagApiKey".Translate());
                if (settings.tagExtractorApiKey == null) settings.tagExtractorApiKey = "";
                settings.tagExtractorApiKey = listing.TextEntry(settings.tagExtractorApiKey);
                listing.Label("<color=grey>" + "RAV_Label_TagApiKeyHint".Translate() + "</color>");
                listing.GapLine();

                // === UI 显示 ===
                listing.Label("<b>" + "RAV_Group_UI".Translate() + "</b>");
                listing.CheckboxLabeled("RAV_Check_ShowPortrait".Translate(), ref settings.showPortraitInInspectPane);
                if (settings.showPortraitInInspectPane)
                {
                    listing.Label("RAV_Label_PortraitScale".Translate(settings.portraitScale.ToString("P0")));
                    settings.portraitScale = listing.Slider(settings.portraitScale, 0.2f, 2.0f);
                    // Find.Selector 只在游戏内可用；主菜单下 UIRoot 是 UIRoot_Entry，直接访问会抛 InvalidCastException
                    if (Current.ProgramState == ProgramState.Playing)
                    {
                        Pawn layoutPawn = Find.Selector.SingleSelectedThing as Pawn;
                        if (layoutPawn != null && listing.ButtonText("RAV_Layout_OpenButton".Translate()))
                        {
                            Find.WindowStack.Add(new Window_PortraitLayout(layoutPawn));
                        }
                    }
                    else
                    {
                        listing.Label("<color=grey>" + "RAV_Layout_EntryHint".Translate() + "</color>");
                    }
                }

                listing.Label("<b>" + "RAV_Group_Combat".Translate() + "</b>");
                listing.Label("<color=grey>" + "RAV_Desc_Combat".Translate() + "</color>");
                int combatMode = settings.combatPortraitMode;
                if (listing.RadioButton("RAV_Combat_Off".Translate(), combatMode == 0))
                {
                    settings.combatPortraitMode = 0;
                    PortraitStateHelper.ClearStateCache();
                }
                if (listing.RadioButton("RAV_Combat_Fighting".Translate(), combatMode == 1))
                {
                    settings.combatPortraitMode = 1;
                    PortraitStateHelper.ClearStateCache();
                }
                if (listing.RadioButton("RAV_Combat_Drafted".Translate(), combatMode == 2))
                {
                    settings.combatPortraitMode = 2;
                    PortraitStateHelper.ClearStateCache();
                }
                bool oldTabSetting = settings.showBottomTab;
                listing.CheckboxLabeled("RAV_Check_ShowTab".Translate(), ref settings.showBottomTab);
                if (oldTabSetting != settings.showBottomTab)
                {
                    MainButtonDef def = DefDatabase<MainButtonDef>.GetNamedSilentFail("RAV_GalleryTab");
                    if (def != null) def.buttonVisible = settings.showBottomTab;
                }

                listing.Gap(6f);
                listing.Label("<b>" + "RAV_Cloud_Title".Translate() + "</b>");
                listing.Label("<color=grey>" + "RAV_Cloud_SettingsDesc".Translate() + "</color>");
                Rect cloudBtnRect = listing.GetRect(30f);
                bool cloudEnabled = CloudConfig.IsReady && Current.ProgramState == ProgramState.Playing;
                if (Widgets.ButtonText(cloudBtnRect, "RAV_Cloud_Open".Translate(), true, false, cloudEnabled))
                {
                    Find.WindowStack.Add(new Window_CloudLibrary());
                }
                if (!CloudConfig.IsReady)
                {
                    listing.Label("<color=grey>" + "RAV_Cloud_NotConfigured".Translate() + "</color>");
                }
                else if (Current.ProgramState != ProgramState.Playing)
                {
                    listing.Label("<color=grey>" + "RAV_Cloud_OpenPlayingOnly".Translate() + "</color>");
                }

                listing.CheckboxLabeled("RAV_Check_AutoMemorial".Translate(), ref settings.autoCaptureMemorial);
                listing.Label("<color=grey>" + "RAV_Desc_AutoMemorial".Translate() + "</color>");
            }
            finally
            {
                listing.End();
                Widgets.EndScrollView();
            }

            if (modelMenuPending)
            {
                modelMenuPending = false;
                ShowModelMenu();
            }

            base.DoSettingsWindowContents(inRect);
        }

        private void DrawFieldLabelWithBrowse(Listing_Standard listing, string label, string fieldKey)
        {
            Rect row = listing.GetRect(26f);
            Widgets.Label(new Rect(row.x, row.y + 4f, row.width - 105f, 24f), label);
            if (Widgets.ButtonText(new Rect(row.xMax - 100f, row.y, 100f, 24f), "RAV_Btn_Browse".Translate()))
            {
                RequestModelBrowse(fieldKey);
            }
        }

        private void RequestModelBrowse(string field)
        {
            if (isFetchingModels) return;
            isFetchingModels = true;
            pendingModelField = field;
            pendingModelList = null;
            fetchModelError = "";

            if (settings.providerIndex == ApiProviders.SDWebUI)
            {
                SDWebUIClient.FetchModelList((list, err) =>
                {
                    isFetchingModels = false;
                    pendingModelList = list;
                    fetchModelError = err;
                    modelMenuPending = true;
                });
            }
            else
            {
                ComfyUIClient.FetchModelLists((ckpts, unets, clips, vaes, err) =>
                {
                    isFetchingModels = false;
                    fetchModelError = err;
                    modelMenuPending = true;
                    if (field == "unet") pendingModelList = unets;
                    else if (field == "clip") pendingModelList = clips;
                    else if (field == "vae") pendingModelList = vaes;
                    else pendingModelList = ckpts;
                });
            }
        }

        private void ShowModelMenu()
        {
            if (pendingModelList != null && pendingModelList.Count > 0)
            {
                List<FloatMenuOption> opts = new List<FloatMenuOption>();
                foreach (string m in pendingModelList)
                {
                    string selected = m;
                    opts.Add(new FloatMenuOption(selected, () => ApplyModelSelection(selected)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            else if (!string.IsNullOrEmpty(fetchModelError))
                Messages.Message("RAV_ModelFetch_Fail".Translate(fetchModelError), MessageTypeDefOf.RejectInput);
            else
                Messages.Message("RAV_ModelFetch_Empty".Translate(), MessageTypeDefOf.NeutralEvent);
        }

        private void ApplyModelSelection(string model)
        {
            if (pendingModelField == "clip") settings.comfyFluxClipName = model;
            else if (pendingModelField == "vae") settings.comfyFluxVaeName = model;
            else settings.modelName = model;
        }

        public override string SettingsCategory() => "Rim AiVinci";
    }
}
