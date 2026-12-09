using System;
using System.IO;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    // 云端立绘库的本地配置。放在模组根目录的 cloud-config.json，不把服务地址硬编码进 DLL。
    public class CloudConfig
    {
        public bool enabled;
        public string functions_base = "";
        public string mirror_owner = "Maiya0126";
        public string mirror_repo = "RimAiVinci-Portraits";
        public string mirror_branch = "main";

        private static CloudConfig current;
        private static bool loaded;

        public static CloudConfig Current
        {
            get
            {
                if (!loaded) Load();
                return current;
            }
        }

        public static bool IsReady
        {
            get
            {
                CloudConfig cfg = Current;
                return cfg != null && cfg.enabled && !string.IsNullOrEmpty(cfg.functions_base);
            }
        }

        public static string FunctionsBase
        {
            get
            {
                CloudConfig cfg = Current;
                return cfg != null ? (cfg.functions_base ?? "").TrimEnd('/') : "";
            }
        }

        public static string MirrorOwner
        {
            get
            {
                CloudConfig cfg = Current;
                return cfg != null && !string.IsNullOrEmpty(cfg.mirror_owner) ? cfg.mirror_owner : "Maiya0126";
            }
        }

        public static string MirrorRepo
        {
            get
            {
                CloudConfig cfg = Current;
                return cfg != null && !string.IsNullOrEmpty(cfg.mirror_repo) ? cfg.mirror_repo : "RimAiVinci-Portraits";
            }
        }

        public static string MirrorBranch
        {
            get
            {
                CloudConfig cfg = Current;
                return cfg != null && !string.IsNullOrEmpty(cfg.mirror_branch) ? cfg.mirror_branch : "main";
            }
        }

        private static void Load()
        {
            loaded = true;
            current = new CloudConfig();
            try
            {
                string root = null;
                RimAiVinciMod mod = LoadedModManager.GetMod<RimAiVinciMod>();
                if (mod != null && mod.Content != null) root = mod.Content.RootDir;
                if (string.IsNullOrEmpty(root)) return;

                string path = Path.Combine(root, "cloud-config.json");
                if (!File.Exists(path)) return;

                string json = File.ReadAllText(path);
                CloudConfig parsed = JsonUtility.FromJson<CloudConfig>(json);
                if (parsed != null) current = parsed;
            }
            catch (Exception ex)
            {
                Log.Warning("[Rim AiVinci] 云端配置读取失败，云端功能已禁用: " + ex.Message);
                current = new CloudConfig();
            }
        }
    }
}
