const http = require("http");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const { DatabaseSync } = require("node:sqlite");

const PORT = parseInt(process.env.PORT || "7777", 10);
const HUB_PATH = "/viniciusdomingues";
const TOTVSHUB_PATH = "/viniciusdomingues/totvshub";
const ROOT_DIR = path.resolve(__dirname, "..");
const HUB_HTML_PATH = path.join(__dirname, "hub.html");
const TOTVSHUB_HTML_PATH = path.join(__dirname, "index.html");
const ASSETS_DIR = path.join(__dirname, "assets");
const VERSION_FILE = path.join(ROOT_DIR, "telemetry-service", "versao.txt");
const DB_PATH = process.env.PORTAL_DB_PATH || path.join(__dirname, "landing_stats.db");

// ============================================================================
// SQLite Persistente (visualizacoes e downloads por ferramenta e arquivo)
// ============================================================================
const db = new DatabaseSync(DB_PATH);
db.exec("PRAGMA journal_mode = WAL;");
db.exec("PRAGMA busy_timeout = 5000;");
db.exec(`
  CREATE TABLE IF NOT EXISTS tool_stats (
    tool_id TEXT PRIMARY KEY,
    views INTEGER NOT NULL DEFAULT 0,
    downloads INTEGER NOT NULL DEFAULT 0
  );
  CREATE TABLE IF NOT EXISTS file_downloads (
    file_key TEXT PRIMARY KEY,
    tool_id TEXT NOT NULL,
    downloads INTEGER NOT NULL DEFAULT 0
  );
  CREATE TABLE IF NOT EXISTS download_events (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    tool_id TEXT NOT NULL,
    file_name TEXT NOT NULL,
    ip TEXT NOT NULL DEFAULT '',
    created_at TEXT NOT NULL
  );
`);

db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads) VALUES ('hub', 0, 0)").run();
db.prepare("INSERT OR IGNORE INTO tool_stats (tool_id, views, downloads) VALUES ('totvshub', 0, 0)").run();
db.prepare("INSERT OR IGNORE INTO file_downloads (file_key, tool_id, downloads) VALUES ('TOTVSHub.exe', 'totvshub', 0)").run();
db.prepare("INSERT OR IGNORE INTO file_downloads (file_key, tool_id, downloads) VALUES ('TOTVSHub_Corp.exe', 'totvshub', 0)").run();

const stmtIncView = db.prepare(`
  INSERT INTO tool_stats (tool_id, views, downloads) VALUES (?, 1, 0)
  ON CONFLICT(tool_id) DO UPDATE SET views = views + 1
`);
const stmtIncToolDl = db.prepare(`
  INSERT INTO tool_stats (tool_id, views, downloads) VALUES (?, 0, 1)
  ON CONFLICT(tool_id) DO UPDATE SET downloads = downloads + 1
`);
const stmtIncFileDl = db.prepare(`
  INSERT INTO file_downloads (file_key, tool_id, downloads) VALUES (?, ?, 1)
  ON CONFLICT(file_key) DO UPDATE SET downloads = downloads + 1
`);
const stmtLogDl = db.prepare(
  "INSERT INTO download_events (tool_id, file_name, ip, created_at) VALUES (?, ?, ?, ?)"
);
const stmtAllToolStats = db.prepare("SELECT tool_id, views, downloads FROM tool_stats");
const stmtAllFileDls = db.prepare("SELECT file_key, tool_id, downloads FROM file_downloads");

// ============================================================================
// Presenca ao vivo via SSE (pessoas visualizando agora)
// ============================================================================
const sseClients = new Map(); // res -> { toolId }

function buildStatsSnapshot() {
  const toolRows = stmtAllToolStats.all();
  const fileRows = stmtAllFileDls.all();

  const onlineByTool = {};
  let onlineTotal = 0;
  for (const [, info] of sseClients.entries()) {
    onlineTotal++;
    onlineByTool[info.toolId] = (onlineByTool[info.toolId] || 0) + 1;
  }

  const tools = {};
  let totalViews = 0;
  let totalDownloads = 0;

  for (const r of toolRows) {
    const views = Number(r.views || 0);
    const downloads = Number(r.downloads || 0);
    totalViews += views;
    totalDownloads += downloads;
    tools[r.tool_id] = {
      views,
      downloads,
      online: onlineByTool[r.tool_id] || 0
    };
  }

  const files = {};
  for (const f of fileRows) {
    files[f.file_key] = Number(f.downloads || 0);
  }

  return {
    onlineTotal,
    totalViews,
    totalDownloads,
    tools,
    files
  };
}

function broadcastStats() {
  if (sseClients.size === 0) return;
  const payload = "data: " + JSON.stringify(buildStatsSnapshot()) + "\n\n";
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
// Helpers de versao e arquivos
// ============================================================================
function readAppVersion() {
  try {
    if (fs.existsSync(VERSION_FILE)) {
      const v = fs.readFileSync(VERSION_FILE, "utf8").trim().split(/\r?\n/)[0].trim();
      if (v) return v;
    }
  } catch {}
  return "3.18.0";
}

function formatSize(bytes) {
  if (!bytes || bytes <= 0) return "-";
  if (bytes >= 1024 * 1024) return (bytes / (1024 * 1024)).toFixed(2) + " MB";
  return Math.round(bytes / 1024) + " KB";
}

const fileMetaCache = new Map();

function getFileMeta(filePath) {
  try {
    if (!fs.existsSync(filePath)) return { exists: false, size: "-", sha256: "indisponível" };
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
    return { exists: false, size: "-", sha256: "indisponível" };
  }
}

function resolveBinary(name) {
  if (name === "TOTVSHub.exe") {
    const p1 = path.join(ROOT_DIR, "Dist_Protected", "TOTVSHub.exe");
    const p2 = path.join(ROOT_DIR, "TOTVSHub.exe");
    return fs.existsSync(p1) ? p1 : p2;
  }
  if (name === "TOTVSHub_Corp.exe") {
    const p1 = path.join(ROOT_DIR, "Dist_Protected", "TOTVSHub_Corp.exe");
    const p2 = path.join(ROOT_DIR, "TOTVSHub_Corp.exe");
    return fs.existsSync(p1) ? p1 : p2;
  }
  return null;
}

const MIME = {
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".svg": "image/svg+xml",
  ".ico": "image/x-icon",
  ".webp": "image/webp"
};

const server = http.createServer((req, res) => {
  const urlObj = new URL(req.url, "http://localhost");
  const pathname = urlObj.pathname;

  // Redirecionamentos amigaveis
  if (pathname === "/" || pathname === "") {
    res.writeHead(302, { Location: HUB_PATH });
    return res.end();
  }
  if (pathname === "/totvshub-vinicius-domingues" || pathname === "/totvshub-vinicius-domingues/") {
    res.writeHead(302, { Location: TOTVSHUB_PATH });
    return res.end();
  }

  // Health
  if (pathname === "/health") {
    res.writeHead(200, { "Content-Type": "application/json; charset=utf-8" });
    return res.end(JSON.stringify({
      status: "ok",
      service: "TOTVSHub Portal",
      version: readAppVersion(),
      port: PORT,
      hub: HUB_PATH,
      totvshub: TOTVSHUB_PATH,
      stats: buildStatsSnapshot()
    }, null, 2));
  }

  // API JSON de estatisticas
  if (pathname === "/api/stats") {
    res.writeHead(200, {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store",
      "Access-Control-Allow-Origin": "*"
    });
    return res.end(JSON.stringify(buildStatsSnapshot()));
  }

  // Manifesto de auto-update do TOTVSHub (consulta versao, URLs diretas .exe e SHA-256)
  if (pathname === "/api/totvshub/version" || pathname === TOTVSHUB_PATH + "/version.json" || pathname === "/api/version") {
    const version = readAppVersion();
    const stdMeta = getFileMeta(resolveBinary("TOTVSHub.exe"));
    const corpMeta = getFileMeta(resolveBinary("TOTVSHub_Corp.exe"));
    const hostHeader = (req.headers.host || ("10.171.83.139:" + PORT)).trim();
    const origin = "http://" + hostHeader;
    const payload = {
      version,
      downloadUrl: origin + TOTVSHUB_PATH + "/download/TOTVSHub.exe",
      corpDownloadUrl: origin + TOTVSHUB_PATH + "/download/TOTVSHub_Corp.exe",
      sha256: stdMeta.exists ? stdMeta.sha256 : "",
      corpSha256: corpMeta.exists ? corpMeta.sha256 : "",
      sizeBytes: stdMeta.bytes || 0,
      corpSizeBytes: corpMeta.bytes || 0,
      portalUrl: origin + TOTVSHUB_PATH,
      changelog: "Nova versão TOTVSHub v" + version + " disponível no portal (" + origin + TOTVSHUB_PATH + "). O download e o reinício serão feitos automaticamente."
    };
    res.writeHead(200, {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store",
      "Access-Control-Allow-Origin": "*"
    });
    return res.end(JSON.stringify(payload, null, 2));
  }

  // SSE: Presenca em tempo real (quantas pessoas estao visualizando agora)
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

  // Hub principal: /viniciusdomingues
  if (pathname === HUB_PATH || pathname === HUB_PATH + "/") {
    try {
      if (req.method === "GET") {
        stmtIncView.run("hub");
        broadcastStats();
      }
      const version = readAppVersion();
      const snap = buildStatsSnapshot();
      const th = snap.tools.totvshub || { online: 0, views: 0, downloads: 0 };

      let html = fs.readFileSync(HUB_HTML_PATH, "utf8");
      html = html
        .replace(/\{\{VERSION\}\}/g, version)
        .replace(/\{\{ONLINE_TOTAL\}\}/g, String(snap.onlineTotal))
        .replace(/\{\{VIEWS_TOTAL\}\}/g, String(snap.totalViews))
        .replace(/\{\{DOWNLOADS_TOTAL\}\}/g, String(snap.totalDownloads))
        .replace(/\{\{TOTVSHUB_ONLINE\}\}/g, String(th.online))
        .replace(/\{\{TOTVSHUB_VIEWS\}\}/g, String(th.views))
        .replace(/\{\{TOTVSHUB_DOWNLOADS\}\}/g, String(th.downloads));

      res.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" });
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar portal: " + err.message);
    }
  }

  // Pagina TOTVSHub: /viniciusdomingues/totvshub
  if (pathname === TOTVSHUB_PATH || pathname === TOTVSHUB_PATH + "/") {
    try {
      if (req.method === "GET") {
        stmtIncView.run("totvshub");
        broadcastStats();
      }
      const version = readAppVersion();
      const stdMeta = getFileMeta(resolveBinary("TOTVSHub.exe"));
      const corpMeta = getFileMeta(resolveBinary("TOTVSHub_Corp.exe"));
      const snap = buildStatsSnapshot();
      const th = snap.tools.totvshub || { online: 0, views: 0, downloads: 0 };

      let html = fs.readFileSync(TOTVSHUB_HTML_PATH, "utf8");
      html = html
        .replace(/\{\{VERSION\}\}/g, version)
        .replace(/\{\{STD_SIZE\}\}/g, stdMeta.size)
        .replace(/\{\{CORP_SIZE\}\}/g, corpMeta.size)
        .replace(/\{\{STD_SHA\}\}/g, stdMeta.sha256)
        .replace(/\{\{CORP_SHA\}\}/g, corpMeta.sha256)
        .replace(/\{\{STD_SHA_SHORT\}\}/g, stdMeta.sha256.slice(0, 16) + "...")
        .replace(/\{\{TOTVSHUB_ONLINE\}\}/g, String(th.online))
        .replace(/\{\{TOTVSHUB_VIEWS\}\}/g, String(th.views))
        .replace(/\{\{TOTVSHUB_DOWNLOADS\}\}/g, String(th.downloads))
        .replace(/\{\{STD_DOWNLOADS\}\}/g, String(snap.files["TOTVSHub.exe"] || 0))
        .replace(/\{\{CORP_DOWNLOADS\}\}/g, String(snap.files["TOTVSHub_Corp.exe"] || 0));

      res.writeHead(200, { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-cache" });
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar pagina TOTVSHub: " + err.message);
    }
  }

  // Assets (imagens)
  if (pathname.startsWith(HUB_PATH + "/assets/") || pathname.startsWith(TOTVSHUB_PATH + "/assets/")) {
    const fileName = path.basename(pathname);
    const fullPath = path.join(ASSETS_DIR, fileName);
    if (!fs.existsSync(fullPath)) {
      res.writeHead(404);
      return res.end("Asset nao encontrado");
    }
    const ext = path.extname(fileName).toLowerCase();
    res.writeHead(200, {
      "Content-Type": MIME[ext] || "application/octet-stream",
      "Cache-Control": "public, max-age=300"
    });
    return fs.createReadStream(fullPath).pipe(res);
  }

  // Download TOTVSHub (incrementa contador persistente em GET)
  if (pathname.startsWith(TOTVSHUB_PATH + "/download/")) {
    const fileName = path.basename(pathname);
    const target = resolveBinary(fileName);
    if (!target || !fs.existsSync(target)) {
      res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Arquivo nao encontrado");
    }
    const stat = fs.statSync(target);
    if (req.method === "GET") {
      try {
        stmtIncToolDl.run("totvshub");
        stmtIncFileDl.run(fileName, "totvshub");
        stmtLogDl.run("totvshub", fileName, String(req.socket.remoteAddress || ""), new Date().toISOString());
        broadcastStats();
      } catch {}
    }
    res.writeHead(200, {
      "Content-Type": "application/octet-stream",
      "Content-Disposition": `attachment; filename="${fileName}"`,
      "Content-Length": stat.size
    });
    if (req.method === "HEAD") return res.end();
    return fs.createReadStream(target).pipe(res);
  }

  res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
  res.end("Pagina nao encontrada. Acesse " + HUB_PATH + " ou " + TOTVSHUB_PATH);
});

server.listen(PORT, "0.0.0.0", () => {
  console.log(`[TOTVSHub Portal] Ativo em http://10.171.83.139:${PORT}${HUB_PATH}`);
  console.log(`[TOTVSHub Portal] TOTVSHub em http://10.171.83.139:${PORT}${TOTVSHUB_PATH}`);
});
