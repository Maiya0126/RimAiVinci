/**
 * RimAiVinci cloud portrait report.
 * A trigger counts reports and hides a portrait after 3 valid reports.
 */

const SUPABASE_URL = (Deno.env.get("SUPABASE_URL") || "").replace(/\/+$/, "");
const SERVICE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") || "";
const STEAM_HASH_SECRET = Deno.env.get("STEAM_HASH_SECRET") || "";

const REASONS = ["nsfw", "gore", "copyright", "spam", "other"];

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
  const reason = typeof body.reason === "string" ? body.reason.trim() : "other";
  const note = typeof body.note === "string" ? body.note.trim().slice(0, 200) : "";

  if (!/^\d{17}$/.test(steamId64)) return json({ ok: false, error: "bad_steam_id" }, 400);
  if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(portraitId)) {
    return json({ ok: false, error: "bad_portrait_id" }, 400);
  }
  if (!REASONS.includes(reason)) return json({ ok: false, error: "bad_reason" }, 400);

  const check = await fetch(
    `${SUPABASE_URL}/rest/v1/portraits?id=eq.${portraitId}&is_active=eq.true&select=id`,
    { headers: { apikey: SERVICE_KEY, Authorization: `Bearer ${SERVICE_KEY}` } }
  );
  if (!check.ok) return json({ ok: false, error: "db_error" }, 500);
  const rows = await check.json();
  if (!Array.isArray(rows) || rows.length === 0) {
    return json({ ok: false, error: "not_found_or_hidden" }, 404);
  }

  const reporterHash = await hmacHex(steamId64);

  const res = await fetch(`${SUPABASE_URL}/rest/v1/portrait_reports`, {
    method: "POST",
    headers: {
      apikey: SERVICE_KEY,
      Authorization: `Bearer ${SERVICE_KEY}`,
      "Content-Type": "application/json",
      Prefer: "return=minimal"
    },
    body: JSON.stringify({
      portrait_id: portraitId,
      reporter_hash: reporterHash,
      reason,
      note
    })
  });

  if (res.status === 409) return json({ ok: true, duplicate: true });
  if (!res.ok) {
    console.error("report insert failed:", res.status, (await res.text()).slice(0, 300));
    return json({ ok: false, error: "db_error" }, 500);
  }

  return json({ ok: true });
});
