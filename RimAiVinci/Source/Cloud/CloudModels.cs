using System;
using System.Collections.Generic;

namespace RimAiVinci
{
    // 索引文件 index.json
    [Serializable]
    public class CloudIndex
    {
        public int v;
        public string generated_at;
        public int count;
        public string[] parts;
        public List<CloudIndexEntry> entries = new List<CloudIndexEntry>();
    }

    // 索引条目使用短键，减小列表体积。字段名必须与服务端生成的 JSON 完全一致。
    [Serializable]
    public class CloudIndexEntry
    {
        public string i;    // id
        public string t;    // title
        public string a;    // author
        public string s;    // style
        public string p;    // provider
        public string m;    // model
        public int pt;      // pawn_type
        public string r;    // race
        public string g;    // gender
        public int st;      // state
        public int o;       // is_original (0/1)
        public string n;    // note
        public string th;   // thumb path
        public string pv;   // preview path
        public int l;       // likes
        public int d;       // downloads
        public int u;       // uses (applied)
        public string c;    // created_at

        public bool IsOriginal { get { return o != 0; } }
    }

    // entries/<id>.json
    [Serializable]
    public class CloudEntryDetail
    {
        public int v;
        public string id;
        public string title;
        public string author;
        public string prompt;
        public string negative;
        public string provider;
        public string model;
        public string style;
        public int mode;
        public float i2i_strength;
        public int pawn_type;
        public string race;
        public string gender;
        public int state;
        public string tags;
        public bool is_original;
        public string note;
        public string thumb_path;
        public string preview_path;
        public string created_at;
    }

    // POST /portrait-upload
    [Serializable]
    public class CloudUploadRequest
    {
        public string steam_id64;
        public string title;
        public string author;
        public string tags;
        public string note;
        public string prompt;
        public string negative;
        public string provider;
        public string model;
        public string style;
        public int mode;
        public float i2i_strength;
        public int pawn_type;
        public string race;
        public string gender;
        public int state;
        public bool is_original;
        public string thumb_b64;
        public string preview_b64;
    }

    [Serializable]
    public class CloudUploadResponse
    {
        public bool ok;
        public string id;
        public string error;
        public bool duplicate;
    }

    // POST /portrait-interact
    [Serializable]
    public class CloudInteractRequest
    {
        public string steam_id64;
        public string portrait_id;
        public string action;
        public CloudEditFields fields;
    }

    // update 动作携带的可编辑字段
    [Serializable]
    public class CloudEditFields
    {
        public string title;
        public string tags;
        public string prompt;
        public string negative;
        public string note;
        public bool is_original;
        public int mode;
    }

    // POST /portrait-report
    [Serializable]
    public class CloudReportRequest
    {
        public string steam_id64;
        public string portrait_id;
        public string reason;
        public string note;
    }

    [Serializable]
    public class CloudSimpleResponse
    {
        public bool ok;
        public string error;
        public bool duplicate;
        public bool not_found_or_hidden;
    }
}
