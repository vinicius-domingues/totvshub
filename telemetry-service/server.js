const http = require("http");
const fs = require("fs");
const path = require("path");
const { DatabaseSync } = require("node:sqlite");

const PORT = parseInt(process.env.PORT || "5050", 10);
const DB_PATH = process.env.DB_PATH || path.join(__dirname, "totvshub_telemetry.db");
const VERSION_FILE = process.env.VERSION_FILE || path.join(__dirname, "versao.txt");
const DEFAULT_DOWNLOAD_URL = "https://drive.google.com/drive/folders/1pQg_KaK9O5BuiwxVNaCD5ZmQAKjwQTxl?hl=pt-br";

function readVersionInfo() {
  let version = "";
  let downloadUrl = DEFAULT_DOWNLOAD_URL;
  let changelogLines = [];
  let updatedAt = "";

  try {
    if (fs.existsSync(VERSION_FILE)) {
      const stat = fs.statSync(VERSION_FILE);
      updatedAt = formatDateBr(stat.mtime);
      const raw = fs.readFileSync(VERSION_FILE, "utf8").replace(/^\uFEFF/, "");
      const lines = raw.split(/\r?\n/);

      for (const rawLine of lines) {
        const line = rawLine.trim();
        if (!line || line.startsWith("#") || line.startsWith(";")) continue;

        const eqIdx = line.indexOf("=");
        if (eqIdx > 0) {
          const key = line.slice(0, eqIdx).trim().toLowerCase();
          const val = line.slice(eqIdx + 1).trim();
          if (key === "version" || key === "versao") {
            version = val;
            continue;
          }
          if (key === "url" || key === "downloadurl" || key === "download_url" || key === "drive") {
            if (val) downloadUrl = val;
            continue;
          }
          if (key === "changelog" || key === "notas" || key === "notes") {
            if (val) changelogLines.push(val);
            continue;
          }
        }

        if (!version) {
          version = line;
        } else {
          changelogLines.push(line);
        }
      }
    }
  } catch (err) {
    return { error: err.message, version: "", downloadUrl: DEFAULT_DOWNLOAD_URL, changelog: "", updatedAt: "" };
  }

  return {
    version: version.trim(),
    downloadUrl: downloadUrl || DEFAULT_DOWNLOAD_URL,
    changelog: changelogLines.join("\n"),
    updatedAt,
    file: VERSION_FILE
  };
}

const db = new DatabaseSync(DB_PATH);
db.exec("PRAGMA journal_mode = WAL;");
db.exec("PRAGMA busy_timeout = 5000;");
db.exec(`
  CREATE TABLE IF NOT EXISTS uso_funcionalidades (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    usuario TEXT NOT NULL,
    data_hora TEXT NOT NULL,
    versao TEXT NOT NULL DEFAULT '',
    acao TEXT NOT NULL
  );
  CREATE INDEX IF NOT EXISTS idx_uso_usuario ON uso_funcionalidades (usuario);
  CREATE INDEX IF NOT EXISTS idx_uso_acao ON uso_funcionalidades (acao);
  CREATE INDEX IF NOT EXISTS idx_uso_versao ON uso_funcionalidades (versao);
`);

const stmtInsert = db.prepare(
  "INSERT INTO uso_funcionalidades (usuario, data_hora, versao, acao) VALUES (?, ?, ?, ?)"
);
const stmtExistsToday = db.prepare(`
  SELECT id, usuario, data_hora, versao, acao
  FROM uso_funcionalidades
  WHERE LOWER(usuario) = LOWER(?)
    AND LOWER(acao) = LOWER(?)
    AND substr(data_hora, 1, 10) = ?
  LIMIT 1
`);
const stmtCount = db.prepare("SELECT COUNT(*) AS total FROM uso_funcionalidades");
const stmtAll = db.prepare(
  "SELECT id, usuario, data_hora, versao, acao FROM uso_funcionalidades ORDER BY id DESC LIMIT ?"
);
const stmtByUser = db.prepare(
  "SELECT id, usuario, data_hora, versao, acao FROM uso_funcionalidades WHERE LOWER(usuario) = LOWER(?) ORDER BY id DESC LIMIT ?"
);
const stmtResumoUsers = db.prepare(`
  SELECT
    u.usuario,
    COUNT(*) AS total,
    (SELECT x.versao FROM uso_funcionalidades x WHERE x.usuario = u.usuario ORDER BY x.id DESC LIMIT 1) AS ultima_versao,
    (SELECT x.data_hora FROM uso_funcionalidades x WHERE x.usuario = u.usuario ORDER BY x.id DESC LIMIT 1) AS ultimo_uso
  FROM uso_funcionalidades u
  GROUP BY u.usuario
  ORDER BY total DESC
`);
const stmtResumoAcoes = db.prepare(`
  SELECT
    acao,
    COUNT(*) AS total,
    COUNT(DISTINCT usuario) AS usuarios_unicos
  FROM uso_funcionalidades
  GROUP BY acao
  ORDER BY total DESC
`);

function formatDateBr(date) {
  const pad = (n) => String(n).padStart(2, "0");
  return (
    pad(date.getDate()) + "/" +
    pad(date.getMonth() + 1) + "/" +
    date.getFullYear() + " - " +
    pad(date.getHours()) + ":" +
    pad(date.getMinutes())
  );
}

function sendJson(res, status, obj) {
  const body = JSON.stringify(obj, null, 2);
  res.writeHead(status, {
    "Content-Type": "application/json; charset=utf-8",
    "Access-Control-Allow-Origin": "*"
  });
  res.end(body);
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    let raw = "";
    req.on("data", (chunk) => {
      raw += chunk.toString("utf8");
      if (raw.length > 32 * 1024) {
        req.destroy();
        reject(new Error("Payload muito grande"));
      }
    });
    req.on("end", () => resolve(raw));
    req.on("error", reject);
  });
}

const server = http.createServer(async (req, res) => {
  const urlObj = new URL(req.url, "http://localhost");
  const pathname = urlObj.pathname;

  if (req.method === "OPTIONS") {
    res.writeHead(204, {
      "Access-Control-Allow-Origin": "*",
      "Access-Control-Allow-Methods": "GET,POST,OPTIONS",
      "Access-Control-Allow-Headers": "Content-Type"
    });
    return res.end();
  }

  if (req.method === "GET" && (pathname === "/health" || pathname === "/")) {
    try {
      const row = stmtCount.get();
      return sendJson(res, 200, {
        status: "ok",
        service: "TOTVSHub",
        storage: "sqlite",
        db_path: DB_PATH,
        total_registros: Number(row.total),
        endpoints: {
          ping: "POST /api/ping",
          uso: "GET /api/uso",
          resumo: "GET /api/resumo",
          texto_dinamico: "GET /api/log.txt",
          versao: "GET /api/version",
          versao_txt: "GET /api/version.txt"
        }
      });
    } catch (err) {
      return sendJson(res, 500, { status: "error", message: err.message });
    }
  }

  if (req.method === "POST" && pathname === "/api/ping") {
    try {
      const raw = await readBody(req);
      const data = JSON.parse(raw || "{}");
      const usuario = String(data.usuario || "").trim().slice(0, 120);
      const versao = String(data.versao || "").trim().slice(0, 30);
      const acao = String(data.acao || "").trim().slice(0, 255);

      if (!usuario || !acao) {
        return sendJson(res, 400, { error: "Campos 'usuario' e 'acao' sao obrigatorios." });
      }

      const dataHora = formatDateBr(new Date());
      const diaBr = dataHora.slice(0, 10);
      const existing = stmtExistsToday.get(usuario, acao, diaBr);
      if (existing) {
        return sendJson(res, 200, {
          ok: true,
          duplicado_no_dia: true,
          registro: existing
        });
      }

      const info = stmtInsert.run(usuario, dataHora, versao, acao);

      return sendJson(res, 200, {
        ok: true,
        duplicado_no_dia: false,
        registro: {
          id: Number(info.lastInsertRowid),
          usuario,
          data_hora: dataHora,
          versao,
          acao
        }
      });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  if (req.method === "GET" && pathname === "/api/log.txt") {
    try {
      const limit = Math.min(5000, Math.max(1, parseInt(urlObj.searchParams.get("limit") || "1000", 10)));
      const rows = stmtAll.all(limit);
      const lines = rows.map((r) => `${r.usuario} | ${r.data_hora} | ${r.versao || "-"} | ${r.acao}`).join("\n");
      res.writeHead(200, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end(lines + (lines ? "\n" : ""));
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro: " + err.message);
    }
  }

  if (req.method === "GET" && pathname === "/api/uso") {
    try {
      const limit = Math.min(2000, Math.max(1, parseInt(urlObj.searchParams.get("limit") || "200", 10)));
      const usuario = (urlObj.searchParams.get("usuario") || "").trim();
      const rows = usuario ? stmtByUser.all(usuario, limit) : stmtAll.all(limit);
      return sendJson(res, 200, { total: rows.length, registros: rows });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  if (req.method === "GET" && pathname === "/api/version") {
    const info = readVersionInfo();
    if (info.error) {
      return sendJson(res, 500, { error: info.error });
    }
    return sendJson(res, 200, {
      version: info.version,
      downloadUrl: info.downloadUrl,
      changelog: info.changelog,
      updatedAt: info.updatedAt
    });
  }

  if (req.method === "GET" && pathname === "/api/version.txt") {
    const info = readVersionInfo();
    if (info.error) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro: " + info.error);
    }
    res.writeHead(200, {
      "Content-Type": "text/plain; charset=utf-8",
      "Access-Control-Allow-Origin": "*"
    });
    return res.end((info.version || "") + "\n");
  }

  if (req.method === "GET" && pathname === "/api/resumo") {
    try {
      return sendJson(res, 200, {
        por_usuario: stmtResumoUsers.all(),
        por_funcionalidade: stmtResumoAcoes.all()
      });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  return sendJson(res, 404, { error: "Rota nao encontrada" });
});

server.listen(PORT, "0.0.0.0", () => {
  console.log(`[TOTVSHub Telemetry] Servico ativo em http://0.0.0.0:${PORT} | Banco: ${DB_PATH}`);
});
