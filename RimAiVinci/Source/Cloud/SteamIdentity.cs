using System;
using System.IO;
using Steamworks;
using Verse;
using Verse.Steam;

namespace RimAiVinci
{
    // 只负责取 SteamID64 与昵称。匿名化在服务端完成，客户端不保存任何密钥。
    public static class SteamIdentity
    {
        private static bool loaded;
        private static bool hasSteam;
        private static string steamId64 = "";
        private static string displayName = "";
        private static string localId = "";

        public static bool HasSteam
        {
            get { EnsureLoaded(); return hasSteam; }
        }

        public static string SteamId64
        {
            get { EnsureLoaded(); return steamId64; }
        }

        public static string DisplayName
        {
            get { EnsureLoaded(); return displayName; }
        }

        // 无 Steam 环境时用于本地持久化的替代 ID，仍然是 17 位数字，方便服务端统一校验
        public static string LocalId
        {
            get { EnsureLoaded(); return localId; }
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;

            try
            {
                if (SteamManager.Initialized)
                {
                    ulong id = SteamUser.GetSteamID().m_SteamID;
                    if (id != 0UL)
                    {
                        steamId64 = id.ToString();
                        hasSteam = true;
                    }

                    string name = SteamFriends.GetPersonaName();
                    if (!string.IsNullOrEmpty(name)) displayName = name;
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Rim AiVinci] 读取 Steam 身份失败，使用本地 ID: " + ex.Message);
            }

            if (string.IsNullOrEmpty(steamId64)) steamId64 = LoadOrCreateLocalId();
            localId = steamId64;
            if (string.IsNullOrEmpty(displayName)) displayName = "Player";
        }

        private static string LoadOrCreateLocalId()
        {
            try
            {
                string path = Path.Combine(GenFilePaths.ConfigFolderPath, "RimAiVinci_cloud_id.txt");
                if (File.Exists(path))
                {
                    string saved = File.ReadAllText(path).Trim();
                    if (IsValidId(saved)) return saved;
                }

                string created = GenerateId();
                File.WriteAllText(path, created);
                return created;
            }
            catch (Exception ex)
            {
                Log.Warning("[Rim AiVinci] 本地云端 ID 读写失败: " + ex.Message);
                return GenerateId();
            }
        }

        private static bool IsValidId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 17) return false;
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9') return false;
            }
            return true;
        }

        private static string GenerateId()
        {
            byte[] bytes = Guid.NewGuid().ToByteArray();
            ulong value = BitConverter.ToUInt64(bytes, 0);
            ulong id = 10000000000000000UL + (value % 90000000000000000UL);
            return id.ToString();
        }
    }
}
