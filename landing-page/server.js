const http = require("http");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");

const PORT = parseInt(process.env.PORT || "6000", 10);
const SAFE_BROWSER_PORT = parseInt(process.env.SAFE_PORT || "6060", 10);
const BASE_PATH = "/totvshub-vinicius-domingues";
const ROOT_DIR = path.resolve(__dirname, "..");
const HTML_PATH = path.join(__dirname, "index.html");
const ASSETS_DIR = path.join(__dirname, "assets");
const VERSION_FILE = path.join(ROOT_DIR, "telemetry-service", "versao.txt");

function readAppVersion() {
  try {
    if (fs.existsSync(VERSION_FILE)) {
      const v = fs.readFileSync(VERSION_FILE, "utf8").trim().split(/\r?\n/)[0].trim();
      if (v) return v;
    }
  } catch {}
  return "3.16.0";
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
    fileMetaCache.clear();
    fileMetaCache.set(key, meta);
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

  if (pathname === "/" || pathname === "") {
    res.writeHead(302, { Location: BASE_PATH });
    return res.end();
  }

  if (pathname === "/health") {
    res.writeHead(200, { "Content-Type": "application/json; charset=utf-8" });
    return res.end(JSON.stringify({ status: "ok", service: "TOTVSHub Landing Page", version: readAppVersion(), url: BASE_PATH }));
  }

  if (pathname === BASE_PATH || pathname === BASE_PATH + "/") {
    try {
      const version = readAppVersion();
      const stdMeta = getFileMeta(resolveBinary("TOTVSHub.exe"));
      const corpMeta = getFileMeta(resolveBinary("TOTVSHub_Corp.exe"));
      let html = fs.readFileSync(HTML_PATH, "utf8");
      html = html
        .replace(/\{\{VERSION\}\}/g, version)
        .replace(/\{\{STD_SIZE\}\}/g, stdMeta.size)
        .replace(/\{\{CORP_SIZE\}\}/g, corpMeta.size)
        .replace(/\{\{STD_SHA\}\}/g, stdMeta.sha256)
        .replace(/\{\{CORP_SHA\}\}/g, corpMeta.sha256)
        .replace(/\{\{STD_SHA_SHORT\}\}/g, stdMeta.sha256.slice(0, 16) + "...");

      res.writeHead(200, {
        "Content-Type": "text/html; charset=utf-8",
        "Cache-Control": "no-cache"
      });
      return res.end(html);
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro ao carregar landing page: " + err.message);
    }
  }

  if (pathname.startsWith(BASE_PATH + "/assets/")) {
    const fileName = path.basename(pathname);
    const fullPath = path.join(ASSETS_DIR, fileName);
    if (!fs.existsSync(fullPath)) {
      res.writeHead(404);
      return res.end("Asset nao encontrado");
    }
    const ext = path.extname(fileName).toLowerCase();
    res.writeHead(200, {
      "Content-Type": MIME[ext] || "application/octet-stream",
      "Cache-Control": "public, max-age=3600"
    });
    return fs.createReadStream(fullPath).pipe(res);
  }

  if (pathname.startsWith(BASE_PATH + "/download/")) {
    const fileName = path.basename(pathname);
    const target = resolveBinary(fileName);
    if (!target || !fs.existsSync(target)) {
      res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Arquivo nao encontrado");
    }
    const stat = fs.statSync(target);
    res.writeHead(200, {
      "Content-Type": "application/octet-stream",
      "Content-Disposition": `attachment; filename="${fileName}"`,
      "Content-Length": stat.size
    });
    return fs.createReadStream(target).pipe(res);
  }

  res.writeHead(404, { "Content-Type": "text/plain; charset=utf-8" });
  res.end("Pagina nao encontrada. Acesse " + BASE_PATH);
});

function createHandler(req, res) {
  server.emit("request", req, res);
}

server.listen(PORT, "0.0.0.0", () => {
  console.log(`[TOTVSHub Landing Page] Porta ${PORT}: http://10.171.83.139:${PORT}${BASE_PATH}`);
});

if (SAFE_BROWSER_PORT && SAFE_BROWSER_PORT !== PORT) {
  const safeServer = http.createServer(createHandler);
  safeServer.listen(SAFE_BROWSER_PORT, "0.0.0.0", () => {
    console.log(`[TOTVSHub Landing Page] Porta segura para navegadores ${SAFE_BROWSER_PORT}: http://10.171.83.139:${SAFE_BROWSER_PORT}${BASE_PATH}`);
  });
}
