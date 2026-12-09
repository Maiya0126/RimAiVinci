/**
 * RimAiVinci cloud portrait interaction: like / unlike / download / apply / delete.
 * Counters are recalculated by the rav_record_interaction RPC.
 * delete removes the entry files from GitHub, hides the row and refreshes the index.
 */

const SUPABASE_URL = (Deno.env.get("SUPABASE_URL") || "").replace(/\/+$/, "");
const SERVICE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") || "";
const STEAM_HASH_SECRET = Deno.env.get("STEAM_HASH_SECRET") || "";
const GITHUB_TOKEN = Deno.env.get("GITHUB_TOKEN") || "";
const GITHUB_REPO = Deno.env.get("GITHUB_REPO") || "Maiya0126/RimAiVinci-Portraits";
const GITHUB_BRANCH = Deno.env.get("GITHUB_BRANCH") || "main";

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

function dbHeaders() {
  return {
    apikey: SERVICE_KEY,
    Authorization: `Bearer ${SERVICE_KEY}`,
    "Content-Type": "application/json"
  };
}

function ghHeaders() {
  return {
    Authorization: `Bearer ${GITHUB_TOKEN}`,
    Accept: "application/vnd.github+json",
    "User-Agent": "RimAiVinci-Cloud-Interact",
    "Content-Type": "application/json"
  };
}

function gh(path: string, init: RequestInit = {}) {
  return fetch(`https://api.github.com${path}`, { ...init, headers: { ...ghHeaders(), ...(init.headers || {}) } });
}

// 先确认文件存在，再用 git trees 一次性删除，避免逐个提交产生的多次 commit。
async function deleteFiles(paths: string[], message: string) {
  const existing: string[] = [];
  for (const path of paths) {
    if (!path) continue;
    const res = await gh(`/repos/${GITHUB_REPO}/contents/${encodeURIComponent(path).replace(/%2F/g, "/")}?ref=${GITHUB_BRANCH}`);
    if (res.status === 404) continue;
    if (!res.ok) throw new Error(`contents ${path} failed: ${res.status}`);
    existing.push(path);
  }
  if (existing.length === 0) return;

  const ref = await (await gh(`/repos/${GITHUB_REPO}/git/ref/heads/${GITHUB_BRANCH}`)).json();
  const headSha = ref.object.sha as string;
  const headCommit = await (await gh(`/repos/${GITHUB_REPO}/git/commits/${headSha}`)).json();
  const baseTree = headCommit.tree.sha as string;

  const tree = existing.map(path => ({ path, mode: "100644", type: "blob", sha: null }));
  const newTree = await (await gh(`/repos/${GITHUB_REPO}/git/trees`, {
    method: "POST",
    body: JSON.stringify({ base_tree: baseTree, tree })
  })).json();
  if (!newTree.sha) throw new Error("tree create failed");

  const commit = await (await gh(`/repos/${GITHUB_REPO}/git/commits`, {
    method: "POST",
    body: JSON.stringify({ message, tree: newTree.sha, parents: [headSha] })
  })).json();
  if (!commit.sha) throw new Error("commit create failed");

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
  if (req.method !== "POST") return json({ ok: false, error: "method_not_allowed" }, 405);

  if (!SUPABASE_URL || !SERVICE_KEY || !STEAM_HASH_SECRET) {
    return json({ ok: false, error: "server_misconfigured" }, 500);
  }

  let body: Record<string, unknown>;
  try {
    body = await req.json();
  } catch {
    return json({ ok: false, error: "invalid_json" }, 400);
  }

  const steamId64 = typeof body.steam_id64 === "string" ? body.steam_id64.trim() : "";
  const portraitId = typeof body.portrait_id === "string" ? body.portrait_id.trim() : "";
  const action = typeof body.action === "string" ? body.action.trim() : "";

  if (!/^\d{17}$/.test(steamId64)) return json({ ok: false, error: "bad_steam_id" }, 400);
  if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(portraitId)) {
    return json({ ok: false, error: "bad_portrait_id" }, 400);
  }
  if (!["like", "unlike", "download", "apply", "delete"].includes(action)) {
    return json({ ok: false, error: "bad_action" }, 400);
  }

  const hash = await hmacHex(steamId64);

  if (action === "delete") {
    if (!GITHUB_TOKEN) return json({ ok: false, error: "server_misconfigured" }, 500);

    const rowRes = await fetch(
      `${SUPABASE_URL}/rest/v1/portraits?id=eq.${portraitId}&select=id,author_steam_hash,thumb_path,preview_path,is_active&limit=1`,
      { headers: dbHeaders() }
    );
    if (!rowRes.ok) {
      console.error("delete row query failed:", rowRes.status);
      return json({ ok: false, error: "db_error" }, 500);
    }
    const rows = await rowRes.json();
    const row = Array.isArray(rows) && rows.length > 0 ? rows[0] : null;
    if (!row || row.is_active !== true) return json({ ok: false, error: "not_found_or_hidden" }, 404);
    if (row.author_steam_hash !== hash) return json({ ok: false, error: "not_owner" }, 403);

    try {
      await deleteFiles(
        [row.thumb_path, row.preview_path, `entries/${portraitId}.json`],
        `chore: delete portrait ${portraitId}`
      );
    } catch (err) {
      console.error("github delete failed:", (err as Error).message);
      return json({ ok: false, error: "storage_error" }, 502);
    }

    const hideRes = await fetch(`${SUPABASE_URL}/rest/v1/portraits?id=eq.${portraitId}`, {
      method: "PATCH",
      headers: { ...dbHeaders(), Prefer: "return=minimal" },
      body: JSON.stringify({ is_active: false, files_removed: true, updated_at: new Date().toISOString() })
    });
    if (!hideRes.ok) {
      console.error("hide row failed:", hideRes.status);
      return json({ ok: false, error: "db_error" }, 500);
    }

    await refreshIndex();
    return json({ ok: true, action: "delete" });
  }

  const res = await fetch(`${SUPABASE_URL}/rest/v1/rpc/rav_record_interaction`, {
    method: "POST",
    headers: {
      apikey: SERVICE_KEY,
      Authorization: `Bearer ${SERVICE_KEY}`,
      "Content-Type": "application/json"
    },
    body: JSON.stringify({ p_id: portraitId, p_hash: hash, p_action: action })
  });

  if (!res.ok) {
    console.error("rpc failed:", res.status, (await res.text()).slice(0, 300));
    return json({ ok: false, error: "db_error" }, 500);
  }

  const recorded = await res.json();
  if (recorded !== true) return json({ ok: false, error: "not_found_or_hidden" }, 404);

  return json({ ok: true, action });
});
