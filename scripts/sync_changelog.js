/**
 * Sincroniza automaticamente o "Historico de Versoes" em landing-page/index.html
 * a partir de landing-page/releases_totvshub.json e da versao atual gerada no build.
 * Executado automaticamente por scripts/compilar.bat toda vez que o TOTVSHub e gerado.
 */
const fs = require("fs");
const path = require("path");
const { execSync } = require("child_process");

const ROOT_DIR = path.resolve(__dirname, "..");
const VERSION_FILE = path.join(ROOT_DIR, "telemetry-service", "versao.txt");
const THEME_FILE = path.join(ROOT_DIR, "Theme", "UiTheme.cs");
const RELEASES_JSON = path.join(ROOT_DIR, "landing-page", "releases_totvshub.json");
const TARGET_HTML_FILES = [
  path.join(ROOT_DIR, "landing-page", "index.html"),
  process.env.CENTRAL_VINI_HTML || "E:\\Projects\\central-vini\\index.html"
];

const MONTHS_PT = [
  "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
  "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro"
];

function escapeHtml(str) {
  return String(str || "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function readCurrentVersion() {
  try {
    if (fs.existsSync(VERSION_FILE)) {
      const v = fs.readFileSync(VERSION_FILE, "utf8").trim().split(/\r?\n/)[0].trim().replace(/^v/i, "");
      if (v) return v;
    }
  } catch {}
  try {
    if (fs.existsSync(THEME_FILE)) {
      const content = fs.readFileSync(THEME_FILE, "utf8");
      const m = content.match(/AppVersion\s*=\s*"([^"]+)"/);
      if (m && m[1]) return m[1].trim().replace(/^v/i, "");
    }
  } catch {}
  return "3.19.2";
}

function formatMonthYear(dateObj) {
  const d = dateObj || new Date();
  return `${MONTHS_PT[d.getMonth()]} ${d.getFullYear()}`;
}

function cleanCommitMessage(msg) {
  let s = String(msg || "").trim();
  // Remove conventional commit prefix e versao no final
  s = s.replace(/^(feat|fix|style|refactor|perf|build|chore|docs)(\([^)]*\))?:\s*/i, "");
  s = s.replace(/\s*\(v?\d+\.\d+(?:\.\d+)?\)\s*$/i, "").trim();
  if (!s) return "";
  return s.charAt(0).toUpperCase() + s.slice(1);
}

function collectFallbackHighlights(currentVer) {
  try {
    const out = execSync("git log -n 6 --pretty=format:%s", {
      cwd: ROOT_DIR,
      encoding: "utf8",
      stdio: ["ignore", "pipe", "ignore"]
    });
    const lines = out
      .split(/\r?\n/)
      .map((l) => l.trim())
      .filter((l) => l && !/portal|landing/i.test(l) && !/^merge\b/i.test(l));

    const cleaned = [];
    for (const l of lines) {
      const c = cleanCommitMessage(l);
      if (c && !cleaned.includes(c)) cleaned.push(c);
      if (cleaned.length >= 3) break;
    }
    if (cleaned.length > 0) {
      return {
        title: cleaned[0].length > 78 ? cleaned[0].slice(0, 75) + "..." : cleaned[0],
        items: cleaned.map((text, idx) => ({
          label: idx === 0 ? "Novidades da versão" : "Melhoria de uso",
          text: text.charAt(0).toLowerCase() + text.slice(1) + "."
        }))
      };
    }
  } catch {}

  return {
    title: `Melhorias de experiência e novas funcionalidades da v${currentVer}`,
    items: [
      {
        label: "Evolução contínua",
        text: "ajustes visuais e melhorias de usabilidade para acelerar o dia a dia no TOTVS Protheus."
      }
    ]
  };
}

function renderReleaseCard(rel) {
  const ver = rel.version.startsWith("v") ? rel.version : `v${rel.version}`;
  const itemsHtml = (rel.items || [])
    .map((it) => {
      if (typeof it === "string") {
        return `                <li>${escapeHtml(it)}</li>`;
      }
      const label = it.label ? `<strong>${escapeHtml(it.label)}:</strong> ` : "";
      return `                <li>${label}${escapeHtml(it.text)}</li>`;
    })
    .join("\n");

  return [
    "          <details>",
    "            <summary>",
    '              <svg class="changelog-chevron" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="9 18 15 12 9 6"/></svg>',
    `              <span class="ver-text">${escapeHtml(ver)}</span>`,
    `              <span class="release-summary-title">${escapeHtml(rel.title)}</span>`,
    `              <span class="release-summary-date">${escapeHtml(rel.date)}</span>`,
    "            </summary>",
    '            <div class="release-body">',
    "              <ul>",
    itemsHtml,
    "              </ul>",
    "            </div>",
    "          </details>"
  ].join("\n");
}

function main() {
  const currentVer = readCurrentVersion();
  const verTag = `v${currentVer}`;

  let releases = [];
  if (fs.existsSync(RELEASES_JSON)) {
    releases = JSON.parse(fs.readFileSync(RELEASES_JSON, "utf8"));
  }

  const alreadyExists = releases.some(
    (r) => String(r.version || "").trim().toLowerCase() === verTag.toLowerCase()
  );

  if (!alreadyExists) {
    const auto = collectFallbackHighlights(currentVer);
    releases.unshift({
      version: verTag,
      title: auto.title,
      date: formatMonthYear(new Date()),
      items: auto.items
    });
    fs.writeFileSync(RELEASES_JSON, JSON.stringify(releases, null, 2) + "\n", "utf8");
    console.log(`[CHANGELOG] Nova versao ${verTag} adicionada automaticamente em landing-page\\releases_totvshub.json`);
  }

  const startMarker = "<!-- CHANGELOG:START -->";
  const endMarker = "<!-- CHANGELOG:END -->";
  const cardsHtml = releases.map(renderReleaseCard).join("\n\n");
  let updatedCount = 0;

  for (const htmlPath of TARGET_HTML_FILES) {
    if (!htmlPath || !fs.existsSync(htmlPath)) continue;
    const html = fs.readFileSync(htmlPath, "utf8");
    const startIdx = html.indexOf(startMarker);
    const endIdx = html.indexOf(endMarker);

    if (startIdx < 0 || endIdx < 0 || endIdx <= startIdx) {
      console.warn(`[CHANGELOG] Marcadores nao encontrados em ${htmlPath}`);
      continue;
    }

    const updated =
      html.slice(0, startIdx + startMarker.length) +
      "\n" +
      cardsHtml +
      "\n          " +
      html.slice(endIdx);

    fs.writeFileSync(htmlPath, updated, "utf8");
    updatedCount++;
    console.log(`[CHANGELOG] Atualizado: ${htmlPath}`);
  }

  console.log(`[CHANGELOG] Historico de Versoes sincronizado em ${updatedCount} portal(is) (${releases.length} releases, atual: ${verTag}).`);
}

main();
