// Muslim Prayer Times — control panel (single Cloudflare Worker, plain JS, no build step).
//
// Public:
//   GET  /catalog.json      announcements + playerCategories (app merges with its catalog)
//   POST /api/telemetry     anonymous install/heartbeat/player/crash events
// Admin (login required, password from env secret PANEL_PASSWORD):
//   GET  /                  panel UI (single page)
//   POST /api/login         { password } -> HMAC session cookie (secret SESSION_SECRET)
//   POST /api/logout
//   GET  /api/me
//   GET  /api/admin/stats
//   GET|PUT|POST          /api/admin/announcements        DELETE /api/admin/announcements/:id
//   GET|PUT|POST          /api/admin/player-categories    DELETE /api/admin/player-categories/:id
//
// No secrets in code: PANEL_PASSWORD and SESSION_SECRET are Worker secrets.
// No personal data: telemetry stores only a random installId plus
// version/language/country/city the app itself reports.

const MAX_TELEMETRY_BYTES = 16 * 1024;
const MAX_ADMIN_BYTES = 512 * 1024;
const SESSION_COOKIE = "mpt_panel_session";
const SESSION_TTL_SEC = 7 * 24 * 60 * 60;
const TELEMETRY_EVENTS = new Set(["install", "heartbeat", "player", "crash"]);
const LANG_KEYS = ["en", "bn", "ar", "tr"];

// ---------------------------------------------------------------- helpers

function json(data, status = 200, extraHeaders = {}) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store", ...extraHeaders },
  });
}

function nowIso() {
  return new Date().toISOString();
}

function str(value, max = 500) {
  if (typeof value !== "string") return "";
  return value.trim().slice(0, max);
}

function optStr(value, max = 500) {
  const s = str(value, max);
  return s === "" ? null : s;
}

function strArray(value, maxItems = 100, maxLen = 120) {
  if (!Array.isArray(value)) return [];
  const out = [];
  for (const item of value.slice(0, maxItems)) {
    const s = str(item, maxLen);
    if (s && !out.includes(s)) out.push(s);
  }
  return out;
}

function langMap(value) {
  const out = {};
  if (value && typeof value === "object" && !Array.isArray(value)) {
    for (const key of LANG_KEYS) {
      const s = str(value[key], 2000);
      if (s) out[key] = s;
    }
    // Keep any other short language code the admin sends (e.g. "ur", "hi").
    for (const [key, val] of Object.entries(value)) {
      if (/^[a-z]{2,3}(-[A-Za-z]{2,4})?$/.test(key) && !(key in out)) {
        const s = str(val, 2000);
        if (s) out[key] = s;
      }
    }
  }
  return out;
}

function intOr(value, fallback = 0) {
  const n = Number(value);
  return Number.isFinite(n) ? Math.trunc(n) : fallback;
}

function httpUrl(value) {
  const s = str(value, 2000);
  if (!s) return "";
  try {
    const u = new URL(s);
    return u.protocol === "https:" || u.protocol === "http:" ? s : "";
  } catch {
    return "";
  }
}

function isoDateOrEmpty(value) {
  const s = str(value, 64);
  if (!s) return "";
  const d = new Date(s);
  return Number.isNaN(d.getTime()) ? "" : s;
}

function slug(value) {
  return str(value, 120).replace(/[^A-Za-z0-9._-]/g, "-").replace(/^-+|-+$/g, "");
}

async function sha256Hex(text) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text));
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

function base64Url(bytes) {
  let bin = "";
  for (const b of bytes) bin += String.fromCharCode(b);
  return btoa(bin).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

async function hmacBase64Url(secret, message) {
  const key = await crypto.subtle.importKey(
    "raw", new TextEncoder().encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"],
  );
  const sig = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(message));
  return base64Url(new Uint8Array(sig));
}

// Constant-time comparison over equal-length hex digests.
function timingSafeEqual(a, b) {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return diff === 0;
}

async function readJsonBody(request, maxBytes) {
  const declared = Number(request.headers.get("Content-Length") || 0);
  if (declared > maxBytes) return { error: "payload-too-large", status: 413 };
  const text = await request.text();
  if (text.length > maxBytes) return { error: "payload-too-large", status: 413 };
  if (!text.trim()) return { value: {} };
  try {
    return { value: JSON.parse(text) };
  } catch {
    return { error: "invalid-json", status: 400 };
  }
}

// ---------------------------------------------------------------- session

async function makeSessionCookie(env) {
  const exp = Math.floor(Date.now() / 1000) + SESSION_TTL_SEC;
  const payload = `v1.${exp}`;
  const sig = await hmacBase64Url(env.SESSION_SECRET, payload);
  return `${SESSION_COOKIE}=${payload}.${sig}; Path=/; Max-Age=${SESSION_TTL_SEC}; HttpOnly; Secure; SameSite=Strict`;
}

async function isAuthenticated(request, env) {
  if (!env.SESSION_SECRET || !env.PANEL_PASSWORD) return false;
  const cookie = request.headers.get("Cookie") || "";
  const match = cookie.split(";").map((c) => c.trim()).find((c) => c.startsWith(`${SESSION_COOKIE}=`));
  if (!match) return false;
  const token = match.slice(SESSION_COOKIE.length + 1);
  const parts = token.split(".");
  if (parts.length !== 3 || parts[0] !== "v1") return false;
  const exp = Number(parts[1]);
  if (!Number.isFinite(exp) || exp < Math.floor(Date.now() / 1000)) return false;
  const expected = await hmacBase64Url(env.SESSION_SECRET, `v1.${parts[1]}`);
  return timingSafeEqual(expected, parts[2]);
}

// ---------------------------------------------------------------- content store

async function getContent(env, key) {
  const row = await env.DB.prepare("SELECT value, updated_at FROM content WHERE key = ?").bind(key).first();
  if (!row) return { value: [], updatedAt: null };
  try {
    const parsed = JSON.parse(row.value);
    return { value: Array.isArray(parsed) ? parsed : [], updatedAt: row.updated_at };
  } catch {
    return { value: [], updatedAt: row.updated_at };
  }
}

async function setContent(env, key, value) {
  await env.DB.prepare(
    "INSERT INTO content (key, value, updated_at) VALUES (?, ?, ?) " +
    "ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at",
  ).bind(key, JSON.stringify(value), nowIso()).run();
}

// ---------------------------------------------------------------- validation / normalisation
// Output shapes match catalog/catalog.json exactly (docs/announcements.md,
// docs/player-sources.md). Targeting (countries/cities/languages, empty = all)
// exists on announcements and on player category / reciter / item.

function normalizeAnnouncement(raw) {
  if (!raw || typeof raw !== "object") return null;
  const id = slug(raw.id);
  if (!id) return null;
  return {
    id,
    type: raw.type === "notification" ? "notification" : "banner",
    order: intOr(raw.order, 0),
    titles: langMap(raw.titles),
    bodies: langMap(raw.bodies),
    image: httpUrl(raw.image),
    buttonLabels: langMap(raw.buttonLabels),
    link: httpUrl(raw.link),
    startsAt: isoDateOrEmpty(raw.startsAt),
    endsAt: isoDateOrEmpty(raw.endsAt),
    countries: strArray(raw.countries, 250, 8).map((c) => c.toUpperCase()),
    cities: strArray(raw.cities, 250, 120),
    languages: strArray(raw.languages, 50, 12).map((l) => l.toLowerCase()),
  };
}

function targeting(raw) {
  return {
    countries: strArray(raw.countries, 250, 8).map((c) => c.toUpperCase()),
    cities: strArray(raw.cities, 250, 120),
    languages: strArray(raw.languages, 50, 12).map((l) => l.toLowerCase()),
  };
}

function normalizeReciter(raw) {
  if (!raw || typeof raw !== "object") return null;
  const id = slug(raw.id);
  if (!id) return null;
  return {
    id,
    names: langMap(raw.names),
    urlTemplate: httpUrl(raw.urlTemplate),
    credit: str(raw.credit, 1000),
    license: str(raw.license, 1000),
    ...targeting(raw),
  };
}

function normalizeItem(raw) {
  if (!raw || typeof raw !== "object") return null;
  const id = slug(raw.id);
  if (!id) return null;
  const titles = langMap(raw.titles && Object.keys(raw.titles).length ? raw.titles : raw.names);
  return {
    id,
    titles,
    names: titles,
    artist: str(raw.artist, 300),
    file: httpUrl(raw.file),
    credit: str(raw.credit, 1000),
    license: str(raw.license, 1000),
    ...targeting(raw),
  };
}

function normalizeCategory(raw) {
  if (!raw || typeof raw !== "object") return null;
  const id = slug(raw.id);
  if (!id) return null;
  const reciters = (Array.isArray(raw.reciters) ? raw.reciters : []).map(normalizeReciter).filter(Boolean);
  const items = (Array.isArray(raw.items) ? raw.items : []).map(normalizeItem).filter(Boolean);
  return {
    id,
    kind: raw.kind === "quran" ? "quran" : "audio-list",
    order: intOr(raw.order, 0),
    names: langMap(raw.names),
    reciters,
    items,
    ...targeting(raw),
  };
}

function normalizeList(raw, normalize) {
  if (!Array.isArray(raw)) return null;
  const seen = new Set();
  const out = [];
  for (const entry of raw) {
    const item = normalize(entry);
    if (item && !seen.has(item.id)) {
      seen.add(item.id);
      out.push(item);
    }
  }
  out.sort((a, b) => a.order - b.order || a.id.localeCompare(b.id));
  return out;
}

// ---------------------------------------------------------------- public endpoints

async function handleCatalog(request, env) {
  const [announcements, playerCategories] = await Promise.all([
    getContent(env, "announcements"),
    getContent(env, "playerCategories"),
  ]);
  const updated = [announcements.updatedAt, playerCategories.updatedAt]
    .filter((t) => t && !t.startsWith("1970-")).sort().pop();
  const doc = {
    version: 1,
    updated: (updated || nowIso()).slice(0, 10),
    sounds: [],
    languages: [],
    playerCategories: playerCategories.value,
    announcements: announcements.value,
  };
  const body = JSON.stringify(doc);
  const etag = `"${await sha256Hex(body)}"`;
  const headers = {
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    ETag: etag,
    "Access-Control-Allow-Origin": "*",
  };
  const ifNoneMatch = request.headers.get("If-None-Match");
  if (ifNoneMatch && ifNoneMatch.split(",").map((t) => t.trim()).includes(etag)) {
    return new Response(null, { status: 304, headers });
  }
  return new Response(body, { status: 200, headers });
}

async function handleTelemetry(request, env) {
  const { value, error, status } = await readJsonBody(request, MAX_TELEMETRY_BYTES);
  if (error) return json({ ok: false, error }, status);
  const body = value && typeof value === "object" ? value : {};

  const installId = str(body.installId, 128);
  if (!/^[A-Za-z0-9_-]{8,128}$/.test(installId)) {
    return json({ ok: false, error: "invalid-installId" }, 400);
  }
  const event = str(body.event, 32);
  if (!TELEMETRY_EVENTS.has(event)) return json({ ok: false, error: "invalid-event" }, 400);

  const version = optStr(body.version, 40);
  const language = optStr(body.language, 12);
  const country = optStr(body.country, 8)?.toUpperCase() ?? null;
  const city = optStr(body.city, 120);
  const data = body.data && typeof body.data === "object" && !Array.isArray(body.data) ? body.data : {};
  const dataJson = JSON.stringify(data).slice(0, 8000);
  const ts = nowIso();

  // Simple rate limit: at most 60 events per install per minute.
  const recent = await env.DB.prepare(
    "SELECT COUNT(*) AS n FROM events WHERE install_id = ? AND created_at >= ?",
  ).bind(installId, new Date(Date.now() - 60_000).toISOString()).first();
  if (recent && recent.n >= 60) return json({ ok: false, error: "rate-limited" }, 429);

  const statements = [
    env.DB.prepare(
      "INSERT INTO installs (install_id, first_seen, last_seen, version, language, country, city, event_count) " +
      "VALUES (?, ?, ?, ?, ?, ?, ?, 1) " +
      "ON CONFLICT(install_id) DO UPDATE SET last_seen = excluded.last_seen, " +
      "version = COALESCE(excluded.version, installs.version), " +
      "language = COALESCE(excluded.language, installs.language), " +
      "country = COALESCE(excluded.country, installs.country), " +
      "city = COALESCE(excluded.city, installs.city), " +
      "event_count = installs.event_count + 1",
    ).bind(installId, ts, ts, version, language, country, city),
    env.DB.prepare(
      "INSERT INTO events (install_id, event, version, language, country, city, data, created_at) " +
      "VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
    ).bind(installId, event, version, language, country, city, dataJson, ts),
  ];
  if (event === "crash") {
    statements.push(env.DB.prepare(
      "INSERT INTO crashes (install_id, version, language, country, city, message, stack, data, created_at) " +
      "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
    ).bind(
      installId, version, language, country, city,
      optStr(data.message, 1000), optStr(data.stack, 6000), dataJson, ts,
    ));
  }
  await env.DB.batch(statements);
  return json({ ok: true }, 202);
}

// ---------------------------------------------------------------- admin endpoints

async function handleLogin(request, env) {
  if (!env.PANEL_PASSWORD || !env.SESSION_SECRET) {
    return json({ ok: false, error: "panel-not-configured" }, 500);
  }
  const { value, error, status } = await readJsonBody(request, 4096);
  if (error) return json({ ok: false, error }, status);
  const given = typeof value?.password === "string" ? value.password : "";
  const [givenHash, realHash] = await Promise.all([sha256Hex(given), sha256Hex(env.PANEL_PASSWORD)]);
  if (!given || !timingSafeEqual(givenHash, realHash)) {
    return json({ ok: false, error: "wrong-password" }, 401);
  }
  return json({ ok: true }, 200, { "Set-Cookie": await makeSessionCookie(env) });
}

async function rows(env, sql, ...binds) {
  const result = await env.DB.prepare(sql).bind(...binds).all();
  return result.results || [];
}

async function handleStats(env) {
  const now = Date.now();
  const iso = (msAgo) => new Date(now - msAgo).toISOString();
  const MIN = 60_000, HOUR = 60 * MIN, DAY = 24 * HOUR;

  const [totals] = await rows(env,
    "SELECT COUNT(*) AS installs, " +
    "SUM(CASE WHEN last_seen >= ? THEN 1 ELSE 0 END) AS active5m, " +
    "SUM(CASE WHEN last_seen >= ? THEN 1 ELSE 0 END) AS active24h, " +
    "SUM(CASE WHEN first_seen >= ? THEN 1 ELSE 0 END) AS new24h, " +
    "SUM(CASE WHEN first_seen >= ? THEN 1 ELSE 0 END) AS new7d " +
    "FROM installs",
    iso(5 * MIN), iso(DAY), iso(DAY), iso(7 * DAY));

  const [eventTotals] = await rows(env,
    "SELECT COUNT(*) AS events24h, " +
    "SUM(CASE WHEN event = 'player' THEN 1 ELSE 0 END) AS player24h, " +
    "SUM(CASE WHEN event = 'crash' THEN 1 ELSE 0 END) AS crashes24h " +
    "FROM events WHERE created_at >= ?", iso(DAY));

  const byCountry = await rows(env,
    "SELECT COALESCE(country, '??') AS country, COUNT(*) AS users, " +
    "SUM(CASE WHEN last_seen >= ? THEN 1 ELSE 0 END) AS active5m " +
    "FROM installs GROUP BY country ORDER BY users DESC LIMIT 50", iso(5 * MIN));
  const byCity = await rows(env,
    "SELECT COALESCE(country, '??') AS country, COALESCE(city, '-') AS city, COUNT(*) AS users, " +
    "SUM(CASE WHEN last_seen >= ? THEN 1 ELSE 0 END) AS active5m " +
    "FROM installs GROUP BY country, city ORDER BY users DESC LIMIT 50", iso(5 * MIN));
  const byVersion = await rows(env,
    "SELECT COALESCE(version, '-') AS version, COUNT(*) AS users FROM installs " +
    "GROUP BY version ORDER BY users DESC LIMIT 30");
  const byLanguage = await rows(env,
    "SELECT COALESCE(language, '-') AS language, COUNT(*) AS users FROM installs " +
    "GROUP BY language ORDER BY users DESC LIMIT 30");

  const hourlyRaw = await rows(env,
    "SELECT substr(created_at, 1, 13) AS hour, COUNT(*) AS events, COUNT(DISTINCT install_id) AS users " +
    "FROM events WHERE created_at >= ? GROUP BY hour ORDER BY hour", iso(24 * HOUR));
  const hourlyMap = new Map(hourlyRaw.map((r) => [r.hour, r]));
  const hourly = [];
  for (let i = 23; i >= 0; i--) {
    const key = new Date(now - i * HOUR).toISOString().slice(0, 13);
    const r = hourlyMap.get(key);
    hourly.push({ hour: `${key}:00Z`, events: r?.events || 0, users: r?.users || 0 });
  }

  const dailyRaw = await rows(env,
    "SELECT substr(created_at, 1, 10) AS day, COUNT(*) AS events, COUNT(DISTINCT install_id) AS users " +
    "FROM events WHERE created_at >= ? GROUP BY day ORDER BY day", iso(30 * DAY));
  const dailyMap = new Map(dailyRaw.map((r) => [r.day, r]));
  const daily = [];
  for (let i = 29; i >= 0; i--) {
    const key = new Date(now - i * DAY).toISOString().slice(0, 10);
    const r = dailyMap.get(key);
    daily.push({ day: key, events: r?.events || 0, users: r?.users || 0 });
  }

  // Player usage: app sends data {categoryId, reciterId, surah, itemId, action}.
  const playerByReciter = await rows(env,
    "SELECT COALESCE(json_extract(data, '$.reciterId'), '-') AS reciter, COUNT(*) AS plays " +
    "FROM events WHERE event = 'player' AND created_at >= ? GROUP BY reciter ORDER BY plays DESC LIMIT 30",
    iso(30 * DAY));
  const playerBySurah = await rows(env,
    "SELECT COALESCE(CAST(json_extract(data, '$.surah') AS TEXT), '-') AS surah, COUNT(*) AS plays " +
    "FROM events WHERE event = 'player' AND created_at >= ? GROUP BY surah ORDER BY plays DESC LIMIT 30",
    iso(30 * DAY));
  const playerByItem = await rows(env,
    "SELECT COALESCE(json_extract(data, '$.categoryId'), '-') AS category, " +
    "COALESCE(json_extract(data, '$.itemId'), '-') AS item, COUNT(*) AS plays " +
    "FROM events WHERE event = 'player' AND created_at >= ? GROUP BY category, item ORDER BY plays DESC LIMIT 30",
    iso(30 * DAY));

  const crashes = await rows(env,
    "SELECT id, version, language, country, city, message, stack, created_at " +
    "FROM crashes ORDER BY id DESC LIMIT 50");
  const [crashTotals] = await rows(env,
    "SELECT COUNT(*) AS total, SUM(CASE WHEN created_at >= ? THEN 1 ELSE 0 END) AS last7d FROM crashes",
    iso(7 * DAY));

  return json({
    ok: true,
    generatedAt: nowIso(),
    totals: {
      installs: totals?.installs || 0,
      active5m: totals?.active5m || 0,
      active24h: totals?.active24h || 0,
      new24h: totals?.new24h || 0,
      new7d: totals?.new7d || 0,
      events24h: eventTotals?.events24h || 0,
      player24h: eventTotals?.player24h || 0,
      crashes24h: eventTotals?.crashes24h || 0,
      crashesTotal: crashTotals?.total || 0,
      crashes7d: crashTotals?.last7d || 0,
    },
    byCountry, byCity, byVersion, byLanguage,
    hourly, daily,
    player: { byReciter: playerByReciter, bySurah: playerBySurah, byItem: playerByItem },
    crashes,
  });
}

async function handleContentCrud(request, env, key, normalize, pathname) {
  const base = key === "announcements" ? "/api/admin/announcements" : "/api/admin/player-categories";

  if (request.method === "GET" && pathname === base) {
    const { value, updatedAt } = await getContent(env, key);
    return json({ ok: true, items: value, updatedAt });
  }
  if (request.method === "PUT" && pathname === base) {
    const { value, error, status } = await readJsonBody(request, MAX_ADMIN_BYTES);
    if (error) return json({ ok: false, error }, status);
    const items = normalizeList(Array.isArray(value) ? value : value?.items, normalize);
    if (!items) return json({ ok: false, error: "expected-array" }, 400);
    await setContent(env, key, items);
    return json({ ok: true, items });
  }
  if (request.method === "POST" && pathname === base) {
    const { value, error, status } = await readJsonBody(request, MAX_ADMIN_BYTES);
    if (error) return json({ ok: false, error }, status);
    const item = normalize(value);
    if (!item) return json({ ok: false, error: "invalid-item-id" }, 400);
    const { value: current } = await getContent(env, key);
    const items = normalizeList([...current.filter((i) => i.id !== item.id), item], normalize);
    await setContent(env, key, items);
    return json({ ok: true, item, items });
  }
  if (request.method === "DELETE" && pathname.startsWith(`${base}/`)) {
    const id = slug(decodeURIComponent(pathname.slice(base.length + 1)));
    const { value: current } = await getContent(env, key);
    const items = current.filter((i) => i.id !== id);
    if (items.length === current.length) return json({ ok: false, error: "not-found" }, 404);
    await setContent(env, key, items);
    return json({ ok: true, items });
  }
  return json({ ok: false, error: "not-found" }, 404);
}

// ---------------------------------------------------------------- panel UI (single page)

const PANEL_HTML = String.raw`<!DOCTYPE html>
<html lang="bn">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex, nofollow">
<title>Muslim Prayer Times — Control Panel</title>
<style>
  :root { --green:#0D5C3F; --green-dark:#09452E; --green-soft:#E7F2EC; --ink:#17211C; --muted:#5C6B62;
          --line:#DCE6DF; --bg:#F4F7F5; --card:#FFFFFF; --danger:#B3261E; --radius:14px; }
  * { box-sizing:border-box; }
  body { margin:0; font-family:"Segoe UI", system-ui, -apple-system, sans-serif; background:var(--bg); color:var(--ink); }
  header { background:linear-gradient(135deg, var(--green), var(--green-dark)); color:#fff; padding:18px 24px;
           display:flex; align-items:center; gap:14px; flex-wrap:wrap; }
  header h1 { font-size:20px; margin:0; font-weight:650; }
  header .sub { opacity:.85; font-size:13px; }
  header .spacer { flex:1; }
  header a, header button { color:#fff; }
  .wrap { max-width:1180px; margin:0 auto; padding:22px 18px 60px; }
  .card { background:var(--card); border:1px solid var(--line); border-radius:var(--radius);
          padding:18px; margin-bottom:18px; box-shadow:0 1px 3px rgba(13,92,63,.06); }
  .card h2 { margin:0 0 4px; font-size:17px; color:var(--green-dark); }
  .card h3 { margin:18px 0 8px; font-size:14px; color:var(--green-dark); }
  .hint { color:var(--muted); font-size:13px; margin:0 0 14px; }
  .grid { display:grid; grid-template-columns:repeat(auto-fit,minmax(160px,1fr)); gap:12px; }
  .grid2 { display:grid; grid-template-columns:repeat(auto-fit,minmax(320px,1fr)); gap:18px; }
  .stat { background:var(--green-soft); border-radius:12px; padding:14px; }
  .stat .num { font-size:28px; font-weight:700; color:var(--green-dark); line-height:1.1; }
  .stat .lbl { font-size:12.5px; color:var(--muted); margin-top:3px; }
  label { display:block; font-size:12.5px; font-weight:600; color:var(--muted); margin:10px 0 4px; }
  input, select, textarea { width:100%; padding:9px 11px; border:1px solid var(--line); border-radius:9px;
          font:inherit; font-size:14px; background:#fff; color:var(--ink); }
  input:focus, select:focus, textarea:focus { outline:2px solid var(--green); outline-offset:1px; border-color:var(--green); }
  textarea { min-height:64px; resize:vertical; }
  .row { display:grid; grid-template-columns:repeat(auto-fit,minmax(150px,1fr)); gap:12px; }
  .btn { display:inline-block; border:0; border-radius:9px; padding:9px 16px; font:inherit; font-size:14px;
         font-weight:600; cursor:pointer; background:var(--green); color:#fff; }
  .btn:hover { background:var(--green-dark); }
  .btn.ghost { background:transparent; color:var(--green); border:1px solid var(--green); }
  .btn.small { padding:5px 11px; font-size:13px; }
  .btn.danger { background:var(--danger); }
  .btn.light { background:rgba(255,255,255,.16); border:1px solid rgba(255,255,255,.45); }
  .actions { display:flex; gap:10px; margin-top:16px; flex-wrap:wrap; align-items:center; }
  table { width:100%; border-collapse:collapse; font-size:13.5px; }
  th, td { text-align:left; padding:7px 8px; border-bottom:1px solid var(--line); vertical-align:top; }
  th { color:var(--muted); font-size:12px; text-transform:uppercase; letter-spacing:.04em; }
  .bar-row { display:grid; grid-template-columns:130px 1fr 52px; gap:10px; align-items:center; padding:4px 0; font-size:13.5px; }
  .bar-track { background:var(--green-soft); border-radius:6px; height:14px; overflow:hidden; }
  .bar-fill { background:var(--green); height:100%; border-radius:6px; min-width:2px; }
  .chart { display:flex; align-items:flex-end; gap:3px; height:110px; border-bottom:2px solid var(--line); padding-top:8px; }
  .chart .col { flex:1; background:var(--green); border-radius:4px 4px 0 0; min-height:2px; opacity:.88; }
  .chart .col:hover { opacity:1; }
  .item { border:1px solid var(--line); border-radius:12px; padding:13px 15px; margin-bottom:10px; }
  .item .head { display:flex; gap:10px; align-items:center; flex-wrap:wrap; }
  .item .title { font-weight:650; }
  .tag { background:var(--green-soft); color:var(--green-dark); font-size:11.5px; font-weight:700;
         padding:2px 9px; border-radius:999px; }
  .tag.warn { background:#FDECEA; color:var(--danger); }
  .meta { color:var(--muted); font-size:12.5px; margin-top:5px; word-break:break-word; }
  .nested { margin:10px 0 0 14px; border-left:3px solid var(--green-soft); padding-left:14px; }
  .msg { font-size:13.5px; min-height:18px; }
  .msg.ok { color:var(--green); } .msg.err { color:var(--danger); }
  .empty { color:var(--muted); font-size:13.5px; padding:8px 0; }
  pre.stack { white-space:pre-wrap; font-size:11.5px; color:var(--muted); max-height:140px; overflow:auto; margin:6px 0 0; }
  #loginView { max-width:400px; margin:70px auto; }
  .hidden { display:none !important; }
  @media (max-width:640px) { .bar-row { grid-template-columns:96px 1fr 44px; } header { padding:14px 16px; } }
</style>
</head>
<body>
<header>
  <svg width="34" height="34" viewBox="0 0 48 48" aria-hidden="true"><defs><mask id="cm"><rect width="48" height="48" fill="#fff"/><circle cx="31" cy="17" r="14" fill="#000"/></mask></defs><circle cx="23" cy="24" r="17" fill="#fff" mask="url(#cm)"/><circle cx="35" cy="13" r="3.4" fill="#fff"/></svg>
  <div>
    <h1>Muslim Prayer Times</h1>
    <div class="sub">Control Panel — ঘোষণা, Muslim Player ও ব্যবহারের হিসাব</div>
  </div>
  <div class="spacer"></div>
  <a class="btn light small" href="/catalog.json" target="_blank" rel="noopener">catalog.json</a>
  <button class="btn light small hidden" id="refreshBtn" type="button">Refresh</button>
  <button class="btn light small hidden" id="logoutBtn" type="button">Logout</button>
</header>

<div class="wrap">
  <!-- Login -->
  <section class="card hidden" id="loginView">
    <h2>Login</h2>
    <p class="hint">Panel password দাও। Password Cloudflare secret-এ থাকে, code-এ নয়।</p>
    <label for="password">Password</label>
    <input id="password" type="password" autocomplete="current-password">
    <div class="actions"><button class="btn" id="loginBtn" type="button">Login</button><span class="msg" id="loginMsg"></span></div>
  </section>

  <main id="appView" class="hidden">
    <!-- Stats -->
    <section class="card">
      <h2>ব্যবহারের হিসাব</h2>
      <p class="hint" id="statsHint">Anonymous হিসাব — কোনো ব্যক্তিগত তথ্য রাখা হয় না।</p>
      <div class="grid" id="statCards"></div>
      <div class="grid2">
        <div><h3>শেষ ২৪ ঘণ্টা (ঘণ্টাভিত্তিক event)</h3><div class="chart" id="hourlyChart"></div><div class="meta" id="hourlyMeta"></div></div>
        <div><h3>শেষ ৩০ দিন (দিনভিত্তিক event)</h3><div class="chart" id="dailyChart"></div><div class="meta" id="dailyMeta"></div></div>
      </div>
      <div class="grid2">
        <div><h3>দেশ অনুযায়ী user</h3><div id="byCountry"></div></div>
        <div><h3>শহর অনুযায়ী user</h3><div id="byCity"></div></div>
        <div><h3>Version বণ্টন</h3><div id="byVersion"></div></div>
        <div><h3>ভাষা বণ্টন</h3><div id="byLanguage"></div></div>
      </div>
      <div class="grid2">
        <div><h3>Muslim Player — কারি অনুযায়ী (৩০ দিন)</h3><div id="playerReciter"></div></div>
        <div><h3>Muslim Player — সূরা অনুযায়ী (৩০ দিন)</h3><div id="playerSurah"></div></div>
        <div><h3>Muslim Player — item অনুযায়ী (৩০ দিন)</h3><div id="playerItem"></div></div>
      </div>
      <h3>Crash তালিকা (সর্বশেষ ৫০)</h3>
      <div id="crashList"></div>
    </section>

    <!-- Announcements -->
    <section class="card">
      <h2>ঘোষণা (Banner / Notification)</h2>
      <p class="hint">Save করলেই অ্যাপের পরের catalog check-এ (প্রায় ১৫ মিনিট) user-দের কাছে যাবে। Targeting খালি = সবাই। একই id দিয়ে save করলে আগেরটা বদলে যাবে; user close করা banner একই id-তে আর ফিরবে না, নতুন ঘোষণায় নতুন id দাও।</p>
      <div id="annList"></div>
      <h3 id="annFormTitle">নতুন ঘোষণা</h3>
      <div class="row">
        <div><label>ID *</label><input id="a_id" placeholder="ramadan-2027"></div>
        <div><label>ধরন</label><select id="a_type"><option value="banner">Banner (Home carousel)</option><option value="notification">Notification (Windows, একবার)</option></select></div>
        <div><label>Order</label><input id="a_order" type="number" value="1"></div>
      </div>
      <div class="row">
        <div><label>শিরোনাম (বাংলা)</label><input id="a_title_bn"></div>
        <div><label>Title (English)</label><input id="a_title_en"></div>
        <div><label>العنوان (Arabic)</label><input id="a_title_ar" dir="rtl"></div>
        <div><label>Başlık (Türkçe)</label><input id="a_title_tr"></div>
      </div>
      <div class="row">
        <div><label>বিবরণ (বাংলা)</label><textarea id="a_body_bn"></textarea></div>
        <div><label>Body (English)</label><textarea id="a_body_en"></textarea></div>
        <div><label>النص (Arabic)</label><textarea id="a_body_ar" dir="rtl"></textarea></div>
        <div><label>Metin (Türkçe)</label><textarea id="a_body_tr"></textarea></div>
      </div>
      <div class="row">
        <div><label>ছবির URL (ঐচ্ছিক)</label><input id="a_image" placeholder="https://.../banner.jpg"></div>
        <div><label>Link (ঐচ্ছিক)</label><input id="a_link" placeholder="https://..."></div>
        <div><label>Button লেখা (বাংলা)</label><input id="a_btn_bn" placeholder="দেখুন"></div>
        <div><label>Button label (English)</label><input id="a_btn_en" placeholder="Open"></div>
      </div>
      <div class="row">
        <div><label>শুরু (ঐচ্ছিক)</label><input id="a_starts" type="datetime-local"></div>
        <div><label>শেষ (ঐচ্ছিক)</label><input id="a_ends" type="datetime-local"></div>
      </div>
      <div class="row">
        <div><label>দেশ (comma দিয়ে, যেমন BD, IN — খালি = সব)</label><input id="a_countries" placeholder="BD"></div>
        <div><label>শহর (comma দিয়ে — খালি = সব)</label><input id="a_cities" placeholder="Rajapur, Dhaka"></div>
        <div><label>ভাষা (comma দিয়ে, যেমন bn, en — খালি = সব)</label><input id="a_languages" placeholder="bn"></div>
      </div>
      <div class="actions">
        <button class="btn" id="annSave" type="button">ঘোষণা Save করো</button>
        <button class="btn ghost" id="annReset" type="button">Form খালি করো</button>
        <span class="msg" id="annMsg"></span>
      </div>
    </section>

    <!-- Player categories -->
    <section class="card">
      <h2>Muslim Player — Category / কারি / Item</h2>
      <p class="hint">Category যোগ/মুছলে অ্যাপে automatic দেখাবে/সরে যাবে। kind=quran হলে কারি তালিকা + ১১৪ সূরা; kind=audio-list হলে item তালিকা সরাসরি বাজে। প্রতিটি কারি/item-এর credit ও license যাচাই করে লিখতে হবে। Targeting খালি = সবাই।</p>
      <div id="catList"></div>

      <h3 id="catFormTitle">নতুন Category</h3>
      <div class="row">
        <div><label>Category ID *</label><input id="c_id" placeholder="quran / duas / nasheed"></div>
        <div><label>Kind</label><select id="c_kind"><option value="quran">quran</option><option value="audio-list">audio-list</option></select></div>
        <div><label>Order</label><input id="c_order" type="number" value="1"></div>
      </div>
      <div class="row">
        <div><label>নাম (বাংলা)</label><input id="c_name_bn"></div>
        <div><label>Name (English)</label><input id="c_name_en"></div>
        <div><label>الاسم (Arabic)</label><input id="c_name_ar" dir="rtl"></div>
        <div><label>Ad (Türkçe)</label><input id="c_name_tr"></div>
      </div>
      <div class="row">
        <div><label>দেশ (খালি = সব)</label><input id="c_countries" placeholder="BD"></div>
        <div><label>শহর (খালি = সব)</label><input id="c_cities"></div>
        <div><label>ভাষা (খালি = সব)</label><input id="c_languages" placeholder="bn"></div>
      </div>
      <div class="actions">
        <button class="btn" id="catSave" type="button">Category Save করো</button>
        <button class="btn ghost" id="catReset" type="button">Form খালি করো</button>
        <span class="msg" id="catMsg"></span>
      </div>

      <h3 id="recFormTitle">কারি (Reciter) যোগ করো</h3>
      <div class="row">
        <div><label>কোন Category-তে</label><select id="r_category"></select></div>
        <div><label>কারি ID *</label><input id="r_id" placeholder="mishary-alafasy"></div>
      </div>
      <div class="row">
        <div><label>নাম (বাংলা)</label><input id="r_name_bn"></div>
        <div><label>Name (English)</label><input id="r_name_en"></div>
        <div><label>الاسم (Arabic)</label><input id="r_name_ar" dir="rtl"></div>
        <div><label>Ad (Türkçe)</label><input id="r_name_tr"></div>
      </div>
      <label>URL template — {surah} জায়গায় সূরার নম্বর বসবে</label>
      <input id="r_url" placeholder="https://cdn.islamic.network/quran/audio-surah/128/ar.alafasy/{surah}.mp3">
      <div class="row">
        <div><label>Credit</label><input id="r_credit"></div>
        <div><label>License</label><input id="r_license"></div>
      </div>
      <div class="row">
        <div><label>দেশ (খালি = সব)</label><input id="r_countries"></div>
        <div><label>শহর (খালি = সব)</label><input id="r_cities"></div>
        <div><label>ভাষা (খালি = সব)</label><input id="r_languages"></div>
      </div>
      <div class="actions">
        <button class="btn" id="recSave" type="button">কারি Save করো</button>
        <button class="btn ghost" id="recReset" type="button">Form খালি করো</button>
        <span class="msg" id="recMsg"></span>
      </div>

      <h3 id="itemFormTitle">Item যোগ করো (audio-list)</h3>
      <div class="row">
        <div><label>কোন Category-তে</label><select id="i_category"></select></div>
        <div><label>Item ID *</label><input id="i_id" placeholder="morning-dua"></div>
        <div><label>শিল্পী / Artist</label><input id="i_artist"></div>
      </div>
      <div class="row">
        <div><label>শিরোনাম (বাংলা)</label><input id="i_title_bn"></div>
        <div><label>Title (English)</label><input id="i_title_en"></div>
        <div><label>العنوان (Arabic)</label><input id="i_title_ar" dir="rtl"></div>
        <div><label>Başlık (Türkçe)</label><input id="i_title_tr"></div>
      </div>
      <label>Audio file URL</label>
      <input id="i_file" placeholder="https://.../morning-dua.mp3">
      <div class="row">
        <div><label>Credit</label><input id="i_credit"></div>
        <div><label>License</label><input id="i_license"></div>
      </div>
      <div class="row">
        <div><label>দেশ (খালি = সব)</label><input id="i_countries"></div>
        <div><label>শহর (খালি = সব)</label><input id="i_cities"></div>
        <div><label>ভাষা (খালি = সব)</label><input id="i_languages"></div>
      </div>
      <div class="actions">
        <button class="btn" id="itemSave" type="button">Item Save করো</button>
        <button class="btn ghost" id="itemReset" type="button">Form খালি করো</button>
        <span class="msg" id="itemMsg"></span>
      </div>
    </section>
  </main>
</div>

<script>
"use strict";
var announcements = [];
var categories = [];
function $(id) { return document.getElementById(id); }
function esc(s) {
  return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
    return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
  });
}
function val(id) { return $(id).value.trim(); }
function setVal(id, v) { $(id).value = v == null ? "" : v; }
function csv(id) {
  return val(id).split(",").map(function (s) { return s.trim(); }).filter(Boolean);
}
function csvText(arr) { return (arr || []).join(", "); }
function langFields(prefix) {
  var out = {};
  ["bn", "en", "ar", "tr"].forEach(function (k) {
    var v = val(prefix + "_" + k);
    if (v) out[k] = v;
  });
  return out;
}
function fillLang(prefix, map) {
  ["bn", "en", "ar", "tr"].forEach(function (k) { setVal(prefix + "_" + k, (map || {})[k] || ""); });
}
function targeting(prefix) {
  return { countries: csv(prefix + "_countries"), cities: csv(prefix + "_cities"), languages: csv(prefix + "_languages") };
}
function fillTargeting(prefix, obj) {
  setVal(prefix + "_countries", csvText(obj.countries));
  setVal(prefix + "_cities", csvText(obj.cities));
  setVal(prefix + "_languages", csvText(obj.languages));
}
function targetingText(obj) {
  var parts = [];
  if (obj.countries && obj.countries.length) parts.push("দেশ: " + obj.countries.join(", "));
  if (obj.cities && obj.cities.length) parts.push("শহর: " + obj.cities.join(", "));
  if (obj.languages && obj.languages.length) parts.push("ভাষা: " + obj.languages.join(", "));
  return parts.length ? parts.join(" · ") : "সবার জন্য";
}
function showMsg(id, text, ok) {
  var el = $(id);
  el.textContent = text;
  el.className = "msg " + (ok ? "ok" : "err");
}
function api(path, options) {
  options = options || {};
  options.headers = { "Content-Type": "application/json" };
  return fetch(path, options).then(function (res) {
    return res.json().catch(function () { return {}; }).then(function (data) {
      if (res.status === 401) { showLogin(); throw new Error("login-required"); }
      if (!res.ok || data.ok === false) throw new Error(data.error || ("HTTP " + res.status));
      return data;
    });
  });
}
function showLogin() {
  $("loginView").classList.remove("hidden");
  $("appView").classList.add("hidden");
  $("refreshBtn").classList.add("hidden");
  $("logoutBtn").classList.add("hidden");
}
function showApp() {
  $("loginView").classList.add("hidden");
  $("appView").classList.remove("hidden");
  $("refreshBtn").classList.remove("hidden");
  $("logoutBtn").classList.remove("hidden");
}

// ---------- stats ----------
function barList(el, rows, labelFn, valueFn, suffixFn) {
  if (!rows || !rows.length) { el.innerHTML = '<div class="empty">এখনো data নেই।</div>'; return; }
  var max = Math.max.apply(null, rows.map(valueFn).concat([1]));
  el.innerHTML = rows.map(function (r) {
    var v = valueFn(r);
    var pct = Math.round((v / max) * 100);
    return '<div class="bar-row"><div>' + esc(labelFn(r)) + '</div>' +
      '<div class="bar-track"><div class="bar-fill" style="width:' + pct + '%"></div></div>' +
      '<div>' + v + (suffixFn ? esc(suffixFn(r)) : "") + "</div></div>";
  }).join("");
}
function chart(el, rows, keyFn, labelFn) {
  var max = Math.max.apply(null, rows.map(function (r) { return r.events; }).concat([1]));
  el.innerHTML = rows.map(function (r) {
    var h = Math.max(2, Math.round((r.events / max) * 100));
    return '<div class="col" style="height:' + h + '%" title="' + esc(labelFn(r)) + ": " + r.events + " event, " + r.users + ' user"></div>';
  }).join("");
}
function renderStats(s) {
  var t = s.totals;
  var cards = [
    [t.installs, "মোট install"], [t.active5m, "এখন active (শেষ ৫ মিনিট)"],
    [t.active24h, "শেষ ২৪ ঘণ্টায় active"], [t.new24h, "নতুন install (২৪ ঘণ্টা)"],
    [t.new7d, "নতুন install (৭ দিন)"], [t.events24h, "Event (২৪ ঘণ্টা)"],
    [t.player24h, "Player শোনা (২৪ ঘণ্টা)"], [t.crashes7d, "Crash (৭ দিন)"]
  ];
  $("statCards").innerHTML = cards.map(function (c) {
    return '<div class="stat"><div class="num">' + c[0] + '</div><div class="lbl">' + esc(c[1]) + "</div></div>";
  }).join("");
  $("statsHint").textContent = "Anonymous হিসাব — কোনো ব্যক্তিগত তথ্য রাখা হয় না। সর্বশেষ update: " + new Date(s.generatedAt).toLocaleString();
  chart($("hourlyChart"), s.hourly, null, function (r) { return new Date(r.hour).toLocaleString(); });
  chart($("dailyChart"), s.daily, null, function (r) { return r.day; });
  $("hourlyMeta").textContent = "বামে পুরনো, ডানে এখন। Bar-এ mouse রাখলে বিস্তারিত।";
  $("dailyMeta").textContent = "বামে ৩০ দিন আগে, ডানে আজ।";
  barList($("byCountry"), s.byCountry, function (r) { return r.country; }, function (r) { return r.users; },
    function (r) { return r.active5m ? " (" + r.active5m + " active)" : ""; });
  barList($("byCity"), s.byCity, function (r) { return r.city + ", " + r.country; }, function (r) { return r.users; },
    function (r) { return r.active5m ? " (" + r.active5m + " active)" : ""; });
  barList($("byVersion"), s.byVersion, function (r) { return r.version; }, function (r) { return r.users; });
  barList($("byLanguage"), s.byLanguage, function (r) { return r.language; }, function (r) { return r.users; });
  barList($("playerReciter"), s.player.byReciter, function (r) { return r.reciter; }, function (r) { return r.plays; });
  barList($("playerSurah"), s.player.bySurah, function (r) { return "সূরা " + r.surah; }, function (r) { return r.plays; });
  barList($("playerItem"), s.player.byItem, function (r) { return r.category + " / " + r.item; }, function (r) { return r.plays; });
  if (!s.crashes.length) {
    $("crashList").innerHTML = '<div class="empty">কোনো crash report নেই।</div>';
  } else {
    $("crashList").innerHTML = s.crashes.map(function (c) {
      return '<div class="item"><div class="head"><span class="tag warn">crash</span>' +
        '<span class="title">' + esc(c.message || "(message নেই)") + "</span></div>" +
        '<div class="meta">' + esc(new Date(c.created_at).toLocaleString()) + " · version " + esc(c.version || "-") +
        " · " + esc(c.city || "-") + ", " + esc(c.country || "-") + " · ভাষা " + esc(c.language || "-") + "</div>" +
        (c.stack ? '<pre class="stack">' + esc(c.stack) + "</pre>" : "") + "</div>";
    }).join("");
  }
}

// ---------- announcements ----------
function annTitle(a) { return (a.titles && (a.titles.bn || a.titles.en)) || a.id; }
function renderAnnouncements() {
  var el = $("annList");
  if (!announcements.length) { el.innerHTML = '<div class="empty">এখন কোনো ঘোষণা নেই। নিচে form দিয়ে যোগ করো।</div>'; return; }
  el.innerHTML = announcements.map(function (a) {
    var when = (a.startsAt || a.endsAt)
      ? " · " + (a.startsAt ? new Date(a.startsAt).toLocaleString() : "শুরু থেকে") + " → " + (a.endsAt ? new Date(a.endsAt).toLocaleString() : "চলবে")
      : "";
    return '<div class="item"><div class="head"><span class="tag">' + esc(a.type) + '</span>' +
      '<span class="title">' + esc(annTitle(a)) + '</span><span class="meta">id: ' + esc(a.id) + " · order " + a.order + "</span>" +
      '<span style="flex:1"></span>' +
      '<button class="btn ghost small" data-ann-edit="' + esc(a.id) + '" type="button">Edit</button>' +
      '<button class="btn danger small" data-ann-del="' + esc(a.id) + '" type="button">মুছো</button></div>' +
      '<div class="meta">' + esc((a.bodies && (a.bodies.bn || a.bodies.en)) || "") + "</div>" +
      '<div class="meta">' + esc(targetingText(a)) + esc(when) + (a.link ? " · " + esc(a.link) : "") + "</div></div>";
  }).join("");
}
function resetAnnForm() {
  ["a_id", "a_image", "a_link", "a_btn_bn", "a_btn_en", "a_starts", "a_ends"].forEach(function (id) { setVal(id, ""); });
  fillLang("a_title", {}); fillLang("a_body", {});
  setVal("a_type", "banner"); setVal("a_order", "1");
  fillTargeting("a", {});
  $("annFormTitle").textContent = "নতুন ঘোষণা";
}
function fillAnnForm(a) {
  setVal("a_id", a.id); setVal("a_type", a.type); setVal("a_order", a.order);
  fillLang("a_title", a.titles); fillLang("a_body", a.bodies);
  setVal("a_image", a.image); setVal("a_link", a.link);
  setVal("a_btn_bn", (a.buttonLabels || {}).bn || ""); setVal("a_btn_en", (a.buttonLabels || {}).en || "");
  setVal("a_starts", a.startsAt ? a.startsAt.slice(0, 16) : "");
  setVal("a_ends", a.endsAt ? a.endsAt.slice(0, 16) : "");
  fillTargeting("a", a);
  $("annFormTitle").textContent = "ঘোষণা Edit: " + a.id;
  $("annFormTitle").scrollIntoView({ behavior: "smooth" });
}
function saveAnnouncements(next, msgId) {
  return api("/api/admin/announcements", { method: "PUT", body: JSON.stringify({ items: next }) })
    .then(function (data) { announcements = data.items; renderAnnouncements(); showMsg(msgId, "Save হয়েছে। অ্যাপ পরের catalog check-এ পাবে।", true); });
}

// ---------- player categories ----------
function catName(c) { return (c.names && (c.names.bn || c.names.en)) || c.id; }
function renderCategories() {
  var el = $("catList");
  if (!categories.length) {
    el.innerHTML = '<div class="empty">Panel-এ এখনো কোনো category নেই। নিচে যোগ করো — যেমন quran category কারিসহ।</div>';
  } else {
    el.innerHTML = categories.map(function (c) {
      var recs = (c.reciters || []).map(function (r) {
        return '<div class="item"><div class="head"><span class="tag">কারি</span><span class="title">' +
          esc((r.names && (r.names.bn || r.names.en)) || r.id) + '</span><span class="meta">id: ' + esc(r.id) + "</span>" +
          '<span style="flex:1"></span>' +
          '<button class="btn ghost small" data-rec-edit="' + esc(c.id) + "|" + esc(r.id) + '" type="button">Edit</button>' +
          '<button class="btn danger small" data-rec-del="' + esc(c.id) + "|" + esc(r.id) + '" type="button">মুছো</button></div>' +
          '<div class="meta">' + esc(r.urlTemplate || "") + "</div>" +
          '<div class="meta">' + esc(targetingText(r)) + (r.credit ? " · " + esc(r.credit) : "") + "</div></div>";
      }).join("");
      var items = (c.items || []).map(function (it) {
        return '<div class="item"><div class="head"><span class="tag">item</span><span class="title">' +
          esc((it.titles && (it.titles.bn || it.titles.en)) || it.id) + '</span><span class="meta">id: ' + esc(it.id) +
          (it.artist ? " · " + esc(it.artist) : "") + "</span>" +
          '<span style="flex:1"></span>' +
          '<button class="btn ghost small" data-item-edit="' + esc(c.id) + "|" + esc(it.id) + '" type="button">Edit</button>' +
          '<button class="btn danger small" data-item-del="' + esc(c.id) + "|" + esc(it.id) + '" type="button">মুছো</button></div>' +
          '<div class="meta">' + esc(it.file || "") + "</div>" +
          '<div class="meta">' + esc(targetingText(it)) + (it.credit ? " · " + esc(it.credit) : "") + "</div></div>";
      }).join("");
      return '<div class="item"><div class="head"><span class="tag">' + esc(c.kind) + '</span>' +
        '<span class="title">' + esc(catName(c)) + '</span><span class="meta">id: ' + esc(c.id) + " · order " + c.order +
        " · " + (c.reciters || []).length + " কারি · " + (c.items || []).length + " item</span>" +
        '<span style="flex:1"></span>' +
        '<button class="btn ghost small" data-cat-edit="' + esc(c.id) + '" type="button">Edit</button>' +
        '<button class="btn danger small" data-cat-del="' + esc(c.id) + '" type="button">মুছো</button></div>' +
        '<div class="meta">' + esc(targetingText(c)) + "</div>" +
        ((recs || items) ? '<div class="nested">' + recs + items + "</div>" : "") + "</div>";
    }).join("");
  }
  var options = categories.map(function (c) {
    return '<option value="' + esc(c.id) + '">' + esc(catName(c)) + " (" + esc(c.id) + ")</option>";
  }).join("");
  var keepR = $("r_category").value, keepI = $("i_category").value;
  $("r_category").innerHTML = options; $("i_category").innerHTML = options;
  if (keepR) $("r_category").value = keepR;
  if (keepI) $("i_category").value = keepI;
}
function saveCategories(next, msgId) {
  return api("/api/admin/player-categories", { method: "PUT", body: JSON.stringify({ items: next }) })
    .then(function (data) { categories = data.items; renderCategories(); showMsg(msgId, "Save হয়েছে। অ্যাপ পরের catalog check-এ পাবে।", true); });
}
function findCategory(id) { return categories.filter(function (c) { return c.id === id; })[0]; }
function resetCatForm() {
  setVal("c_id", ""); setVal("c_kind", "quran"); setVal("c_order", "1");
  fillLang("c_name", {}); fillTargeting("c", {});
  $("catFormTitle").textContent = "নতুন Category";
}
function resetRecForm() {
  setVal("r_id", ""); setVal("r_url", ""); setVal("r_credit", ""); setVal("r_license", "");
  fillLang("r_name", {}); fillTargeting("r", {});
  $("recFormTitle").textContent = "কারি (Reciter) যোগ করো";
}
function resetItemForm() {
  setVal("i_id", ""); setVal("i_artist", ""); setVal("i_file", ""); setVal("i_credit", ""); setVal("i_license", "");
  fillLang("i_title", {}); fillTargeting("i", {});
  $("itemFormTitle").textContent = "Item যোগ করো (audio-list)";
}

// ---------- load / events ----------
function loadAll() {
  return Promise.all([
    api("/api/admin/stats"),
    api("/api/admin/announcements"),
    api("/api/admin/player-categories")
  ]).then(function (results) {
    renderStats(results[0]);
    announcements = results[1].items; renderAnnouncements();
    categories = results[2].items; renderCategories();
  }).catch(function (e) { if (e.message !== "login-required") showMsg("loginMsg", "Load হয়নি: " + e.message, false); });
}

$("loginBtn").addEventListener("click", function () {
  api("/api/login", { method: "POST", body: JSON.stringify({ password: $("password").value }) })
    .then(function () { $("password").value = ""; showApp(); loadAll(); })
    .catch(function () { showMsg("loginMsg", "Password ভুল, আবার চেষ্টা করো।", false); });
});
$("password").addEventListener("keydown", function (e) { if (e.key === "Enter") $("loginBtn").click(); });
$("logoutBtn").addEventListener("click", function () {
  api("/api/logout", { method: "POST", body: "{}" }).catch(function () {}).then(showLogin);
});
$("refreshBtn").addEventListener("click", loadAll);

$("annSave").addEventListener("click", function () {
  if (!val("a_id")) { showMsg("annMsg", "ID দিতে হবে।", false); return; }
  var btn = {};
  if (val("a_btn_bn")) btn.bn = val("a_btn_bn");
  if (val("a_btn_en")) btn.en = val("a_btn_en");
  var item = {
    id: val("a_id"), type: val("a_type"), order: Number(val("a_order")) || 0,
    titles: langFields("a_title"), bodies: langFields("a_body"),
    image: val("a_image"), buttonLabels: btn, link: val("a_link"),
    startsAt: val("a_starts") ? new Date(val("a_starts")).toISOString() : "",
    endsAt: val("a_ends") ? new Date(val("a_ends")).toISOString() : ""
  };
  Object.assign(item, targeting("a"));
  var next = announcements.filter(function (a) { return a.id !== item.id; }).concat([item]);
  saveAnnouncements(next, "annMsg").then(resetAnnForm)
    .catch(function (e) { showMsg("annMsg", "Save হয়নি: " + e.message, false); });
});
$("annReset").addEventListener("click", resetAnnForm);

$("catSave").addEventListener("click", function () {
  if (!val("c_id")) { showMsg("catMsg", "Category ID দিতে হবে।", false); return; }
  var existing = findCategory(val("c_id"));
  var item = {
    id: val("c_id"), kind: val("c_kind"), order: Number(val("c_order")) || 0,
    names: langFields("c_name"),
    reciters: existing ? existing.reciters : [], items: existing ? existing.items : []
  };
  Object.assign(item, targeting("c"));
  var next = categories.filter(function (c) { return c.id !== item.id; }).concat([item]);
  saveCategories(next, "catMsg").then(resetCatForm)
    .catch(function (e) { showMsg("catMsg", "Save হয়নি: " + e.message, false); });
});
$("catReset").addEventListener("click", resetCatForm);

$("recSave").addEventListener("click", function () {
  var cat = findCategory(val("r_category"));
  if (!cat) { showMsg("recMsg", "আগে একটা category বানাও।", false); return; }
  if (!val("r_id")) { showMsg("recMsg", "কারি ID দিতে হবে।", false); return; }
  var rec = { id: val("r_id"), names: langFields("r_name"), urlTemplate: val("r_url"),
              credit: val("r_credit"), license: val("r_license") };
  Object.assign(rec, targeting("r"));
  var next = categories.map(function (c) {
    if (c.id !== cat.id) return c;
    var copy = Object.assign({}, c);
    copy.reciters = (c.reciters || []).filter(function (r) { return r.id !== rec.id; }).concat([rec]);
    return copy;
  });
  saveCategories(next, "recMsg").then(resetRecForm)
    .catch(function (e) { showMsg("recMsg", "Save হয়নি: " + e.message, false); });
});
$("recReset").addEventListener("click", resetRecForm);

$("itemSave").addEventListener("click", function () {
  var cat = findCategory(val("i_category"));
  if (!cat) { showMsg("itemMsg", "আগে একটা category বানাও।", false); return; }
  if (!val("i_id")) { showMsg("itemMsg", "Item ID দিতে হবে।", false); return; }
  var item = { id: val("i_id"), titles: langFields("i_title"), artist: val("i_artist"),
               file: val("i_file"), credit: val("i_credit"), license: val("i_license") };
  Object.assign(item, targeting("i"));
  var next = categories.map(function (c) {
    if (c.id !== cat.id) return c;
    var copy = Object.assign({}, c);
    copy.items = (c.items || []).filter(function (it) { return it.id !== item.id; }).concat([item]);
    return copy;
  });
  saveCategories(next, "itemMsg").then(resetItemForm)
    .catch(function (e) { showMsg("itemMsg", "Save হয়নি: " + e.message, false); });
});
$("itemReset").addEventListener("click", resetItemForm);

document.addEventListener("click", function (e) {
  var t = e.target;
  if (!t.getAttribute) return;
  var annEdit = t.getAttribute("data-ann-edit"), annDel = t.getAttribute("data-ann-del");
  var catEdit = t.getAttribute("data-cat-edit"), catDel = t.getAttribute("data-cat-del");
  var recEdit = t.getAttribute("data-rec-edit"), recDel = t.getAttribute("data-rec-del");
  var itemEdit = t.getAttribute("data-item-edit"), itemDel = t.getAttribute("data-item-del");
  if (annEdit) {
    var a = announcements.filter(function (x) { return x.id === annEdit; })[0];
    if (a) fillAnnForm(a);
  } else if (annDel) {
    if (confirm("এই ঘোষণা মুছে ফেলবে? User-দের অ্যাপ থেকেও সরে যাবে।")) {
      saveAnnouncements(announcements.filter(function (x) { return x.id !== annDel; }), "annMsg")
        .catch(function (err) { showMsg("annMsg", "মোছা হয়নি: " + err.message, false); });
    }
  } else if (catEdit) {
    var c = findCategory(catEdit);
    if (c) {
      setVal("c_id", c.id); setVal("c_kind", c.kind); setVal("c_order", c.order);
      fillLang("c_name", c.names); fillTargeting("c", c);
      $("catFormTitle").textContent = "Category Edit: " + c.id;
      $("catFormTitle").scrollIntoView({ behavior: "smooth" });
    }
  } else if (catDel) {
    if (confirm("এই category, তার সব কারি ও item মুছে ফেলবে?")) {
      saveCategories(categories.filter(function (x) { return x.id !== catDel; }), "catMsg")
        .catch(function (err) { showMsg("catMsg", "মোছা হয়নি: " + err.message, false); });
    }
  } else if (recEdit || recDel) {
    var parts = (recEdit || recDel).split("|");
    var cat2 = findCategory(parts[0]);
    if (!cat2) return;
    if (recEdit) {
      var r = (cat2.reciters || []).filter(function (x) { return x.id === parts[1]; })[0];
      if (!r) return;
      setVal("r_category", cat2.id); setVal("r_id", r.id);
      fillLang("r_name", r.names); setVal("r_url", r.urlTemplate);
      setVal("r_credit", r.credit); setVal("r_license", r.license); fillTargeting("r", r);
      $("recFormTitle").textContent = "কারি Edit: " + r.id;
      $("recFormTitle").scrollIntoView({ behavior: "smooth" });
    } else if (confirm("এই কারি মুছে ফেলবে?")) {
      var nextR = categories.map(function (x) {
        if (x.id !== cat2.id) return x;
        var copy = Object.assign({}, x);
        copy.reciters = (x.reciters || []).filter(function (y) { return y.id !== parts[1]; });
        return copy;
      });
      saveCategories(nextR, "recMsg").catch(function (err) { showMsg("recMsg", "মোছা হয়নি: " + err.message, false); });
    }
  } else if (itemEdit || itemDel) {
    var parts2 = (itemEdit || itemDel).split("|");
    var cat3 = findCategory(parts2[0]);
    if (!cat3) return;
    if (itemEdit) {
      var it = (cat3.items || []).filter(function (x) { return x.id === parts2[1]; })[0];
      if (!it) return;
      setVal("i_category", cat3.id); setVal("i_id", it.id); setVal("i_artist", it.artist);
      fillLang("i_title", it.titles); setVal("i_file", it.file);
      setVal("i_credit", it.credit); setVal("i_license", it.license); fillTargeting("i", it);
      $("itemFormTitle").textContent = "Item Edit: " + it.id;
      $("itemFormTitle").scrollIntoView({ behavior: "smooth" });
    } else if (confirm("এই item মুছে ফেলবে?")) {
      var nextI = categories.map(function (x) {
        if (x.id !== cat3.id) return x;
        var copy = Object.assign({}, x);
        copy.items = (x.items || []).filter(function (y) { return y.id !== parts2[1]; });
        return copy;
      });
      saveCategories(nextI, "itemMsg").catch(function (err) { showMsg("itemMsg", "মোছা হয়নি: " + err.message, false); });
    }
  }
});

fetch("/api/me").then(function (res) { return res.json(); }).then(function (data) {
  if (data.authenticated) { showApp(); loadAll(); } else { showLogin(); }
}).catch(showLogin);
</script>
</body>
</html>`;

// ---------------------------------------------------------------- router

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const { pathname } = url;
    try {
      if (pathname === "/catalog.json" && request.method === "GET") {
        return await handleCatalog(request, env);
      }
      if (pathname === "/api/telemetry" && request.method === "POST") {
        return await handleTelemetry(request, env);
      }
      if (pathname === "/" && request.method === "GET") {
        return new Response(PANEL_HTML, {
          headers: {
            "Content-Type": "text/html; charset=utf-8",
            "Cache-Control": "no-store",
            "X-Content-Type-Options": "nosniff",
            "Referrer-Policy": "no-referrer",
          },
        });
      }
      if (pathname === "/api/login" && request.method === "POST") {
        return await handleLogin(request, env);
      }
      if (pathname === "/api/logout" && request.method === "POST") {
        return json({ ok: true }, 200, {
          "Set-Cookie": `${SESSION_COOKIE}=; Path=/; Max-Age=0; HttpOnly; Secure; SameSite=Strict`,
        });
      }
      if (pathname === "/api/me" && request.method === "GET") {
        return json({ ok: true, authenticated: await isAuthenticated(request, env) });
      }
      if (pathname.startsWith("/api/admin/")) {
        if (!(await isAuthenticated(request, env))) {
          return json({ ok: false, error: "login-required" }, 401);
        }
        if (pathname === "/api/admin/stats" && request.method === "GET") {
          return await handleStats(env);
        }
        if (pathname === "/api/admin/announcements" || pathname.startsWith("/api/admin/announcements/")) {
          return await handleContentCrud(request, env, "announcements", normalizeAnnouncement, pathname);
        }
        if (pathname === "/api/admin/player-categories" || pathname.startsWith("/api/admin/player-categories/")) {
          return await handleContentCrud(request, env, "playerCategories", normalizeCategory, pathname);
        }
      }
      return json({ ok: false, error: "not-found" }, 404);
    } catch (err) {
      return json({ ok: false, error: "server-error", message: String(err?.message || err).slice(0, 300) }, 500);
    }
  },
};
