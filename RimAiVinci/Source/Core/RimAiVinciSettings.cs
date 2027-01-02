using System;
using System.Collections.Generic;
using Verse;
using UnityEngine;

namespace RimAiVinci
{
    public class RimAiVinciSettings : ModSettings
    {
        public const int MaxApiPresets = 8;

        public class ApiPreset : IExposable
        {
            public bool used = false;
            public string name = "";
            public int providerIndex = 0;
            public string apiKey = "";
            public string apiUrl = "";
            public string modelName = "";
            public string modelNameI2I = "";
            public int comfyWorkflowMode = 0;
            public string comfyFluxClipName = "";
            public string comfyFluxVaeName = "";

            public void ExposeData()
            {
                Scribe_Values.Look(ref used, "used", false);
                Scribe_Values.Look(ref name, "name", "");
                Scribe_Values.Look(ref providerIndex, "providerIndex", 0);
                Scribe_Values.Look(ref apiKey, "apiKey", "");
                Scribe_Values.Look(ref apiUrl, "apiUrl", "");
                Scribe_Values.Look(ref modelName, "modelName", "");
                Scribe_Values.Look(ref modelNameI2I, "modelNameI2I", "");
                Scribe_Values.Look(ref comfyWorkflowMode, "comfyWorkflowMode", 0);
                Scribe_Values.Look(ref comfyFluxClipName, "comfyFluxClipName", "");
                Scribe_Values.Look(ref comfyFluxVaeName, "comfyFluxVaeName", "");
            }

            public void Normalize()
            {
                if (name == null) name = "";
                if (apiKey == null) apiKey = "";
                if (apiUrl == null) apiUrl = "";
                if (modelName == null) modelName = "";
                if (modelNameI2I == null) modelNameI2I = "";
                if (comfyFluxClipName == null) comfyFluxClipName = "";
                if (comfyFluxVaeName == null) comfyFluxVaeName = "";
            }
        }

        public List<ApiPreset> apiPresets = new List<ApiPreset> { new ApiPreset() };

        public string apiKey = "";
        public string apiUrl = "https://api.siliconflow.cn/v1/images/generations";
        public string modelName = "Qwen/Qwen-Image";
        public string modelNameI2I = "Qwen/Qwen-Image-Edit-2509";
        public float i2iStrength = 0.7f;
        public int providerIndex = 0;
        public int comfyWorkflowMode = 0;
        public string comfyFluxClipName = "";
        public string comfyFluxVaeName = "";

        public bool showPortraitInInspectPane = true;
        public bool showBottomTab = true;
        // 自动为逝去的殖民者保存纪念像（关掉可避免画廊里堆满遗像）
        public bool autoCaptureMemorial = true;
        public float portraitScale = 1.0f;
        // 全局默认立绘偏移（以立绘高度为 1 的相对单位）
        public float portraitOffsetX = 0f;
        public float portraitOffsetY = 0f;
        // 战斗立绘：0=关闭，1=仅实际交战，2=征召即切换
        public int combatPortraitMode = 1;

        // 标签反推（视觉模型，OpenAI 兼容 chat/completions）
        public string tagExtractorModel = "";
        public string tagExtractorApiUrl = "";
        public string tagExtractorApiKey = "";

        // 网络请求：单次超时秒数与失败重试次数
        public int requestTimeoutSec = 240;
        public int requestRetryCount = 1;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref apiKey, "apiKey", "");
            Scribe_Values.Look(ref apiUrl, "apiUrl", "https://api.siliconflow.cn/v1/images/generations");
            Scribe_Values.Look(ref modelName, "modelName", "Qwen/Qwen-Image");
            Scribe_Values.Look(ref modelNameI2I, "modelNameI2I", "Qwen/Qwen-Image-Edit-2509");
            Scribe_Values.Look(ref i2iStrength, "i2iStrength", 0.7f);
            Scribe_Values.Look(ref providerIndex, "providerIndex", 0);

            Scribe_Values.Look(ref comfyWorkflowMode, "comfyWorkflowMode", 0);
            Scribe_Values.Look(ref comfyFluxClipName, "comfyFluxClipName", "");
            Scribe_Values.Look(ref comfyFluxVaeName, "comfyFluxVaeName", "");

            Scribe_Values.Look(ref showPortraitInInspectPane, "showPortraitInInspectPane", true);
            Scribe_Values.Look(ref showBottomTab, "showBottomTab", true);
            Scribe_Values.Look(ref autoCaptureMemorial, "autoCaptureMemorial", true);
            Scribe_Values.Look(ref portraitScale, "portraitScale", 1.0f);
            Scribe_Values.Look(ref portraitOffsetX, "portraitOffsetX", 0f);
            Scribe_Values.Look(ref portraitOffsetY, "portraitOffsetY", 0f);
            Scribe_Values.Look(ref combatPortraitMode, "combatPortraitMode", 1);
            Scribe_Values.Look(ref tagExtractorModel, "tagExtractorModel", "");
            Scribe_Values.Look(ref tagExtractorApiUrl, "tagExtractorApiUrl", "");
            Scribe_Values.Look(ref tagExtractorApiKey, "tagExtractorApiKey", "");
            Scribe_Values.Look(ref requestTimeoutSec, "requestTimeoutSec", 240);
            Scribe_Values.Look(ref requestRetryCount, "requestRetryCount", 1);

            Scribe_Collections.Look(ref apiPresets, "apiPresets", LookMode.Deep);
            EnsureApiPresetSlots();

            base.ExposeData();
        }

        public void EnsureApiPresetSlots()
        {
            if (apiPresets == null) apiPresets = new List<ApiPreset>();
            for (int i = apiPresets.Count - 1; i >= 0; i--)
            {
                if (apiPresets[i] == null) apiPresets.RemoveAt(i);
            }
            while (apiPresets.Count > MaxApiPresets) apiPresets.RemoveAt(apiPresets.Count - 1);
            for (int i = 0; i < apiPresets.Count; i++) apiPresets[i].Normalize();
            if (apiPresets.Count == 0) apiPresets.Add(new ApiPreset());
        }

        public void LoadApiPreset(int index)
        {
            EnsureApiPresetSlots();
            if (index < 0 || index >= apiPresets.Count) return;
            ApiPreset preset = apiPresets[index];
            providerIndex = preset.providerIndex;
            apiKey = preset.apiKey ?? "";
            apiUrl = preset.apiUrl ?? "";
            modelName = preset.modelName ?? "";
            modelNameI2I = preset.modelNameI2I ?? "";
            comfyWorkflowMode = preset.comfyWorkflowMode;
            comfyFluxClipName = preset.comfyFluxClipName ?? "";
            comfyFluxVaeName = preset.comfyFluxVaeName ?? "";
        }

        public void SaveApiPreset(int index, string customName)
        {
            EnsureApiPresetSlots();
            if (index < 0 || index >= apiPresets.Count) return;
            ApiPreset preset = apiPresets[index];
            preset.used = true;
            preset.name = (customName ?? "").Trim();
            preset.providerIndex = providerIndex;
            preset.apiKey = apiKey ?? "";
            preset.apiUrl = apiUrl ?? "";
            preset.modelName = modelName ?? "";
            preset.modelNameI2I = modelNameI2I ?? "";
            preset.comfyWorkflowMode = comfyWorkflowMode;
            preset.comfyFluxClipName = comfyFluxClipName ?? "";
            preset.comfyFluxVaeName = comfyFluxVaeName ?? "";
        }

        public void AddApiPresetSlot()
        {
            EnsureApiPresetSlots();
            if (apiPresets.Count >= MaxApiPresets) return;
            apiPresets.Add(new ApiPreset());
        }

        public void DeleteApiPresetSlot(int index)
        {
            EnsureApiPresetSlots();
            if (index < 0 || index >= apiPresets.Count) return;
            apiPresets.RemoveAt(index);
            if (apiPresets.Count == 0) apiPresets.Add(new ApiPreset());
        }

        public void ResetToDefault()
        {
            providerIndex = ApiProviders.SiliconFlow;
            ApiProviders.ApplyProviderDefaults(providerIndex);
            i2iStrength = 0.7f;
            portraitScale = 1.0f;
            portraitOffsetX = 0f;
            portraitOffsetY = 0f;
            combatPortraitMode = 1;
            requestTimeoutSec = 240;
            requestRetryCount = 1;
        }
    }
}
