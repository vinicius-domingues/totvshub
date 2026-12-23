(function () {
  "use strict";

  document.documentElement.classList.add("js-ready");

  // =========================================================================
  // 0. THEME SWITCHER: Escuro, Claro Clássico, Star Wars, Vice City, Mario
  // =========================================================================
  const THEMES = [
    { id: "dark", label: "Escuro", colors: ["#070b14", "#38bdf8"] },
    { id: "light", label: "Claro Clássico", colors: ["#f4f7fb", "#0284c7"] },
    { id: "starwars", label: "Star Wars", colors: ["#020308", "#ffe81f"] },
    { id: "vicecity", label: "Vice City", colors: ["#ff2a85", "#00f5d4"] },
    { id: "mario", label: "Mario", colors: ["#e52521", "#facc15"] }
  ];

  function getSavedTheme() {
    try {
      const saved = localStorage.getItem("vd_theme");
      if (saved && THEMES.some((t) => t.id === saved)) return saved;
    } catch {}
    return "dark";
  }

  function applyTheme(themeId) {
    const valid = THEMES.find((t) => t.id === themeId) || THEMES[0];
    document.documentElement.dataset.theme = valid.id;
    try { localStorage.setItem("vd_theme", valid.id); } catch {}

    document.querySelectorAll(".theme-option[data-theme-id]").forEach((btn) => {
      const isAct = btn.dataset.themeId === valid.id;
      btn.classList.toggle("active", isAct);
      btn.setAttribute("aria-checked", isAct ? "true" : "false");
    });

    const lbl = document.getElementById("theme-toggle-label");
    if (lbl) lbl.textContent = valid.label;
    const dot = document.getElementById("theme-toggle-dot");
    if (dot) dot.style.background = valid.colors[1];
  }

  function initThemeSwitcher() {
    const current = getSavedTheme();
    applyTheme(current);

    const topbarRight = document.querySelector(".topbar-right");
    const menuBtn = document.getElementById("open-menu-btn");
    if (!topbarRight) return;

    const wrap = document.createElement("div");
    wrap.className = "theme-switcher-wrap";

    const currentObj = THEMES.find((t) => t.id === current) || THEMES[0];

    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = "theme-toggle-btn";
    btn.setAttribute("aria-label", "Alterar tema");
    btn.setAttribute("aria-haspopup", "menu");
    btn.setAttribute("aria-expanded", "false");
    btn.innerHTML =
      '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
      '<circle cx="13.5" cy="6.5" r=".5" fill="currentColor"/><circle cx="17.5" cy="10.5" r=".5" fill="currentColor"/><circle cx="8.5" cy="7.5" r=".5" fill="currentColor"/><circle cx="6.5" cy="12.5" r=".5" fill="currentColor"/>' +
      '<path d="M12 2C6.5 2 2 6.5 2 12s4.5 10 10 10c.9 0 1.6-.7 1.6-1.6 0-.4-.2-.8-.4-1.1-.3-.3-.4-.7-.4-1.1 0-.9.7-1.6 1.6-1.6H16c3.3 0 6-2.7 6-6 0-4.9-4.5-8.6-10-8.6Z"/>' +
      "</svg>" +
      '<span id="theme-toggle-dot" class="theme-swatch-dot" style="background:' + currentObj.colors[1] + ';"></span>' +
      '<span id="theme-toggle-label" class="theme-toggle-label">' + currentObj.label + "</span>";

    const menu = document.createElement("div");
    menu.className = "theme-menu";
    menu.setAttribute("role", "menu");
    menu.hidden = true;

    for (const t of THEMES) {
      const opt = document.createElement("button");
      opt.type = "button";
      opt.className = "theme-option" + (t.id === current ? " active" : "");
      opt.dataset.themeId = t.id;
      opt.setAttribute("role", "menuitemradio");
      opt.setAttribute("aria-checked", t.id === current ? "true" : "false");
      opt.innerHTML =
        '<span class="theme-opt-left">' +
        '<span class="theme-opt-swatches"><i style="background:' + t.colors[0] + ';border:1px solid rgba(148,163,184,0.45);"></i><i style="background:' + t.colors[1] + ';"></i></span>' +
        "<span>" + t.label + "</span>" +
        "</span>" +
        '<span style="font-size:0.75rem;opacity:0.75;">' + (t.id === "starwars" ? "★" : t.id === "vicecity" ? "◆" : t.id === "mario" ? "●" : "") + "</span>";

      opt.addEventListener("click", () => {
        applyTheme(t.id);
        menu.hidden = true;
        btn.setAttribute("aria-expanded", "false");
      });
      menu.appendChild(opt);
    }

    btn.addEventListener("click", (e) => {
      e.stopPropagation();
      const willOpen = menu.hidden;
      menu.hidden = !willOpen;
      btn.setAttribute("aria-expanded", willOpen ? "true" : "false");
    });

    document.addEventListener("click", (e) => {
      if (!menu.hidden && !wrap.contains(e.target)) {
        menu.hidden = true;
        btn.setAttribute("aria-expanded", "false");
      }
    });

    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && !menu.hidden) {
        menu.hidden = true;
        btn.setAttribute("aria-expanded", "false");
        btn.focus();
      }
    });

    wrap.appendChild(btn);
    wrap.appendChild(menu);

    if (menuBtn) topbarRight.insertBefore(wrap, menuBtn);
    else topbarRight.appendChild(wrap);
  }

  // =========================================================================
  // 1. ITEM 33: ANIMATED COUNT-UP NUMBERS
  // =========================================================================
  const reducedMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const activeCountFrames = new WeakMap();

  function animateNumber(el, targetVal, durationMs) {
    if (!el) return;
    const to = Math.max(0, parseInt(targetVal, 10) || 0);
    const prevAttr = el.dataset.currentCount;
    const from = prevAttr !== undefined ? (parseInt(prevAttr, 10) || 0) : 0;
    el.dataset.currentCount = String(to);

    if (reducedMotion || from === to && prevAttr !== undefined) {
      el.textContent = to.toLocaleString("pt-BR");
      return;
    }

    const oldRaf = activeCountFrames.get(el);
    if (oldRaf) cancelAnimationFrame(oldRaf);

    const dur = durationMs || (from === 0 ? 950 : 480);
    const start = performance.now();

    function step(now) {
      const t = Math.min(1, (now - start) / dur);
      const eased = 1 - Math.pow(1 - t, 3);
      const current = Math.round(from + (to - from) * eased);
      el.textContent = current.toLocaleString("pt-BR");
      if (t < 1) {
        activeCountFrames.set(el, requestAnimationFrame(step));
      } else {
        el.textContent = to.toLocaleString("pt-BR");
      }
    }

    activeCountFrames.set(el, requestAnimationFrame(step));
  }

  function initCountUps() {
    document.querySelectorAll("[data-countup]").forEach((el) => {
      const target = parseInt(el.dataset.countup || el.textContent, 10) || 0;
      el.textContent = "0";
      animateNumber(el, target, 1050);
    });
  }

  // =========================================================================
  // 2. ITEM 5: SCROLL REVEAL ANIMATIONS
  // =========================================================================
  function initScrollReveal() {
    const els = document.querySelectorAll(".reveal");
    if (!els.length) return;
    if (reducedMotion || typeof IntersectionObserver === "undefined") {
      els.forEach((el) => el.classList.add("is-visible"));
      return;
    }
    const obs = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            entry.target.classList.add("is-visible");
            obs.unobserve(entry.target);
          }
        }
      },
      { threshold: 0.08 }
    );
    els.forEach((el, idx) => {
      el.style.transitionDelay = Math.min(idx * 45, 220) + "ms";
      obs.observe(el);
    });
  }

  // =========================================================================
  // 3. LIGHT-DISMISS FALLBACK FOR <dialog>
  // =========================================================================
  function wireDialogBackdropClose(dialog) {
    if (!dialog) return;
    let pressedOutside = false;
    const isOutside = (e) => {
      const r = dialog.getBoundingClientRect();
      return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };
    dialog.addEventListener("pointerdown", (e) => { pressedOutside = isOutside(e); });
    dialog.addEventListener("pointerup", (e) => {
      if (pressedOutside && isOutside(e)) dialog.close();
    });
  }

  // =========================================================================
  // 4. ITEM 12: HAMBURGER DRAWER ('Sobre' e 'Ferramentas') & ABOUT MODAL
  // =========================================================================
  function initDrawerAndAbout() {
    const drawer = document.getElementById("nav-drawer");
    const openBtn = document.getElementById("open-menu-btn");
    const closeBtn = document.getElementById("close-menu-btn");
    const aboutModal = document.getElementById("about-modal");
    const closeAboutBtn = document.getElementById("close-about-btn");

    wireDialogBackdropClose(drawer);
    wireDialogBackdropClose(aboutModal);

    if (openBtn && drawer) {
      openBtn.addEventListener("click", () => {
        drawer.showModal();
        openBtn.setAttribute("aria-expanded", "true");
      });
      drawer.addEventListener("close", () => {
        openBtn.setAttribute("aria-expanded", "false");
      });
    }
    if (closeBtn && drawer) {
      closeBtn.addEventListener("click", () => drawer.close());
    }

    document.querySelectorAll("[data-open-about]").forEach((btn) => {
      btn.addEventListener("click", () => {
        if (drawer && drawer.open) drawer.close();
        if (aboutModal) aboutModal.showModal();
      });
    });

    if (closeAboutBtn && aboutModal) {
      closeAboutBtn.addEventListener("click", () => aboutModal.close());
    }

    document.querySelectorAll("[data-close-drawer]").forEach((el) => {
      el.addEventListener("click", () => {
        if (drawer && drawer.open) drawer.close();
      });
    });
  }

  // =========================================================================
  // 5. ITEM 22: MODAL 'SUGERIR MELHORIA' -> vinicius-domingues.db
  // =========================================================================
  function initSuggestionModal() {
    const modal = document.getElementById("suggest-modal");
    if (!modal) return;
    wireDialogBackdropClose(modal);

    const closeBtn = document.getElementById("close-suggest-btn");
    const form = document.getElementById("suggest-form");
    const toolSelect = document.getElementById("suggest-tool");
    const nameInput = document.getElementById("suggest-name");
    const textInput = document.getElementById("suggest-text");
    const ratingInput = document.getElementById("suggest-rating");
    const feedback = document.getElementById("suggest-feedback");
    const starButtons = modal.querySelectorAll(".star-btn");

    function setRating(val) {
      ratingInput.value = String(val);
      starButtons.forEach((b) => {
        const v = parseInt(b.dataset.star, 10);
        b.classList.toggle("active", v <= val);
      });
    }
    setRating(5);

    starButtons.forEach((b) => {
      b.addEventListener("click", () => setRating(parseInt(b.dataset.star, 10) || 5));
    });

    function openSuggest(defaultTool) {
      const drawer = document.getElementById("nav-drawer");
      if (drawer && drawer.open) drawer.close();
      if (defaultTool && toolSelect) {
        const match = Array.from(toolSelect.options).find(
          (o) => o.value.toLowerCase() === defaultTool.toLowerCase()
        );
        if (match) toolSelect.value = match.value;
      }
      if (feedback) { feedback.textContent = ""; feedback.className = "form-feedback"; }
      modal.showModal();
      if (nameInput) nameInput.focus();
    }

    window.openSuggestModal = openSuggest;

    document.querySelectorAll("[data-open-suggest]").forEach((btn) => {
      btn.addEventListener("click", () => {
        openSuggest(btn.dataset.openSuggest || document.body.dataset.toolName || "Geral");
      });
    });

    if (closeBtn) closeBtn.addEventListener("click", () => modal.close());

    if (form) {
      form.addEventListener("submit", async (e) => {
        e.preventDefault();
        const nome = (nameInput.value || "").trim();
        const sugestao = (textInput.value || "").trim();
        const ferramenta = toolSelect ? toolSelect.value : "Geral";
        const nota = parseInt(ratingInput.value, 10) || 5;

        if (nome.length < 2) {
          feedback.textContent = "Por favor, informe seu nome.";
          feedback.className = "form-feedback err";
          nameInput.focus();
          return;
        }
        if (sugestao.length < 3) {
          feedback.textContent = "Descreva sua sugestão de melhoria.";
          feedback.className = "form-feedback err";
          textInput.focus();
          return;
        }

        const submitBtn = form.querySelector('button[type="submit"]');
        if (submitBtn) submitBtn.disabled = true;
        feedback.textContent = "Salvando sugestão...";
        feedback.className = "form-feedback";

        try {
          const resp = await fetch("/api/suggestions", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              author_name: nome,
              tool_id: ferramenta,
              rating: nota,
              suggestion: sugestao
            })
          });
          const data = await resp.json();
          if (!resp.ok || !data.ok) throw new Error(data.error || "Não foi possível salvar.");
          feedback.textContent = "Sugestão registrada com sucesso! Obrigado pela contribuição.";
          feedback.className = "form-feedback ok";
          textInput.value = "";
          setRating(5);
          setTimeout(() => { if (modal.open) modal.close(); }, 1300);
        } catch (err) {
          feedback.textContent = err.message || "Erro ao enviar sugestão.";
          feedback.className = "form-feedback err";
        } finally {
          if (submitBtn) submitBtn.disabled = false;
        }
      });
    }
  }

  // =========================================================================
  // 6. ITEM 23: COMMENTS ENGINE (Per Tool / Platform / Gem)
  // =========================================================================
  function formatPtDate(iso) {
    try {
      const d = new Date(iso);
      return d.toLocaleString("pt-BR", {
        day: "2-digit", month: "2-digit", year: "numeric",
        hour: "2-digit", minute: "2-digit"
      });
    } catch {
      return iso || "";
    }
  }

  function renderCommentsList(container, items) {
    if (!container) return;
    container.textContent = "";
    if (!items || !items.length) {
      const empty = document.createElement("p");
      empty.style.cssText = "margin:0;color:var(--muted);font-size:0.88rem;";
      empty.textContent = "Nenhum comentário ainda. Seja o primeiro a compartilhar sua experiência!";
      container.appendChild(empty);
      return;
    }
    for (const item of items) {
      const wrap = document.createElement("article");
      wrap.className = "comment-item";

      const head = document.createElement("div");
      head.className = "comment-head";

      const author = document.createElement("span");
      author.className = "comment-author";
      author.textContent = item.author_name;

      const dt = document.createElement("span");
      dt.className = "comment-date";
      dt.textContent = formatPtDate(item.created_at);

      head.appendChild(author);
      head.appendChild(dt);

      const body = document.createElement("p");
      body.className = "comment-text";
      body.textContent = item.comment_text;

      wrap.appendChild(head);
      wrap.appendChild(body);
      container.appendChild(wrap);
    }
  }

  async function loadComments(toolId, listEl, countEl) {
    try {
      const resp = await fetch("/api/comments?tool=" + encodeURIComponent(toolId));
      const data = await resp.json();
      if (data && data.ok) {
        renderCommentsList(listEl, data.items);
        if (countEl) animateNumber(countEl, data.items.length, 400);
      }
    } catch {}
  }

  function initCommentsWidget(toolId, formId, listId, countId) {
    const form = document.getElementById(formId || "comment-form");
    const listEl = document.getElementById(listId || "comments-list");
    const countEl = document.getElementById(countId || "comments-count");
    if (!form || !listEl) return;

    loadComments(toolId, listEl, countEl);

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const nameEl = form.querySelector('[name="author_name"]');
      const textEl = form.querySelector('[name="comment_text"]');
      const fbEl = form.querySelector(".form-feedback");
      const btn = form.querySelector('button[type="submit"]');

      const nome = (nameEl.value || "").trim();
      const texto = (textEl.value || "").trim();
      if (nome.length < 2) {
        fbEl.textContent = "Informe seu nome.";
        fbEl.className = "form-feedback err";
        nameEl.focus();
        return;
      }
      if (texto.length < 2) {
        fbEl.textContent = "Escreva um comentário.";
        fbEl.className = "form-feedback err";
        textEl.focus();
        return;
      }

      if (btn) btn.disabled = true;
      fbEl.textContent = "Publicando...";
      fbEl.className = "form-feedback";

      try {
        const resp = await fetch("/api/comments", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            tool_id: toolId,
            author_name: nome,
            comment_text: texto
          })
        });
        const data = await resp.json();
        if (!resp.ok || !data.ok) throw new Error(data.error || "Falha ao comentar.");
        textEl.value = "";
        fbEl.textContent = "Comentário publicado!";
        fbEl.className = "form-feedback ok";
        await loadComments(toolId, listEl, countEl);
      } catch (err) {
        fbEl.textContent = err.message || "Erro ao publicar comentário.";
        fbEl.className = "form-feedback err";
      } finally {
        if (btn) btn.disabled = false;
      }
    });
  }

  // =========================================================================
  // 7. HOME: CATEGORY FILTERS & GEM DETAIL MODAL (Items 7, 31)
  // =========================================================================
  function initHomeFilters() {
    const tabs = document.querySelectorAll(".filter-tab[data-filter]");
    const cards = document.querySelectorAll(".portal-card[data-category]");
    if (!tabs.length || !cards.length) return;

    tabs.forEach((tab) => {
      tab.addEventListener("click", () => {
        const filter = tab.dataset.filter;
        tabs.forEach((t) => {
          t.classList.toggle("active", t === tab);
          t.setAttribute("aria-selected", t === tab ? "true" : "false");
        });
        cards.forEach((card) => {
          const match = filter === "all" || card.dataset.category === filter;
          card.hidden = !match;
        });
      });
    });

    // Gem modal with comments
    const gemModal = document.getElementById("gem-modal");
    if (!gemModal) return;
    wireDialogBackdropClose(gemModal);

    const gemTitle = document.getElementById("gem-modal-title");
    const gemDesc = document.getElementById("gem-modal-desc");
    const gemVer = document.getElementById("gem-modal-ver");
    const gemLaunch = document.getElementById("gem-modal-launch");
    const gemSuggestBtn = document.getElementById("gem-modal-suggest");
    const gemCloseBtn = document.getElementById("close-gem-btn");
    const gemList = document.getElementById("gem-comments-list");
    const gemForm = document.getElementById("gem-comment-form");
    let currentGemId = "";

    if (gemCloseBtn) gemCloseBtn.addEventListener("click", () => gemModal.close());

    if (gemSuggestBtn) {
      gemSuggestBtn.addEventListener("click", () => {
        const name = gemTitle.textContent || "Gem";
        gemModal.close();
        if (window.openSuggestModal) window.openSuggestModal(name);
      });
    }

    if (gemForm) {
      gemForm.addEventListener("submit", async (e) => {
        e.preventDefault();
        if (!currentGemId) return;
        const nameEl = gemForm.querySelector('[name="author_name"]');
        const textEl = gemForm.querySelector('[name="comment_text"]');
        const fbEl = gemForm.querySelector(".form-feedback");
        const nome = (nameEl.value || "").trim();
        const texto = (textEl.value || "").trim();
        if (nome.length < 2 || texto.length < 2) {
          fbEl.textContent = "Informe seu nome e comentário.";
          fbEl.className = "form-feedback err";
          return;
        }
        try {
          const resp = await fetch("/api/comments", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ tool_id: currentGemId, author_name: nome, comment_text: texto })
          });
          const data = await resp.json();
          if (!resp.ok || !data.ok) throw new Error(data.error || "Erro ao enviar.");
          textEl.value = "";
          fbEl.textContent = "Comentário publicado!";
          fbEl.className = "form-feedback ok";
          await loadComments(currentGemId, gemList, null);
        } catch (err) {
          fbEl.textContent = err.message;
          fbEl.className = "form-feedback err";
        }
      });
    }

    document.querySelectorAll("[data-open-gem]").forEach((btn) => {
      btn.addEventListener("click", () => {
        currentGemId = btn.dataset.openGem;
        gemTitle.textContent = btn.dataset.gemTitle || "";
        gemDesc.textContent = btn.dataset.gemDesc || "";
        gemVer.textContent = btn.dataset.gemVer || "v1.0";
        gemLaunch.textContent = btn.dataset.gemLaunch || "";
        const fbEl = gemForm ? gemForm.querySelector(".form-feedback") : null;
        if (fbEl) { fbEl.textContent = ""; fbEl.className = "form-feedback"; }
        gemModal.showModal();
        loadComments(currentGemId, gemList, null);
      });
    });
  }

  // =========================================================================
  // 8. LIVE SSE PRESENCE & STATS
  // =========================================================================
  function initLiveStats(toolId) {
    if (typeof EventSource === "undefined") return;
    const es = new EventSource("/api/presence?tool=" + encodeURIComponent(toolId || "hub"));
    es.onmessage = function (ev) {
      try {
        const data = JSON.parse(ev.data);
        if (!data) return;
        const liveEl = document.getElementById("live-total-viewers");
        if (liveEl) animateNumber(liveEl, data.onlineTotal, 420);

        const viewsEl = document.getElementById("stat-views-total");
        if (viewsEl) animateNumber(viewsEl, data.totalViews, 520);

        const dlsEl = document.getElementById("stat-downloads-total");
        if (dlsEl) animateNumber(dlsEl, data.totalDownloads, 520);

        const thDlEl = document.getElementById("totvshub-downloads");
        if (thDlEl && data.tools && data.tools.totvshub) {
          animateNumber(thDlEl, data.tools.totvshub.downloads, 520);
        }
      } catch {}
    };
  }

  // =========================================================================
  // 9. ITEM 29: INTERACTIVE MINI-APP SIMULATOR ENGINE
  // =========================================================================
  function initSimTabs(rootSelector) {
    const root = document.querySelector(rootSelector);
    if (!root) return;
    const tabs = root.querySelectorAll(".sim-tab[data-sim-tab]");
    const panels = root.querySelectorAll(".sim-panel[data-sim-panel]");

    tabs.forEach((tab) => {
      tab.addEventListener("click", () => {
        const target = tab.dataset.simTab;
        tabs.forEach((t) => t.classList.toggle("active", t === tab));
        panels.forEach((p) => p.classList.toggle("active", p.dataset.simPanel === target));
      });
    });
  }

  function initTotvsHubSimulator() {
    const sim = document.getElementById("totvshub-sim");
    if (!sim) return;
    initSimTabs("#totvshub-sim");

    // Monitoramento: toggle Logs vs Erros/Avisos
    const errToggle = sim.querySelector("#sim-toggle-errors");
    const logView = sim.querySelector("#sim-mon-logs");
    const errView = sim.querySelector("#sim-mon-errors");
    if (errToggle && logView && errView) {
      errToggle.addEventListener("click", () => {
        const showErr = errToggle.classList.toggle("active");
        logView.hidden = showErr;
        errView.hidden = !showErr;
        errToggle.textContent = showErr ? "Ver Logs ao vivo" : "Erros e Avisos (2)";
      });
    }

    // AppServer: Start / Stop interactive environments
    sim.querySelectorAll("[data-sim-svc]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const badge = sim.querySelector("#" + btn.dataset.simSvc);
        const running = badge.dataset.running === "true";
        badge.dataset.running = running ? "false" : "true";
        badge.textContent = running ? "● Parado" : "● Online (Porta " + badge.dataset.port + ")";
        badge.style.color = running ? "#f87171" : "#10b981";
        btn.textContent = running ? "Iniciar" : "Parar";
      });
    });

    // SSMS: Facilitadores Protheus click -> monta query e executa
    const sqlInput = sim.querySelector("#sim-sql-code");
    const sqlOut = sim.querySelector("#sim-sql-output");
    const sqlRun = sim.querySelector("#sim-sql-run");
    const queries = {
      sx3: {
        sql: "SELECT X3_CAMPO, X3_TIPO, X3_TAMANHO, X3_TITULO\nFROM SX3010\nWHERE X3_ARQUIVO = 'SA1' AND D_E_L_E_T_ = ''\nORDER BY X3_ORDEM;",
        rows: [
          ["A1_COD", "C", "6", "Codigo"],
          ["A1_LOJA", "C", "2", "Loja"],
          ["A1_NOME", "C", "40", "Nome"],
          ["A1_CGC", "C", "14", "CNPJ/CPF"]
        ],
        cols: ["X3_CAMPO", "X3_TIPO", "X3_TAMANHO", "X3_TITULO"]
      },
      six: {
        sql: "SELECT INDICE, ORDEM, CHAVE, DESCRICAO\nFROM SIX010\nWHERE INDICE = 'SA1' AND D_E_L_E_T_ = '';",
        rows: [
          ["SA1", "1", "A1_FILIAL+A1_COD+A1_LOJA", "Codigo + Loja"],
          ["SA1", "2", "A1_FILIAL+A1_NOME", "Nome"],
          ["SA1", "3", "A1_FILIAL+A1_CGC", "CNPJ/CPF"]
        ],
        cols: ["INDICE", "ORDEM", "CHAVE", "DESCRICAO"]
      },
      triggers: {
        sql: "SELECT X7_CAMPO, X7_SEQUENC, X7_CDOMIN, X7_REGRA\nFROM SX7010\nWHERE X7_CAMPO = 'A1_CGC' AND D_E_L_E_T_ = '';",
        rows: [
          ["A1_CGC", "001", "A1_PESSOA", "IIF(LEN(M->A1_CGC)=14,'J','F')"],
          ["A1_CGC", "002", "A1_TIPO", "'R'"]
        ],
        cols: ["X7_CAMPO", "X7_SEQUENC", "X7_CDOMIN", "X7_REGRA"]
      }
    };
    let activeQueryKey = "sx3";

    function renderSqlTable(key) {
      const q = queries[key] || queries.sx3;
      if (!sqlOut) return;
      let html = '<table class="sim-table"><thead><tr>' + q.cols.map((c) => "<th>" + c + "</th>").join("") + "</tr></thead><tbody>";
      html += q.rows.map((r) => "<tr>" + r.map((v) => "<td>" + v + "</td>").join("") + "</tr>").join("");
      html += "</tbody></table>";
      sqlOut.innerHTML = html;
    }

    sim.querySelectorAll("[data-sim-fac]").forEach((btn) => {
      btn.addEventListener("click", () => {
        activeQueryKey = btn.dataset.simFac;
        sim.querySelectorAll("[data-sim-fac]").forEach((b) => b.classList.toggle("active", b === btn));
        if (sqlInput) sqlInput.textContent = queries[activeQueryKey].sql;
        renderSqlTable(activeQueryKey);
      });
    });

    if (sqlRun) {
      sqlRun.addEventListener("click", () => renderSqlTable(activeQueryKey));
    }

    // API Swagger simulator
    const apiBtn = sim.querySelector("#sim-api-send");
    const apiResp = sim.querySelector("#sim-api-resp");
    if (apiBtn && apiResp) {
      apiBtn.addEventListener("click", () => {
        apiResp.textContent = "Enviando requisição REST...";
        setTimeout(() => {
          apiResp.textContent = JSON.stringify({
            status: "200 OK",
            latency: "42 ms",
            endpoint: "/api/crm/v1/customerVendor",
            items: [
              { code: "000001", store: "01", name: "TOTVS S.A.", active: true },
              { code: "000002", store: "01", name: "CLIENTE EXEMPLO LTDA", active: true }
            ]
          }, null, 2);
        }, 260);
      });
    }

    // Logs multi-tag filter
    const logLines = [
      { tag: "ERROR", text: "[11:42:08] [ERROR] THREAD ERROR: Alias SA1 não posicionado em MATA410" },
      { tag: "WARNING", text: "[11:42:11] [WARNING] Tempo elevado no DBAccess (1.42s) em SD2010" },
      { tag: "REST", text: "[11:42:14] [REST] GET /api/crm/v1/customerVendor -> 200 OK (38ms)" },
      { tag: "ERROR", text: "[11:42:19] [ERROR] DBError -35: Chave duplicada em SC5010" },
      { tag: "REST", text: "[11:42:22] [REST] POST /api/fat/v1/orders -> 201 Created (64ms)" }
    ];
    const logBox = sim.querySelector("#sim-logs-output");
    const tagBtns = sim.querySelectorAll("[data-sim-logtag]");
    function updateSimLogs() {
      if (!logBox) return;
      const activeTags = Array.from(tagBtns).filter((b) => b.classList.contains("active")).map((b) => b.dataset.simLogtag);
      const filtered = activeTags.length ? logLines.filter((l) => activeTags.includes(l.tag)) : logLines;
      logBox.textContent = filtered.map((l) => l.text).join("\n");
    }
    tagBtns.forEach((b) => {
      b.addEventListener("click", () => {
        b.classList.toggle("active");
        updateSimLogs();
      });
    });
    updateSimLogs();
  }

  function initContentMakerSimulator() {
    const sim = document.getElementById("contentmaker-sim");
    if (!sim) return;
    initSimTabs("#contentmaker-sim");

    const govBtn = sim.querySelector("#cm-send-gov");
    const govStatus = sim.querySelector("#cm-gov-status");
    if (govBtn && govStatus) {
      govBtn.addEventListener("click", () => {
        govStatus.textContent = "✓ Pacote How To + Thumbnail disparado à Governança com sucesso!";
        govStatus.style.color = "#10b981";
      });
    }

    const checks = sim.querySelectorAll(".cm-check-item input[type='checkbox']");
    const progressEl = sim.querySelector("#cm-check-progress");
    function updateChecklist() {
      if (!progressEl || !checks.length) return;
      const done = Array.from(checks).filter((c) => c.checked).length;
      progressEl.textContent = done + " de " + checks.length + " critérios validados";
    }
    checks.forEach((c) => c.addEventListener("change", updateChecklist));
    updateChecklist();
  }

  function initScopeSimulator() {
    const sim = document.getElementById("scope-sim");
    if (!sim) return;
    initSimTabs("#scope-sim");

    const aiBtn = sim.querySelector("#scope-run-ai");
    const aiOut = sim.querySelector("#scope-ai-out");
    if (aiBtn && aiOut) {
      aiBtn.addEventListener("click", () => {
        aiOut.textContent = "Executando pipeline de 3 agentes especialistas (Pilha → Contexto → Causa Raiz)...";
        setTimeout(() => {
          aiOut.textContent =
            "Agente 1 (Pilha): Exceção disparada em U_PE_M410STTS (linha 84) chamado por MATA410.\n" +
            "Agente 2 (Contexto): Tabela SA1 não estava posicionada antes da leitura de A1_CGC.\n" +
            "Agente 3 (Solução): Salvar área com GetArea()/RestArea() e validar DbSeek antes de acessar SA1->A1_CGC.";
        }, 320);
      });
    }
  }

  // =========================================================================
  // BOOTSTRAP
  // =========================================================================
  document.addEventListener("DOMContentLoaded", () => {
    const pageTool = document.body.dataset.toolId || "hub";
    initThemeSwitcher();
    initCountUps();
    initScrollReveal();
    initDrawerAndAbout();
    initSuggestionModal();
    initHomeFilters();
    initLiveStats(pageTool);

    if (document.getElementById("comment-form")) {
      initCommentsWidget(pageTool, "comment-form", "comments-list", "comments-count");
    }

    initTotvsHubSimulator();
    initContentMakerSimulator();
    initScopeSimulator();
  });
})();
