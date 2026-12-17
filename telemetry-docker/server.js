const http = require("http");
const fs = require("fs");
const path = require("path");
const { Pool } = require("pg");

const PORT = parseInt(process.env.PORT || "5000", 10);
const TXT_LOG_PATH = process.env.TXT_LOG_PATH || path.join(__dirname, "data", "totvshub_uso.txt");

const pool = new Pool({
  connectionString: process.env.DATABASE_URL
});

function ensureDataDir() {
  const dir = path.dirname(TXT_LOG_PATH);
  if (!fs.existsSync(dir)) {
    fs.mkdirSync(dir, { recursive: true });
  }
}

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
        total_registros: r.rows[0].total,
        endpoints: {
          ping: "POST /api/ping",
          txt: "GET /api/log.txt",
          json: "GET /api/uso",
          resumo: "GET /api/resumo"
        }
      });
    } catch (err) {
      return sendJson(res, 500, { status: "error", message: err.message });
    }
  }

  // Registrar uso (POST /api/ping)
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

      const now = new Date();
      const dataHoraTexto = formatDateBr(now);

      // 1. Grava no banco PostgreSQL enxuto
      await pool.query(
        "INSERT INTO uso_funcionalidades (usuario, data_hora, versao, acao) VALUES ($1, $2, $3, $4)",
        [usuario, now, versao, acao]
      );

      // 2. Grava no 1 unico .txt: nome.sobrenome | dd/MM/yyyy - HH:mm | 3.0.0 | acao
      ensureDataDir();
      const verDisplay = versao || "-";
      const line = `${usuario} | ${dataHoraTexto} | ${verDisplay} | ${acao}\n`;
      fs.appendFileSync(TXT_LOG_PATH, line, "utf8");

      return sendJson(res, 200, { ok: true, linha: line.trim() });
    } catch (err) {
      return sendJson(res, 500, { error: err.message });
    }
  }

  // Consultar 1 unico .txt direto pelo navegador
  if (req.method === "GET" && pathname === "/api/log.txt") {
    ensureDataDir();
    const txt = fs.existsSync(TXT_LOG_PATH) ? fs.readFileSync(TXT_LOG_PATH, "utf8") : "";
    res.writeHead(200, { "Content-Type": "text/plain; charset=utf-8" });
    return res.end(txt);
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

  // Resumo por usuario (incluindo ultima versao) e por funcionalidade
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
    ensureDataDir();
    server.listen(PORT, "0.0.0.0", () => {
      console.log(`TOTVSHub Telemetry rodando em http://0.0.0.0:${PORT}`);
      console.log(`TXT unico em: ${TXT_LOG_PATH}`);
    });
  })
  .catch((err) => {
    console.error("Falha ao inicializar banco:", err);
    process.exit(1);
  });
