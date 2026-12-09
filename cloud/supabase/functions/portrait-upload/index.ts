/**
 * RimAiVinci cloud portrait upload.
 *
 * Validates the uploader, enforces ban/whitelist/quota, writes the entry JSON
 * plus thumb/preview images (JPEG or PNG) to the public storage repo through the GitHub Git
 * Data API, and records metadata in Supabase.
 *
 * Required function secrets:
 *   GITHUB_TOKEN          fine-grained PAT, contents:write (+ actions:write for
 *                         immediate index refresh)
 *   STEAM_HASH_SECRET     random string, used for HMAC-SHA256 of SteamID64
 * Optional:
 *   GITHUB_REPO           default Maiya0126/RimAiVinci-Portraits
 *   GITHUB_BRANCH         default main
 *   DAILY_LIMIT           default 5
 *   TOTAL_LIMIT           default 50
 */

const SUPABASE_URL = (Deno.env.get("SUPABASE_URL") || "").replace(/\/+$/, "");
const SERVICE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") || "";
const GITHUB_TOKEN = Deno.env.get("GITHUB_TOKEN") || "";
const GITHUB_REPO = Deno.env.get("GITHUB_REPO") || "Maiya0126/RimAiVinci-Portraits";
const GITHUB_BRANCH = Deno.env.get("GITHUB_BRANCH") || "main";
const STEAM_HASH_SECRET = Deno.env.get("STEAM_HASH_SECRET") || "";
const DAILY_LIMIT = Number(Deno.env.get("DAILY_LIMIT") || "5");
const TOTAL_LIMIT = Number(Deno.env.get("TOTAL_LIMIT") || "50");
const GLOBAL_DAILY_LIMIT = Number(Deno.env.get("GLOBAL_DAILY_LIMIT") || "100");
const GLOBAL_TOTAL_LIMIT = Number(Deno.env.get("GLOBAL_TOTAL_LIMIT") || "20000");

// 20000 条按 512 预览加 256 缩略估算约 1.6GB，仍在 GitHub 仓库 5GB 硬上限内。
// 超过 1GB 时 GitHub 只给建议性警告，不影响公开读取。
const MAX_THUMB_BYTES = 128 * 1024;
const MAX_PREVIEW_BYTES = 450 * 1024;
const MAX_PROMPT = 4000;
const MAX_NEGATIVE = 2000;
const MAX_NOTE = 200;
const MAX_TITLE = 60;
const MAX_TAGS = 120;
const MAX_AUTHOR = 32;
const MAX_RACE = 80;
const MAX_MODEL = 120;

const cors = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS"
};

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { ...cors, "Content-Type": "application/json" }
  });
}

function fail(code: string, status = 400, extra: Record<string, unknown> = {}) {
  return json({ ok: false, error: code, ...extra }, status);
}

function dbHeaders() {
  return {
    apikey: SERVICE_KEY,
    Authorization: `Bearer ${SERVICE_KEY}`,
    "Content-Type": "application/json"
  };
}

async function countRows(query: string): Promise<number> {
  const qs = query ? `${query}&select=id` : "select=id";
  const res = await fetch(`${SUPABASE_URL}/rest/v1/portraits?${qs}`, {
    method: "HEAD",
    headers: { ...dbHeaders(), Prefer: "count=exact" }
  });
  if (!res.ok) throw new Error(`count ${res.status}`);
  const range = res.headers.get("content-range") || "0-0/0";
  return Number(range.split("/")[1] || "0");
}

async function hmacHex(value: string): Promise<string> {
  const key = await crypto.subtle.importKey(
    "raw",
    new TextEncoder().encode(STEAM_HASH_SECRET),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"]
  );
  const sig = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(value));
  return Array.from(new Uint8Array(sig)).map(b => b.toString(16).padStart(2, "0")).join("");
}

async function sha256Hex(value: string): Promise<string> {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(value));
  return Array.from(new Uint8Array(digest)).map(b => b.toString(16).padStart(2, "0")).join("");
}

function decodeBase64(value: string): Uint8Array {
  const clean = value.replace(/^data:[^,]+,/, "").replace(/\s+/g, "");
  const bin = atob(clean);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  return bytes;
}

function toBase64(bytes: Uint8Array): string {
  let bin = "";
  const chunk = 0x8000;
  for (let i = 0; i < bytes.length; i += chunk) {
    bin += String.fromCharCode(...bytes.subarray(i, i + chunk));
  }
  return btoa(bin);
}

function isJpeg(bytes: Uint8Array): boolean {
  return bytes.length > 4 && bytes[0] === 0xff && bytes[1] === 0xd8 && bytes[2] === 0xff;
}

// PNG 签名：89 50 4E 47 0D 0A 1A 0A
function isPng(bytes: Uint8Array): boolean {
  return bytes.length > 8 && bytes[0] === 0x89 && bytes[1] === 0x50 && bytes[2] === 0x4e && bytes[3] === 0x47;
}

function imageExt(bytes: Uint8Array): string {
  if (isJpeg(bytes)) return "jpg";
  if (isPng(bytes)) return "png";
  return "";
}

function text(value: unknown, max: number): string {
  if (typeof value !== "string") return "";
  return value.replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f]/g, "").trim().slice(0, max);
}

async function gh(path: string, init: RequestInit = {}): Promise<Response> {
  const res = await fetch(`https://api.github.com${path}`, {
    ...init,
    headers: {
      Authorization: `Bearer ${GITHUB_TOKEN}`,
      Accept: "application/vnd.github+json",
      "User-Agent": "RimAiVinci-Cloud-Upload",
      "Content-Type": "application/json",
      ...(init.headers || {})
    }
  });
  if (!res.ok) {
    const body = (await res.text()).slice(0, 300);
    throw new Error(`GitHub ${init.method || "GET"} ${path} -> ${res.status} ${body}`);
  }
  return res;
}

async function commitFiles(files: Array<{ path: string; bytes: Uint8Array }>, message: string) {
  const ref = await (await gh(`/repos/${GITHUB_REPO}/git/ref/heads/${GITHUB_BRANCH}`)).json();
  const headSha = ref.object.sha as string;
  const headCommit = await (await gh(`/repos/${GITHUB_REPO}/git/commits/${headSha}`)).json();
  const baseTree = headCommit.tree.sha as string;

  const tree = [];
  for (const file of files) {
    const blob = await (await gh(`/repos/${GITHUB_REPO}/git/blobs`, {
      method: "POST",
      body: JSON.stringify({ content: toBase64(file.bytes), encoding: "base64" })
    })).json();
    tree.push({ path: file.path, mode: "100644", type: "blob", sha: blob.sha });
  }

  const newTree = await (await gh(`/repos/${GITHUB_REPO}/git/trees`, {
    method: "POST",
    body: JSON.stringify({ base_tree: baseTree, tree })
  })).json();

  const commit = await (await gh(`/repos/${GITHUB_REPO}/git/commits`, {
    method: "POST",
    body: JSON.stringify({ message, tree: newTree.sha, parents: [headSha] })
  })).json();

  await gh(`/repos/${GITHUB_REPO}/git/refs/heads/${GITHUB_BRANCH}`, {
    method: "PATCH",
    body: JSON.stringify({ sha: commit.sha, force: false })
  });
}

async function refreshIndex() {
  try {
    await gh(`/repos/${GITHUB_REPO}/actions/workflows/update-index.yml/dispatches`, {
      method: "POST",
      body: JSON.stringify({ ref: GITHUB_BRANCH })
    });
  } catch (err) {
    console.warn("workflow_dispatch failed:", (err as Error).message);
  }
}

Deno.serve(async (req) => {
  if (req.method === "OPTIONS") return new Response("ok", { headers: cors });
  if (req.method !== "POST") return fail("method_not_allowed", 405);

  if (!SUPABASE_URL || !SERVICE_KEY || !GITHUB_TOKEN || !STEAM_HASH_SECRET) {
    console.error("Server is missing required secrets.");
    return fail("server_misconfigured", 500);
  }

  let body: Record<string, unknown>;
  try {
    body = await req.json();
  } catch {
    return fail("invalid_json", 400);
  }

  const steamId64 = text(body.steam_id64, 20);
  if (!/^\d{17}$/.test(steamId64)) return fail("bad_steam_id", 400);

  const prompt = text(body.prompt, MAX_PROMPT);
  if (!prompt) return fail("prompt_required", 400);

  const isOriginal = body.is_original !== false;
  const note = text(body.note, MAX_NOTE);
  if (!isOriginal && !note) return fail("note_required_for_repost", 400);

  const thumbB64 = typeof body.thumb_b64 === "string" ? body.thumb_b64 : "";
  const previewB64 = typeof body.preview_b64 === "string" ? body.preview_b64 : "";
  if (!thumbB64 || !previewB64) return fail("image_required", 400);

  let thumb: Uint8Array;
  let preview: Uint8Array;
  try {
    thumb = decodeBase64(thumbB64);
    preview = decodeBase64(previewB64);
  } catch {
    return fail("bad_base64", 400);
  }
  const thumbExt = imageExt(thumb);
  const previewExt = imageExt(preview);
  if (!thumbExt || !previewExt) return fail("not_jpeg", 400);
  if (thumb.length > MAX_THUMB_BYTES) return fail("thumb_too_large", 413);
  if (preview.length > MAX_PREVIEW_BYTES) return fail("preview_too_large", 413);

  const authorHash = await hmacHex(steamId64);

  const banRes = await fetch(
    `${SUPABASE_URL}/rest/v1/banned_users?steam_id64=eq.${encodeURIComponent(steamId64)}&select=steam_id64`,
    { headers: dbHeaders() }
  );
  if (!banRes.ok) return fail("db_error", 500);
  const bans = await banRes.json();
  if (Array.isArray(bans) && bans.length > 0) return fail("banned", 403);

  const wlRes = await fetch(
    `${SUPABASE_URL}/rest/v1/whitelist?steam_id64=eq.${encodeURIComponent(steamId64)}&select=steam_id64`,
    { headers: dbHeaders() }
  );
  if (!wlRes.ok) return fail("db_error", 500);
  const whitelist = await wlRes.json();
  const isWhitelisted = Array.isArray(whitelist) && whitelist.length > 0;

  if (!isWhitelisted) {
    const today = new Date();
    today.setUTCHours(0, 0, 0, 0);
    const dayCount = await countRows(
      `author_steam_hash=eq.${authorHash}&created_at=gte.${encodeURIComponent(today.toISOString())}`
    );
    if (dayCount >= DAILY_LIMIT) return fail("daily_quota", 429, { limit: DAILY_LIMIT });
    const totalCount = await countRows(`author_steam_hash=eq.${authorHash}`);
    if (totalCount >= TOTAL_LIMIT) return fail("total_quota", 429, { limit: TOTAL_LIMIT });
  }

  const todayUtc = new Date();
  todayUtc.setUTCHours(0, 0, 0, 0);
  const globalDayCount = await countRows(
    `created_at=gte.${encodeURIComponent(todayUtc.toISOString())}`
  );
  if (globalDayCount >= GLOBAL_DAILY_LIMIT) return fail("global_quota", 429);
  const globalTotalCount = await countRows("");
  if (globalTotalCount >= GLOBAL_TOTAL_LIMIT) return fail("library_full", 429);

  const provider = text(body.provider, MAX_MODEL);
  const model = text(body.model, MAX_MODEL);
  const mode = Number(body.mode) === 1 ? 1 : 0;
  const i2iStrength = Math.max(0, Math.min(1, Number(body.i2i_strength) || 0));
  const promptHash = await sha256Hex(`${provider}|${model}|${prompt}`);

  const dupRes = await fetch(
    `${SUPABASE_URL}/rest/v1/portraits?author_steam_hash=eq.${authorHash}&prompt_hash=eq.${promptHash}&select=id`,
    { headers: dbHeaders() }
  );
  if (dupRes.ok) {
    const dups = await dupRes.json();
    if (Array.isArray(dups) && dups.length > 0) return fail("duplicate", 409);
  }

  const id = crypto.randomUUID();
  const thumbPath = `thumbs/${id}.${thumbExt}`;
  const previewPath = `previews/${id}.${previewExt}`;
  const entryPath = `entries/${id}.json`;
  const createdAt = new Date().toISOString();

  const entry = {
    v: 1,
    id,
    title: text(body.title, MAX_TITLE),
    author: text(body.author, MAX_AUTHOR),
    prompt,
    negative: text(body.negative, MAX_NEGATIVE),
    provider,
    model,
    style: text(body.style, 40),
    mode,
    i2i_strength: mode === 1 ? i2iStrength : null,
    pawn_type: [0, 1, 2].includes(Number(body.pawn_type)) ? Number(body.pawn_type) : 0,
    race: text(body.race, MAX_RACE),
    gender: text(body.gender, 20),
    state: Math.max(0, Math.min(9, Number(body.state) || 0)),
    tags: text(body.tags, MAX_TAGS),
    is_original: isOriginal,
    note,
    thumb_path: thumbPath,
    preview_path: previewPath,
    created_at: createdAt
  };

  const dbRow = {
    id,
    title: entry.title,
    author: entry.author,
    author_steam_hash: authorHash,
    prompt,
    negative: entry.negative,
    provider,
    model,
    style: entry.style,
    mode,
    i2i_strength: entry.i2i_strength,
    pawn_type: entry.pawn_type,
    race: entry.race,
    gender: entry.gender,
    state: entry.state,
    tags: entry.tags,
    is_original: isOriginal,
    note,
    thumb_path: thumbPath,
    preview_path: previewPath,
    prompt_hash: promptHash,
    is_active: false,
    created_at: createdAt,
    updated_at: createdAt
  };

  const insertRes = await fetch(`${SUPABASE_URL}/rest/v1/portraits`, {
    method: "POST",
    headers: { ...dbHeaders(), Prefer: "return=minimal" },
    body: JSON.stringify(dbRow)
  });
  if (!insertRes.ok) {
    const detail = (await insertRes.text()).slice(0, 300);
    if (insertRes.status === 409) return fail("duplicate", 409);
    console.error("insert failed:", insertRes.status, detail);
    return fail("db_error", 500);
  }

  try {
    await commitFiles(
      [
        { path: thumbPath, bytes: thumb },
        { path: previewPath, bytes: preview },
        { path: entryPath, bytes: new TextEncoder().encode(JSON.stringify(entry, null, 2)) }
      ],
      `feat: add portrait ${id}`
    );
  } catch (err) {
    console.error("github commit failed:", (err as Error).message);
    return fail("storage_error", 502);
  }

  const activateRes = await fetch(`${SUPABASE_URL}/rest/v1/portraits?id=eq.${id}`, {
    method: "PATCH",
    headers: { ...dbHeaders(), Prefer: "return=minimal" },
    body: JSON.stringify({ is_active: true })
  });
  if (!activateRes.ok) {
    console.error("activate failed:", activateRes.status);
    return fail("db_error", 500);
  }

  await refreshIndex();

  return json({
    ok: true,
    id,
    thumb_path: thumbPath,
    preview_path: previewPath,
    entry_path: entryPath,
    created_at: createdAt
  });
});
