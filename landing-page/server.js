const http = require("http");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const { DatabaseSync } = require("node:sqlite");

const PORT = parseInt(process.env.PORT || "7777", 10);
const HUB_PATH = "/vinicius.domingues";
const TOTVSHUB_PATH = "/vinicius.domingues/totvshub";
const CONTENTMAKER_PATH = "/vinicius.domingues/contentmaker";
const SCOPE_PATH = "/vinicius.domingues/scope";

const ROOT_DIR = path.resolve(__dirname, "..");
const HUB_HTML_PATH = path.join(__dirname, "hub.html");
const TOTVSHUB_HTML_PATH = path.join(__dirname, "index.html");
const CONTENTMAKER_HTML_PATH = path.join(__dirname, "contentmaker.html");
const SCOPE_HTML_PATH = path.join(__dirname, "scope.html");
const DOCS_TOTVSHUB_HTML_PATH = path.join(__dirname, "docs-totvshub.html");
const DOCS_CONTENTMAKER_HTML_PATH = path.join(__dirname, "docs-contentmaker.html");
const DOCS_SCOPE_HTML_PATH = path.join(__dirname, "docs-scope.html");
const ASSETS_DIR = path.join(__dirname, "assets");
const VERSION_FILE = path.join(ROOT_DIR, "telemetry-service", "versao.txt");

// Banco de dados unico solicitado: vinicius-domingues.db
const DB_PATH = process.env.PORTAL_DB_PATH || path.join(__dirname, "vinicius-domingues.db");
const LEGACY_DB_PATH = path.join(__dirname, "landing_stats.db");

// ============================================================================
// SQLite Persistente Unificado (vinicius-domingues.db)
// ============================================================================
const db = new DatabaseSync(DB_PATH);
db.exec("PRAGMA journal_mode = WAL;");
db.exec("PRAGMA busy_timeout = 5000;");
db.exec(`
  CREATE TABLE IF NOT EXISTS tool_stats (
    tool_id TEXT PRIMARY KEY,
    views INTEGER NOT NULL DEFAULT 0,
    downloads INTEGER NOT NULL DEFAULT 0,
    accesses INTEGER NOT NULL DEFAULT 0
  );
  CREATE TABLE IF NOT EXISTS file_downloads (
    file_key TEXT PRIMARY KEY,
    tool_id TEXT NOT NULL,
    downloads INTEGER NOT NULL DEFAULT 0
  );
  CREATE TABLE IF NOT EXISTS download_events (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    tool_id TEXT NOT NULL,
    file_key TEXT NOT NULL,
    ip TEXT,
    created_at TEXT NOT NULL
  );
  CREATE TABLE IF NOT EXISTS access_events (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    tool_id TEXT NOT NULL,
    target_url TEXT,
    ip TEXT,
    created_at TEXT NOT NULL
  );
  CREATE TABLE IF NOT EXISTS daily_views (
    day_key TEXT NOT NULL,
    visitor_key TEXT NOT NULL,
    tool_id TEXT NOT NULL,
    created_at TEXT NOT NULL,
    PRIMARY KEY (day_key, visitor_key, tool_id)
  );
  CREATE TABLE IF NOT EXISTS portal_meta (
    meta_key TEXT PRIMARY KEY,
    meta_value TEXT NOT NULL
  );
  CREATE TABLE IF NOT EXISTS suggestions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    created_at TEXT NOT NULL,
    tool_id TEXT NOT NULL,
    author_name TEXT NOT NULL,
    rating INTEGER NOT NULL DEFAULT 5,
    suggestion TEXT NOT NULL
  );
  CREATE TABLE IF NOT EXISTS comments (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    created_at TEXT NOT NULL,
    tool_id TEXT NOT NULL,
    author_name TEXT NOT NULL,
    comment_text TEXT NOT NULL
  );
`);

// Migra contadores antigos de landing_stats.db uma unica vez, se existir e a base nova estiver vazia
try {
  const countTools = db.prepare("SELECT COUNT(*) AS c FROM tool_stats").get();
  if (countTools && countTools.c === 0 && fs.existsSync(LEGACY_DB_PATH) && path.resolve(LEGACY_DB_PATH) !== path.resolve(DB_PATH)) {
    const oldDb = new DatabaseSync(LEGACY_DB_PATH, { readOnly: true });
    const oldTools = oldDb.prepare("SELECT tool_id, views, downloads FROM tool_stats").all();
    const insT = db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads) VALUES (?, ?, ?)");
    for (const r of oldTools) insT.run(r.tool_id, r.views, r.downloads);

    const oldFiles = oldDb.prepare("SELECT file_key, tool_id, downloads FROM file_downloads").all();
    const insF = db.prepare("INSERT OR IGNORE INTO file_downloads (file_key, tool_id, downloads) VALUES (?, ?, ?)");
    for (const r of oldFiles) insF.run(r.file_key, r.tool_id, r.downloads);
    oldDb.close();
  }
} catch {}

// Garante coluna accesses em tool_stats e rating em comments para bancos existentes
try {
  db.exec("ALTER TABLE tool_stats ADD COLUMN accesses INTEGER NOT NULL DEFAULT 0;");
} catch {}
try {
  db.exec("ALTER TABLE comments ADD COLUMN rating INTEGER;");
} catch {}

// Garante registros iniciais
db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads, accesses) VALUES ('hub', 0, 0, 0)").run();
db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads, accesses) VALUES ('totvshub', 0, 0, 0)").run();
db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads, accesses) VALUES ('contentmaker', 0, 0, 0)").run();
db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads, accesses) VALUES ('scope', 0, 0, 0)").run();

// Migracao unica idempotente solicitada: zerar visualizacoes acumuladas uma unica vez
try {
  const alreadyReset = db.prepare("SELECT meta_value FROM portal_meta WHERE meta_key = 'views_reset_v1'").get();
  if (!alreadyReset) {
    db.exec("UPDATE tool_stats SET views = 0; DELETE FROM daily_views;");
    db.prepare("INSERT INTO portal_meta (meta_key, meta_value) VALUES ('views_reset_v1', ?)").run(new Date().toISOString());
  }
} catch {}
db.prepare("INSERT OR IGNORE INTO file_downloads (file_key, tool_id, downloads) VALUES ('TOTVSHub.exe', 'totvshub', 0)").run();
db.prepare("INSERT OR IGNORE INTO file_downloads (file_key, tool_id, downloads) VALUES ('TOTVSHub_Corp.exe', 'totvshub', 0)").run();

const stmtIncView = db.prepare(`
  INSERT INTO tool_stats (tool_id, views, downloads, accesses) VALUES (?, 1, 0, 0)
  ON CONFLICT(tool_id) DO UPDATE SET views = views + 1
`);
const stmtInsertDailyView = db.prepare(`
  INSERT OR IGNORE INTO daily_views (day_key, visitor_key, tool_id, created_at)
  VALUES (?, ?, ?, ?)
`);
const stmtIncToolDl = db.prepare(`
  INSERT INTO tool_stats (tool_id, views, downloads, accesses) VALUES (?, 0, 1, 0)
  ON CONFLICT(tool_id) DO UPDATE SET downloads = downloads + 1
`);
const stmtIncToolAccess = db.prepare(`
  INSERT INTO tool_stats (tool_id, views, downloads, accesses) VALUES (?, 0, 0, 1)
  ON CONFLICT(tool_id) DO UPDATE SET accesses = accesses + 1
`);
const stmtIncFileDl = db.prepare(`
  INSERT INTO file_downloads (file_key, tool_id, downloads) VALUES (?, ?, 1)
  ON CONFLICT(file_key) DO UPDATE SET downloads = downloads + 1
`);
const stmtLogDl = db.prepare(`
  INSERT INTO download_events (tool_id, file_key, ip, created_at) VALUES (?, ?, ?, ?)
`);
const stmtLogAccess = db.prepare(`
  INSERT INTO access_events (tool_id, target_url, ip, created_at) VALUES (?, ?, ?, ?)
`);
const stmtGetAllToolStats = db.prepare("SELECT tool_id, views, downloads, accesses FROM tool_stats");
const stmtGetAllFileDl = db.prepare("SELECT file_key, tool_id, downloads FROM file_downloads");

function getLocalDayKey() {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, "0");
  const d = String(now.getDate()).padStart(2, "0");
  return `${y}-${m}-${d}`;
}

function parseCookies(req) {
  const map = {};
  const raw = String(req.headers.cookie || "");
  if (!raw) return map;
  for (const part of raw.split(";")) {
    const idx = part.indexOf("=");
    if (idx <= 0) continue;
    const k = part.slice(0, idx).trim();
    const v = part.slice(idx + 1).trim();
    map[k] = decodeURIComponent(v);
  }
  return map;
}

function getVisitorKey(req, explicitVisitorId) {
  const ip = String(req.headers["x-forwarded-for"] || req.socket.remoteAddress || "").split(",")[0].trim();
  const ua = String(req.headers["user-agent"] || "").slice(0, 180);
  const seed = explicitVisitorId ? `vid:${explicitVisitorId}` : `ipua:${ip}|${ua}`;
  return crypto.createHash("sha256").update(seed).digest("hex").slice(0, 20);
}

function recordUniqueDailyView(req, toolId, explicitVisitorId) {
  const dayKey = getLocalDayKey();
  const safeTool = String(toolId || "hub").trim().toLowerCase().slice(0, 50) || "hub";
  const cookieName = `vd_dv_${safeTool.replace(/[^a-z0-9_-]/g, "_")}`;
  const cookies = parseCookies(req);
  if (cookies[cookieName] === dayKey) {
    return { counted: false, cookieHeader: null, dayKey };
  }
  const visitorKey = getVisitorKey(req, explicitVisitorId);
  const info = stmtInsertDailyView.run(dayKey, visitorKey, safeTool, new Date().toISOString());
  const counted = Boolean(info && info.changes > 0);
  if (counted) {
    stmtIncView.run(safeTool);
    broadcastStats();
  }
  const cookieHeader = `${cookieName}=${encodeURIComponent(dayKey)}; Path=/; Max-Age=86400; SameSite=Lax`;
  return { counted, cookieHeader, dayKey };
}

const stmtInsertSuggestion = db.prepare(`
  INSERT INTO suggestions (created_at, tool_id, author_name, rating, suggestion)
  VALUES (?, ?, ?, ?, ?)
`);
const stmtListSuggestions = db.prepare(`
  SELECT id, created_at, tool_id, author_name, rating, suggestion
  FROM suggestions
  ORDER BY id DESC
  LIMIT 100
`);

const stmtInsertComment = db.prepare(`
  INSERT INTO comments (created_at, tool_id, author_name, comment_text, rating)
  VALUES (?, ?, ?, ?, ?)
`);
const stmtFindCommentDup = db.prepare(`
  SELECT id FROM comments WHERE tool_id = ? AND author_name = ? AND created_at = ? LIMIT 1
`);
const stmtListCommentsByTool = db.prepare(`
  SELECT id, created_at, tool_id, author_name, comment_text, rating
  FROM comments
  WHERE tool_id = ?
  ORDER BY created_at DESC, id DESC
  LIMIT 100
`);
const stmtCountCommentsByTool = db.prepare(`
  SELECT tool_id, COUNT(*) AS total FROM comments GROUP BY tool_id
`);

// Importacao idempotente dos comentarios reais do ContentMaker (excluidos apenas testes e ponto isolado)
const REAL_CONTENTMAKER_COMMENTS = [
  { author: "Sabrina Aleixo", rating: 10, created_at: "2026-05-08T08:49:59.690-03:00", text: "Ferramenta prática e rápida para ajudar na edição de vídeo, Parabéns excelente inovação." },
  { author: "Jonatas Torres", rating: 10, created_at: "2026-05-13T16:50:15.440-03:00", text: "A ferramenta atendeu basicamente toda a necessidade operacional, é intuitiva e fácil de se usar, ajuda demais na criação de vídeo HowTo. Gostaria só de adicionar alguns detalhes que notei para refinamento:\n1 - Notei que a qualidade do vídeo original diminuiu levemente após a renderização, não sei se pelo formato ou por haver muitos cortes configurados;\n2 - Após a tentativa de renderização o título e o vídeo anexado são apagados, se ocorre algum erro como estouro do limite ou se após a visualização quiser excluir um corte precisa colocar novamente o título e anexar o vídeo." },
  { author: "Sabrina Aleixo", rating: 10, created_at: "2026-07-03T10:25:38.457-03:00", text: "Excelente ferramenta." },
  { author: "Jonatas Torres", rating: 10, created_at: "2026-07-07T17:11:55.363-03:00", text: "Até o momento a ferramenta supre a expectativa em facilitar a edição de vídeos, creio que as melhorias podem e são ajustadas conforme o uso, mas no geral a nota máxima é devido a ferramenta auxiliar completamente a necessidade de criação de conteúdo HowTo" },
  { author: "Helen Carvalho", rating: 10, created_at: "2026-07-16T16:32:52.360-03:00", text: "Maravilhoso!!! Parabéns" },
  { author: "Douglas Cavalcanti", rating: 10, created_at: "2026-07-20T14:39:34.480-03:00", text: "Muito bom!" },
  { author: "Rogerio Junior", rating: 10, created_at: "2026-07-24T08:31:53.510-03:00", text: "Otima plataforma" },
  { author: "D. Rosa", rating: 10, created_at: "2026-08-11T13:55:13.600-03:00", text: "Excelente experiencia até o momento" },
  { author: "Anônimo", rating: 10, created_at: "2026-08-31T15:26:08.937-03:00", text: "Muito show a ferramenta , facilita bastante na criação dos vídeos , nota 10!" },
  { author: "D. Rosa", rating: 10, created_at: "2026-09-14T17:45:06.413-03:00", text: "Muito prático, facilita o processo de publicação de vídeos e podemos executar outras tarefas enquanto a ferramenta trabalha na edição." },
  { author: "Sabrina Aleixo", rating: 10, created_at: "2026-09-22T13:57:54.663-03:00", text: "Excelente conteúdo." },
  { author: "Michelle Santos", rating: 10, created_at: "2026-09-30T20:59:53.897-03:00", text: "Excelente ferramenta no ganho de tempo, onde não precisamos nos preocupar com a edição principalmente ao inserir título e as vinhetas da TOTVS." },
  { author: "Amanda Souza", rating: 10, created_at: "2026-10-07T10:36:22.367-03:00", text: "Ótima Ferramenta" },
  { author: "Michelle Santos", rating: 10, created_at: "2026-10-22T21:19:10.643-03:00", text: "Ótima ferramenta. Veio para trazer agilidade e eficiência." },
  { author: "Poliana Garcia", rating: 10, created_at: "2026-10-27T10:49:00.967-03:00", text: "muito bom!" },
  { author: "Marcos da Costa", rating: 8, created_at: "2026-10-28T16:16:20.373-03:00", text: "Ter opção para acelerar um dos vídeos ou todos os vídeos da edição, para enquadrar no tempo máximo previsto pela governança; atualmente realizo este ajuste no capcut." },
  { author: "Marcos da Costa", rating: 5, created_at: "2026-10-28T16:25:49.393-03:00", text: "Reduzir a música de fundo de forma gradual entre a vinheta de abertura e o início do vídeo; aumentar a música de fundo de forma gradual entre o fim do vídeo e a Vinheta Institucional" },
  { author: "Marcos da Costa", rating: 5, created_at: "2026-10-28T16:31:43.010-03:00", text: "Ter uma opção para adicionar a voz de um robô e não aparecer a voz do analista. Em sites da internet existem opções para converter 'text to speech', onde podemos criar os áudios" },
  { author: "Marcos da Costa", rating: 7, created_at: "2026-10-29T15:16:32.690-03:00", text: "Aceitar caracteres especiais no título - exemplo 13º (décimo terceiro)" },
  { author: "Marcos da Costa", rating: 5, created_at: "2026-10-29T15:16:51.100-03:00", text: "aumentar o número de caracteres no campo 'Título da introdução do vídeo'" },
  { author: "Oswaldo Aivarone", rating: 10, created_at: "2026-11-03T15:37:42.650-03:00", text: "Ferramenta muito boa e útil. Parabéns" },
  { author: "Everton Santana", rating: 10, created_at: "2026-11-10T11:24:19.230-03:00", text: "Otimizamos bastante nosso tempo e aumentamos a produtividade." },
  { author: "Sabrina Aleixo", rating: 10, created_at: "2026-11-18T17:00:58.623-03:00", text: "Excelente ferramenta." },
  { author: "Thiago Prado", rating: 10, created_at: "2026-11-27T08:39:06.327-03:00", text: "Ferramenta muito importante, que proporciona um enorme ganho de tempo no processo de edição de vídeos." },
  { author: "Douglas Cavalcanti", rating: 10, created_at: "2026-12-10T09:49:38.960-03:00", text: "Excelente ferramenta" }
];

try {
  for (const c of REAL_CONTENTMAKER_COMMENTS) {
    const exists = stmtFindCommentDup.get("contentmaker", c.author, c.created_at);
    if (!exists) {
      stmtInsertComment.run(c.created_at, "contentmaker", c.author, c.text, c.rating);
    }
  }
} catch {}

// ============================================================================
// Presenca em Tempo Real via SSE (conexoes abertas de verdade)
// ============================================================================
const sseClients = new Map(); // res -> { toolId }

function getOnlineCounts() {
  const byTool = {};
  let total = 0;
  for (const info of sseClients.values()) {
    total++;
    const key = info.toolId || "hub";
    byTool[key] = (byTool[key] || 0) + 1;
  }
  return { total, byTool };
}

function buildStatsSnapshot() {
  const online = getOnlineCounts();
  const rows = stmtGetAllToolStats.all();
  const fileRows = stmtGetAllFileDl.all();
  const commentRows = stmtCountCommentsByTool.all();

  const tools = {};
  let totalViews = 0;
  let totalDownloads = 0;
  let totalAccesses = 0;

  for (const r of rows) {
    const acc = Number(r.accesses || 0);
    tools[r.tool_id] = {
      views: r.views,
      downloads: r.downloads,
      accesses: acc,
      online: online.byTool[r.tool_id] || 0
    };
    totalViews += r.views;
    totalDownloads += r.downloads;
    totalAccesses += acc;
  }

  for (const [k, cnt] of Object.entries(online.byTool)) {
    if (!tools[k]) tools[k] = { views: 0, downloads: 0, accesses: 0, online: cnt };
  }

  const files = {};
  for (const f of fileRows) {
    files[f.file_key] = f.downloads;
  }

  const commentsCount = {};
  for (const c of commentRows) {
    commentsCount[c.tool_id] = c.total;
  }

  return {
    onlineTotal: online.total,
    totalViews,
    totalDownloads,
    totalAccesses,
    tools,
    files,
    commentsCount,
    timestamp: new Date().toISOString()
  };
}

function broadcastStats() {
  const payload = `data: ${JSON.stringify(buildStatsSnapshot())}\n\n`;
  for (const res of Array.from(sseClients.keys())) {
    try {
      res.write(payload);
    } catch {
      sseClients.delete(res);
    }
  }
}

setInterval(() => {
  for (const res of Array.from(sseClients.keys())) {
    try {
      res.write(": ping\n\n");
    } catch {
      sseClients.delete(res);
    }
  }
}, 25000);

// ============================================================================
// Utilitarios de Arquivos, Versao, JSON e HTTP
// ============================================================================
function readAppVersion() {
  try {
    if (fs.existsSync(VERSION_FILE)) {
      const v = fs.readFileSync(VERSION_FILE, "utf8").trim().split(/\r?\n/)[0].trim();
      if (v) return v;
    }
  } catch {}
  return "3.19.0";
}

function formatSize(bytes) {
  if (!bytes || bytes <= 0) return "-";
  const mb = bytes / (1024 * 1024);
  if (mb >= 1) return mb.toFixed(2) + " MB";
  return Math.round(bytes / 1024) + " KB";
}

const fileMetaCache = new Map();

function getFileMeta(filePath) {
  try {
    if (!fs.existsSync(filePath)) return { exists: false, size: "-", bytes: 0, sha256: "indisponível" };
    const stat = fs.statSync(filePath);
    const key = filePath + ":" + stat.mtimeMs + ":" + stat.size;
    if (fileMetaCache.has(key)) return fileMetaCache.get(key);
    const buf = fs.readFileSync(filePath);
    const sha256 = crypto.createHash("sha256").update(buf).digest("hex");
    const meta = { exists: true, size: formatSize(stat.size), bytes: stat.size, sha256 };
    fileMetaCache.set(key, meta);
    if (fileMetaCache.size > 16) fileMetaCache.clear();
    return meta;
  } catch {
    return { exists: false, size: "-", bytes: 0, sha256: "indisponível" };
  }
}

function resolveBinary(kind) {
  const version = readAppVersion();
  const verFile = `TOTVSHub_v${version}.exe`;
  const lower = String(kind || "").toLowerCase();

  // Variante sem UAC (pasta Corp / Release_Corp) — sem 'Corp' no nome do .exe
  if (lower === "app" || lower === "corp" || lower === "totvshub_corp.exe") {
    const candidates = [
      path.join(ROOT_DIR, "Dist_Protected", "Corp", verFile),
      path.join(ROOT_DIR, "Release_Corp", verFile),
      path.join(ROOT_DIR, "Dist_Protected", "Corp", "TOTVSHub.exe"),
      path.join(ROOT_DIR, "Release_Corp", "TOTVSHub.exe"),
      path.join(ROOT_DIR, "Dist_Protected", "TOTVSHub_Corp.exe"),
      path.join(ROOT_DIR, "TOTVSHub_Corp.exe")
    ];
    for (const p of candidates) {
      if (fs.existsSync(p)) return p;
    }
    return null;
  }

  // Variante Padrao (Admin)
  if (lower === "admin" || lower === "totvshub.exe" || /^totvshub_v[\d.]+\.exe$/i.test(lower)) {
    const candidates = [
      path.join(ROOT_DIR, "Dist_Protected", verFile),
      path.join(ROOT_DIR, "Release_All", verFile),
      path.join(ROOT_DIR, "Dist_Protected", "TOTVSHub.exe"),
      path.join(ROOT_DIR, verFile),
      path.join(ROOT_DIR, "TOTVSHub.exe")
    ];
    for (const p of candidates) {
      if (fs.existsSync(p)) return p;
    }
    return null;
  }
  return null;
}

function readJsonBody(req, maxBytes = 64 * 1024) {
  return new Promise((resolve, reject) => {
    let raw = "";
    let size = 0;
    req.on("data", (chunk) => {
      size += chunk.length;
      if (size > maxBytes) {
        reject(new Error("Payload muito grande"));
        req.destroy();
        return;
      }
      raw += chunk.toString("utf8");
    });
    req.on("end", () => {
      try {
        resolve(raw ? JSON.parse(raw) : {});
      } catch {
        reject(new Error("JSON inválido"));
      }
    });
    req.on("error", reject);
  });
}

function sendJson(res, status, obj) {
  res.writeHead(status, {
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Headers": "Content-Type",
    "Access-Control-Allow-Methods": "GET, POST, OPTIONS"
  });
  res.end(JSON.stringify(obj));
}

function renderHtml(filePath, replacements) {
  let html = fs.readFileSync(filePath, "utf8");
  for (const [key, val] of Object.entries(replacements)) {
    html = html.split("{{" + key + "}}").join(String(val));
  }
  return html;
}

const MIME = {
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".svg": "image/svg+xml",
  ".ico": "image/x-icon",
  ".webp": "image/webp",
  ".css": "text/css; charset=utf-8",
  ".js": "application/javascript; charset=utf-8"
};

const server = http.createServer(async (req, res) => {
  const urlObj = new URL(req.url, "http://localhost");
  const pathname = urlObj.pathname;

  if (req.method === "OPTIONS") {
    return sendJson(res, 204, {});
  }

  // Redirecionamentos amigaveis
  if (pathname === "/" || pathname === "") {
    res.writeHead(302, { Location: HUB_PATH });
    return res.end();
  }
  if (pathname === "/viniciusdomingues" || pathname.startsWith("/viniciusdomingues/")) {
    const rest = pathname.slice("/viniciusdomingues".length);
    res.writeHead(302, { Location: HUB_PATH + rest + urlObj.search });
    return res.end();
  }
  if (pathname === "/totvshub-vinicius-domingues" || pathname === "/totvshub-vinicius-domingues/") {
    res.writeHead(302, { Location: TOTVSHUB_PATH });
    return res.end();
  }

  // Health
  if (pathname === "/health") {
    return sendJson(res, 200, {
      status: "ok",
      service: "VINICIUS DOMINGUES Portal",
      database: path.basename(DB_PATH),
      version: readAppVersion(),
      port: PORT,
      routes: [HUB_PATH, TOTVSHUB_PATH, CONTENTMAKER_PATH, SCOPE_PATH],
      stats: buildStatsSnapshot()
    });
  }

  // API JSON de estatisticas
  if (pathname === "/api/stats") {
    return sendJson(res, 200, buildStatsSnapshot());
  }

  // API: Registro de visualizacao unica por dia/pessoa
  if (pathname === "/api/track/view" && req.method === "POST") {
    try {
      const body = await readJsonBody(req);
      const toolId = String(body.tool_id || "hub").trim().toLowerCase().slice(0, 60) || "hub";
      const visitorId = String(body.visitor_id || "").trim().slice(0, 64);
      const result = recordUniqueDailyView(req, toolId, visitorId);
      const headers = {
        "Content-Type": "application/json; charset=utf-8",
        "Cache-Control": "no-store",
        "Access-Control-Allow-Origin": "*"
      };
      if (result.cookieHeader) headers["Set-Cookie"] = result.cookieHeader;
      res.writeHead(200, headers);
      return res.end(JSON.stringify({ ok: true, counted: result.counted, day: result.dayKey, stats: buildStatsSnapshot() }));
    } catch (err) {
      return sendJson(res, 400, { ok: false, error: err.message || "Erro ao registrar view." });
    }
  }

  // API: Registro de acessos a plataformas, apps e gems
  if (pathname === "/api/track/access" && req.method === "POST") {
    try {
      const body = await readJsonBody(req);
      const toolId = String(body.tool_id || "hub").trim().toLowerCase().slice(0, 60) || "hub";
      const targetUrl = String(body.target_url || "").trim().slice(0, 300);
      stmtIncToolAccess.run(toolId);
      stmtLogAccess.run(toolId, targetUrl, String(req.socket.remoteAddress || ""), new Date().toISOString());
      broadcastStats();
      const snap = buildStatsSnapshot();
      return sendJson(res, 200, {
        ok: true,
        tool_id: toolId,
        accesses: (snap.tools[toolId] && snap.tools[toolId].accesses) || 0,
        totalAccesses: snap.totalAccesses
      });
    } catch (err) {
      return sendJson(res, 400, { ok: false, error: err.message || "Erro ao registrar acesso." });
    }
  }

  // Manifesto de auto-update do TOTVSHub
  if (pathname === "/api/totvshub/version" || pathname === TOTVSHUB_PATH + "/version.json" || pathname === "/api/version") {
    const version = readAppVersion();
    const verFile = `TOTVSHub_v${version}.exe`;
    const stdMeta = getFileMeta(resolveBinary("admin"));
    const corpMeta = getFileMeta(resolveBinary("corp"));
    const hostHeader = (req.headers.host || ("10.171.83.139:" + PORT)).trim();
    const origin = "http://" + hostHeader;
    return sendJson(res, 200, {
      version,
      downloadUrl: origin + TOTVSHUB_PATH + "/download/admin/" + verFile,
      corpDownloadUrl: origin + TOTVSHUB_PATH + "/download/corp/" + verFile,
      sha256: stdMeta.exists ? stdMeta.sha256 : "",
      corpSha256: corpMeta.exists ? corpMeta.sha256 : "",
      sizeBytes: stdMeta.bytes || 0,
      corpSizeBytes: corpMeta.bytes || 0,
      portalUrl: origin + TOTVSHUB_PATH,
      changelog: "Nova versão TOTVSHub v" + version + " disponível no portal (" + origin + TOTVSHUB_PATH + "). O download e o reinício serão feitos automaticamente."
    });
  }

  // API: Sugestoes de melhoria (banco vinicius-domingues.db)
  if (pathname === "/api/suggestions") {
    if (req.method === "GET") {
      const items = stmtListSuggestions.all();
      return sendJson(res, 200, { ok: true, items });
    }
    if (req.method === "POST") {
      try {
        const body = await readJsonBody(req);
        const authorName = String(body.author_name || body.nome || "").trim().slice(0, 80);
        const toolId = String(body.tool_id || body.ferramenta || "Geral").trim().slice(0, 60) || "Geral";
        const ratingNum = Math.max(1, Math.min(5, parseInt(body.rating || body.nota || "5", 10) || 5));
        const suggestion = String(body.suggestion || body.sugestao || "").trim().slice(0, 2000);

        if (!authorName || authorName.length < 2) {
          return sendJson(res, 400, { ok: false, error: "Informe seu nome para enviar a sugestão." });
        }
        if (!suggestion || suggestion.length < 3) {
          return sendJson(res, 400, { ok: false, error: "Descreva sua sugestão de melhoria." });
        }

        const nowIso = new Date().toISOString();
        const info = stmtInsertSuggestion.run(nowIso, toolId, authorName, ratingNum, suggestion);
        return sendJson(res, 201, {
          ok: true,
          id: Number(info.lastInsertRowid),
          created_at: nowIso,
          tool_id: toolId,
          author_name: authorName,
          rating: ratingNum,
          suggestion
        });
      } catch (err) {
        return sendJson(res, 400, { ok: false, error: err.message || "Erro ao salvar sugestão." });
      }
    }
  }

  // API: Comentarios por ferramenta (banco vinicius-domingues.db)
  if (pathname === "/api/comments") {
    if (req.method === "GET") {
      const toolId = String(urlObj.searchParams.get("tool") || "totvshub").trim().toLowerCase().slice(0, 60);
      const items = stmtListCommentsByTool.all(toolId);
      return sendJson(res, 200, { ok: true, tool: toolId, items });
    }
    if (req.method === "POST") {
      try {
        const body = await readJsonBody(req);
        const toolId = String(body.tool_id || body.tool || "totvshub").trim().toLowerCase().slice(0, 60);
        const authorName = String(body.author_name || body.nome || "").trim().slice(0, 80);
        const commentText = String(body.comment_text || body.comentario || "").trim().slice(0, 1500);

        if (!authorName || authorName.length < 2) {
          return sendJson(res, 400, { ok: false, error: "Informe seu nome para comentar." });
        }
        if (!commentText || commentText.length < 2) {
          return sendJson(res, 400, { ok: false, error: "Escreva um comentário antes de enviar." });
        }

        const nowIso = new Date().toISOString();
        const ratingVal = body.rating !== undefined && body.rating !== null ? Math.max(1, Math.min(10, parseInt(body.rating, 10) || 10)) : null;
        const info = stmtInsertComment.run(nowIso, toolId, authorName, commentText, ratingVal);
        broadcastStats();
        return sendJson(res, 201, {
          ok: true,
          item: {
            id: Number(info.lastInsertRowid),
            created_at: nowIso,
            tool_id: toolId,
            author_name: authorName,
            comment_text: commentText,
            rating: ratingVal
          }
        });
      } catch (err) {
        return sendJson(res, 400, { ok: false, error: err.message || "Erro ao publicar comentário." });
      }
    }
  }

  // SSE: Presenca em tempo real
  if (pathname === "/api/presence") {
    const toolId = (urlObj.searchParams.get("tool") || "hub").trim().toLowerCase().slice(0, 40) || "hub";
    res.writeHead(200, {
      "Content-Type": "text/event-stream; charset=utf-8",
      "Cache-Control": "no-cache, no-transform",
      "Connection": "keep-alive",
      "Access-Control-Allow-Origin": "*"
    });
    sseClients.set(res, { toolId });
    broadcastStats();

    req.on("close", () => {
      sseClients.delete(res);
      broadcastStats();
    });
    return;
  }

  // Hub principal: /vinicius.domingues
  if (pathname === HUB_PATH || pathname === HUB_PATH + "/") {
    try {
      let viewCookie = null;
      if (req.method === "GET") {
        const resView = recordUniqueDailyView(req, "hub", "");
        viewCookie = resView.cookieHeader;
      }
      const version = readAppVersion();
      const snap = buildStatsSnapshot();
      const th = snap.tools.totvshub || { online: 0, views: 0, downloads: 0, accesses: 0 };
      const cm = snap.tools.contentmaker || { online: 0, views: 0, downloads: 0, accesses: 0 };
      const sc = snap.tools.scope || { online: 0, views: 0, downloads: 0, accesses: 0 };

      const html = renderHtml(HUB_HTML_PATH, {
        VERSION: version,
        ONLINE_TOTAL: snap.onlineTotal,
        VIEWS_TOTAL: snap.totalViews,
        ACCESSES_TOTAL: snap.totalAccesses,
        DOWNLOADS_TOTAL: snap.totalDownloads,
        TOTVSHUB_DOWNLOADS: th.downloads,
        CONTENTMAKER_ACCESSES: cm.accesses,
        SCOPE_ACCESSES: sc.accesses
      });

      const headers = { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" };
      if (viewCookie) headers["Set-Cookie"] = viewCookie;
      res.writeHead(200, headers);
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar portal: " + err.message);
    }
  }

  // Pagina TOTVSHub: /vinicius.domingues/totvshub
  if (pathname === TOTVSHUB_PATH || pathname === TOTVSHUB_PATH + "/") {
    try {
      let viewCookie = null;
      if (req.method === "GET") {
        const resView = recordUniqueDailyView(req, "totvshub", "");
        viewCookie = resView.cookieHeader;
      }
      const version = readAppVersion();
      const appMeta = getFileMeta(resolveBinary("app"));
      const snap = buildStatsSnapshot();
      const th = snap.tools.totvshub || { online: 0, views: 0, downloads: 0, accesses: 0 };

      const html = renderHtml(TOTVSHUB_HTML_PATH, {
        VERSION: version,
        ONLINE_TOTAL: snap.onlineTotal,
        APP_SIZE: appMeta.size,
        APP_SHA: appMeta.sha256,
        APP_SHA_SHORT: appMeta.sha256.slice(0, 16) + "...",
        TOTVSHUB_DOWNLOADS: th.downloads,
        TOTVSHUB_ACCESSES: th.accesses
      });

      const headers = { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" };
      if (viewCookie) headers["Set-Cookie"] = viewCookie;
      res.writeHead(200, headers);
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar pagina TOTVSHub: " + err.message);
    }
  }

  // Pagina ContentMaker: /vinicius.domingues/contentmaker
  if (pathname === CONTENTMAKER_PATH || pathname === CONTENTMAKER_PATH + "/") {
    try {
      let viewCookie = null;
      if (req.method === "GET") {
        const resView = recordUniqueDailyView(req, "contentmaker", "");
        viewCookie = resView.cookieHeader;
      }
      const snap = buildStatsSnapshot();
      const cm = snap.tools.contentmaker || { accesses: 0 };
      const html = renderHtml(CONTENTMAKER_HTML_PATH, {
        ONLINE_TOTAL: snap.onlineTotal,
        CONTENTMAKER_ACCESSES: cm.accesses
      });
      const headers = { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" };
      if (viewCookie) headers["Set-Cookie"] = viewCookie;
      res.writeHead(200, headers);
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar pagina ContentMaker: " + err.message);
    }
  }

  // Pagina Scope: /vinicius.domingues/scope
  if (pathname === SCOPE_PATH || pathname === SCOPE_PATH + "/") {
    try {
      let viewCookie = null;
      if (req.method === "GET") {
        const resView = recordUniqueDailyView(req, "scope", "");
        viewCookie = resView.cookieHeader;
      }
      const snap = buildStatsSnapshot();
      const sc = snap.tools.scope || { accesses: 0 };
      const html = renderHtml(SCOPE_HTML_PATH, {
        ONLINE_TOTAL: snap.onlineTotal,
        SCOPE_ACCESSES: sc.accesses
      });
      const headers = { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" };
      if (viewCookie) headers["Set-Cookie"] = viewCookie;
      res.writeHead(200, headers);
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar pagina Scope: " + err.message);
    }
  }

  // Paginas de Documentacao: /totvshub/docs, /contentmaker/docs, /scope/docs
  const docRouteMap = {
    [TOTVSHUB_PATH + "/docs"]: { file: DOCS_TOTVSHUB_HTML_PATH, tool: "totvshub" },
    [TOTVSHUB_PATH + "/docs/"]: { file: DOCS_TOTVSHUB_HTML_PATH, tool: "totvshub" },
    [CONTENTMAKER_PATH + "/docs"]: { file: DOCS_CONTENTMAKER_HTML_PATH, tool: "contentmaker" },
    [CONTENTMAKER_PATH + "/docs/"]: { file: DOCS_CONTENTMAKER_HTML_PATH, tool: "contentmaker" },
    [SCOPE_PATH + "/docs"]: { file: DOCS_SCOPE_HTML_PATH, tool: "scope" },
    [SCOPE_PATH + "/docs/"]: { file: DOCS_SCOPE_HTML_PATH, tool: "scope" }
  };

  if (docRouteMap[pathname]) {
    try {
      const cfg = docRouteMap[pathname];
      const snap = buildStatsSnapshot();
      const html = renderHtml(cfg.file, {
        VERSION: readAppVersion(),
        ONLINE_TOTAL: snap.onlineTotal
      });
      res.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" });
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar documentacao: " + err.message);
    }
  }

  // Assets (CSS, JS, imagens)
  if (
    pathname.startsWith(HUB_PATH + "/assets/") ||
    pathname.startsWith(TOTVSHUB_PATH + "/assets/") ||
    pathname.startsWith(CONTENTMAKER_PATH + "/assets/") ||
    pathname.startsWith(SCOPE_PATH + "/assets/")
  ) {
    const fileName = path.basename(pathname);
    const fullPath = path.join(ASSETS_DIR, fileName);
    if (!fs.existsSync(fullPath)) {
      res.writeHead(404);
      return res.end("Asset nao encontrado");
    }
    const ext = path.extname(fileName).toLowerCase();
    res.writeHead(200, {
      "Content-Type": MIME[ext] || "application/octet-stream",
      "Cache-Control": ext === ".css" || ext === ".js" ? "no-cache" : "public, max-age=300"
    });
    return fs.createReadStream(fullPath).pipe(res);
  }

  // Download TOTVSHub (sem 'Corp' no nome do .exe, com versao incluida: TOTVSHub_vX.Y.Z.exe)
  // - /download ou /download/app ou /download/corp/... -> entrega binario sem UAC como TOTVSHub_vX.Y.Z.exe
  // - /download/admin/... ou /download/TOTVSHub.exe -> entrega binario Admin como TOTVSHub_vX.Y.Z.exe
  // - /download/TOTVSHub_Corp.exe -> alias legado de compatibilidade para auto-update antigo
  if (pathname === TOTVSHUB_PATH + "/download" || pathname.startsWith(TOTVSHUB_PATH + "/download/")) {
    const version = readAppVersion();
    const verFileName = `TOTVSHub_v${version}.exe`;
    const subPath = pathname.slice((TOTVSHUB_PATH + "/download").length).replace(/^\/+/, "");
    let kind = "app";
    if (subPath.toLowerCase().startsWith("admin/")) kind = "admin";
    else if (subPath.toLowerCase().startsWith("corp/")) kind = "corp";
    else if (subPath.toLowerCase() === "totvshub.exe") kind = "admin";
    else if (subPath.toLowerCase() === "totvshub_corp.exe") kind = "corp";
    else if (subPath === "" || subPath.toLowerCase() === "app" || /^totvshub_v[\d.]+\.exe$/i.test(subPath)) kind = "app";

    const target = resolveBinary(kind);
    if (!target || !fs.existsSync(target)) {
      res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Arquivo nao encontrado");
    }
    const downloadFileName = verFileName;
    const stat = fs.statSync(target);
    if (req.method === "GET") {
      try {
        stmtIncToolDl.run("totvshub");
        stmtIncFileDl.run(downloadFileName, "totvshub");
        stmtLogDl.run("totvshub", downloadFileName, String(req.socket.remoteAddress || ""), new Date().toISOString());
        broadcastStats();
      } catch {}
    }
    res.writeHead(200, {
      "Content-Type": "application/octet-stream",
      "Content-Disposition": `attachment; filename="${downloadFileName}"`,
      "Content-Length": stat.size
    });
    if (req.method === "HEAD") return res.end();
    return fs.createReadStream(target).pipe(res);
  }

  res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
  res.end("Pagina nao encontrada. Acesse " + HUB_PATH);
});

server.listen(PORT, "0.0.0.0", () => {
  console.log(`[VINICIUS DOMINGUES Portal] Ativo em http://10.171.83.139:${PORT}${HUB_PATH}`);
  console.log(`[VINICIUS DOMINGUES Portal] Banco de dados: ${DB_PATH}`);
});
