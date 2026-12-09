using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Verse;

namespace RimAiVinci
{
    [Serializable]
    public class CloudUploadRecord
    {
        public string id;
        public string title;
        public long at;
    }

    [Serializable]
    public class CloudUploadLog
    {
        public List<CloudUploadRecord> items = new List<CloudUploadRecord>();
    }

    // 本地记录自己上传过哪些云端条目，用于判定删除权限入口。
    // 只存公开的条目 id，不存任何身份信息。
    public static class CloudUploadHistory
    {
        private const string FileName = "RimAiVinci_cloud_uploads.json";
        private static CloudUploadLog log;
        private static bool loaded;

        private static string FilePath
        {
            get { return Path.Combine(GenFilePaths.ConfigFolderPath, FileName); }
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    if (!string.IsNullOrEmpty(json)) log = JsonUtility.FromJson<CloudUploadLog>(json);
                }
            }
            catch (Exception e)
            {
                Log.Warning("[RimAiVinci] 读取本地上传记录失败: " + e.Message);
            }
            if (log == null) log = new CloudUploadLog();
            if (log.items == null) log.items = new List<CloudUploadRecord>();
        }

        public static bool Has(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            EnsureLoaded();
            for (int i = 0; i < log.items.Count; i++)
            {
                if (log.items[i] != null && log.items[i].id == id) return true;
            }
            return false;
        }

        public static void Add(string id, string title)
        {
            if (string.IsNullOrEmpty(id)) return;
            EnsureLoaded();
            Remove(id);
            log.items.Insert(0, new CloudUploadRecord
            {
                id = id,
                title = title,
                at = DateTime.Now.Ticks
            });
            if (log.items.Count > 200) log.items.RemoveRange(200, log.items.Count - 200);
            Save();
        }

        public static void Remove(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            EnsureLoaded();
            for (int i = log.items.Count - 1; i >= 0; i--)
            {
                if (log.items[i] != null && log.items[i].id == id) log.items.RemoveAt(i);
            }
            Save();
        }

        private static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(log, true));
            }
            catch (Exception e)
            {
                Log.Warning("[RimAiVinci] 保存本地上传记录失败: " + e.Message);
            }
        }
    }
}
