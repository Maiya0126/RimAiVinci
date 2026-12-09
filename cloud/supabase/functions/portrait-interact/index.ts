/**
 * RimAiVinci cloud portrait interaction: like / unlike / download / apply.
 * Counters are recalculated by the rav_record_interaction RPC.
 */

const SUPABASE_URL = (Deno.env.get("SUPABASE_URL") || "").replace(/\/+$/, "");
const SERVICE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") || "";
const STEAM_HASH_SECRET = Deno.env.get("STEAM_HASH_SECRET") || "";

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
  if (!["like", "unlike", "download", "apply"].includes(action)) {
    return json({ ok: false, error: "bad_action" }, 400);
  }

  const hash = await hmacHex(steamId64);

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
