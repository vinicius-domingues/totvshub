const http = require("http");
const fs = require("fs");
const path = require("path");
const { Pool } = require("pg");

const PORT = parseInt(process.env.PORT || "5000", 10);
const VERSION_FILE = process.env.VERSION_FILE || path.join(__dirname, "versao.txt");
const DEFAULT_DOWNLOAD_URL = "https://drive.google.com/drive/folders/1pQg_KaK9O5BuiwxVNaCD5ZmQAKjwQTxl?hl=pt-br";

function readVersionInfo() {
  let version = "";
  let downloadUrl = DEFAULT_DOWNLOAD_URL;
  let changelogLines = [];
  try {
    if (fs.existsSync(VERSION_FILE)) {
      const raw = fs.readFileSync(VERSION_FILE, "utf8").replace(/^\uFEFF/, "");
      for (const rawLine of raw.split(/\r?\n/)) {
        const line = rawLine.trim();
        if (!line || line.startsWith("#") || line.startsWith(";")) continue;
        const eqIdx = line.indexOf("=");
        if (eqIdx > 0) {
          const key = line.slice(0, eqIdx).trim().toLowerCase();
          const val = line.slice(eqIdx + 1).trim();
          if (key === "version" || key === "versao") { version = val; continue; }
          if (key === "url" || key === "downloadurl" || key === "download_url" || key === "drive") { if (val) downloadUrl = val; continue; }
          if (key === "changelog" || key === "notas" || key === "notes") { if (val) changelogLines.push(val); continue; }
        }
        if (!version) version = line;
        else changelogLines.push(line);
      }
    }
  } catch (err) {
    return { error: err.message, version: "", downloadUrl: DEFAULT_DOWNLOAD_URL, changelog: "" };
  }
  return { version: version.trim(), downloadUrl: downloadUrl || DEFAULT_DOWNLOAD_URL, changelog: changelogLines.join("\n") };
}

const pool = new Pool({
  connectionString: process.env.DATABASE_URL
});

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

async function initTableSafe() {
  await pool.query(`
    CREATE TABLE IF NOT EXISTS uso_funcionalidades (
      id SERIAL PRIMARY KEY,
      usuario VARCHAR(120) NOT NULL,
      data_hora TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
      versao VARCHAR(30) NOT NULL DEFAULT '',
      acao VARCHAR(255) NOT NULL
    );
  `);
  await pool.query(`
    ALTER TABLE uso_funcionalidades
    ADD COLUMN IF NOT EXISTS versao VARCHAR(30) NOT NULL DEFAULT '';
  `);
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

  // Healthcheck
  if (req.method === "GET" && (pathname === "/health" || pathname === "/")) {
    try {
      const r = await pool.query("SELECT COUNT(*)::int AS total FROM uso_funcionalidades");
      return sendJson(res, 200, {
        status: "ok",
        service: "totvshub-telemetry",
        storage: "postgresql",
        total_registros: r.rows[0].total,
        endpoints: {
          ping: "POST /api/ping",
          uso: "GET /api/uso",
          resumo: "GET /api/resumo",
          texto_dinamico: "GET /api/log.txt"
        }
      });
    } catch (err) {
      return sendJson(res, 500, { status: "error", message: err.message });
    }
  }

  // Registrar uso somente no banco PostgreSQL (POST /api/ping)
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

      const existing = await pool.query(
        "SELECT id, usuario, to_char(data_hora, 'DD/MM/YYYY - HH24:MI') AS data_hora, versao, acao FROM uso_funcionalidades WHERE LOWER(usuario) = LOWER($1) AND LOWER(acao) = LOWER($2) AND data_hora::date = CURRENT_DATE LIMIT 1",
        [usuario, acao]
      );
      if (existing.rows.length > 0) {
        return sendJson(res, 200, {
          ok: true,
          duplicado_no_dia: true,
          registro: existing.rows[0]
        });
      }

      const inserted = await pool.query(
        "INSERT INTO uso_funcionalidades (usuario, data_hora, versao, acao) VALUES ($1, NOW(), $2, $3) RETURNING id, usuario, to_char(data_hora, 'DD/MM/YYYY - HH24:MI') AS data_hora, versao, acao",
        [usuario, versao, acao]
      );

      return sendJson(res, 200, { ok: true, duplicado_no_dia: false, registro: inserted.rows[0] });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  // Visualizacao em texto plano gerada direto do banco (sem nenhum arquivo .txt em disco)
  if (req.method === "GET" && pathname === "/api/log.txt") {
    try {
      const limit = Math.min(5000, Math.max(1, parseInt(urlObj.searchParams.get("limit") || "1000", 10)));
      const q = await pool.query(
        "SELECT usuario, to_char(data_hora, 'DD/MM/YYYY - HH24:MI') AS data_hora, versao, acao FROM uso_funcionalidades ORDER BY id DESC LIMIT $1",
        [limit]
      );
      const lines = q.rows.map((r) => `${r.usuario} | ${r.data_hora} | ${r.versao || "-"} | ${r.acao}`).join("\n");
      res.writeHead(200, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end(lines + (lines ? "\n" : ""));
    } catch (err) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro: " + err.message);
    }
  }

  // Consultar registros do banco em JSON
  if (req.method === "GET" && pathname === "/api/uso") {
    try {
      const limit = Math.min(2000, Math.max(1, parseInt(urlObj.searchParams.get("limit") || "200", 10)));
      const usuario = (urlObj.searchParams.get("usuario") || "").trim();
      let q;
      if (usuario) {
        q = await pool.query(
          "SELECT id, usuario, to_char(data_hora, 'DD/MM/YYYY - HH24:MI') AS data_hora, versao, acao FROM uso_funcionalidades WHERE LOWER(usuario) = LOWER($1) ORDER BY id DESC LIMIT $2",
          [usuario, limit]
        );
      } else {
        q = await pool.query(
          "SELECT id, usuario, to_char(data_hora, 'DD/MM/YYYY - HH24:MI') AS data_hora, versao, acao FROM uso_funcionalidades ORDER BY id DESC LIMIT $1",
          [limit]
        );
      }
      return sendJson(res, 200, { total: q.rows.length, registros: q.rows });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  if (req.method === "GET" && pathname === "/api/version") {
    const info = readVersionInfo();
    if (info.error) return sendJson(res, 500, { error: info.error });
    return sendJson(res, 200, { version: info.version, downloadUrl: info.downloadUrl, changelog: info.changelog });
  }

  if (req.method === "GET" && pathname === "/api/version.txt") {
    const info = readVersionInfo();
    if (info.error) {
      res.writeHead(500, { "Content-Type": "text/plain; charset=utf-8" });
      return res.end("Erro: " + info.error);
    }
    res.writeHead(200, { "Content-Type": "text/plain; charset=utf-8", "Access-Control-Allow-Origin": "*" });
    return res.end((info.version || "") + "\n");
  }

  // Resumo por usuario (com ultima versao) e por funcionalidade
  if (req.method === "GET" && pathname === "/api/resumo") {
    try {
      const porUsuario = await pool.query(`
        SELECT
          u.usuario,
          COUNT(*)::int AS total,
          (SELECT x.versao FROM uso_funcionalidades x WHERE x.usuario = u.usuario ORDER BY x.id DESC LIMIT 1) AS ultima_versao,
          to_char(MAX(u.data_hora), 'DD/MM/YYYY - HH24:MI') AS ultimo_uso
        FROM uso_funcionalidades u
        GROUP BY u.usuario
        ORDER BY total DESC
      `);
      const porAcao = await pool.query(
        "SELECT acao, COUNT(*)::int AS total, COUNT(DISTINCT usuario)::int AS usuarios_unicos FROM uso_funcionalidades GROUP BY acao ORDER BY total DESC"
      );
      return sendJson(res, 200, {
        por_usuario: porUsuario.rows,
        por_funcionalidade: porAcao.rows
      });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  return sendJson(res, 404, { error: "Rota nao encontrada" });
});

initTableSafe()
  .then(() => {
    server.listen(PORT, "0.0.0.0", () => {
      console.log(`TOTVSHub Telemetry (PostgreSQL only) rodando em http://0.0.0.0:${PORT}`);
    });
  })
  .catch((err) => {
    console.error("Falha ao inicializar banco:", err);
    process.exit(1);
  });
