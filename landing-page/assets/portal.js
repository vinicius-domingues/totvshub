(function () {
  "use strict";

  document.documentElement.classList.add("js-ready");

  // =========================================================================
  // 0. THEME SWITCHER: Escuro, Claro Clássico, Star Wars, Vice City, Mario, Akatsuki
  // =========================================================================
  const THEMES = [
    { id: "dark", label: "Escuro", colors: ["#070b14", "#38bdf8"], badge: "" },
    { id: "light", label: "Claro Clássico", colors: ["#f4f7fb", "#0284c7"], badge: "" },
    { id: "starwars", label: "Star Wars", colors: ["#020308", "#ffe81f"], badge: "★" },
    { id: "vicecity", label: "Vice City", colors: ["#ff2a85", "#00f5d4"], badge: "◆" },
    { id: "mario", label: "Mario", colors: ["#e52521", "#facc15"], badge: "●" },
    { id: "akatsuki", label: "Akatsuki", colors: ["#080507", "#dc2626"], badge: "☁" }
  ];

  const SPECIAL_THEME_FX = {
    starwars: () =>
      '<div class="fx-stars" aria-hidden="true"></div>' +
      '<div class="fx-saber" aria-hidden="true"></div>',
    vicecity: () => {
      const starPath = '<path d="M12 2l3.1 6.3 7 1-5 4.9 1.2 6.9L12 17.8 5.7 21.1l1.2-6.9-5-4.9 7-1L12 2z"/>';
      return (
        '<div class="fx-grid-floor" aria-hidden="true"></div>' +
        '<div class="fx-wanted-wrap" aria-hidden="true">' +
          '<div class="fx-wanted-stars">' +
            '<svg class="fx-wstar" style="--si:0" viewBox="0 0 24 24" fill="currentColor">' + starPath + '</svg>' +
            '<svg class="fx-wstar" style="--si:1" viewBox="0 0 24 24" fill="currentColor">' + starPath + '</svg>' +
            '<svg class="fx-wstar" style="--si:2" viewBox="0 0 24 24" fill="currentColor">' + starPath + '</svg>' +
            '<svg class="fx-wstar" style="--si:3" viewBox="0 0 24 24" fill="currentColor">' + starPath + '</svg>' +
            '<span class="fx-wstar-fifth-slot">' +
              '<span class="fx-fifth-ring"></span>' +
              '<svg class="fx-wstar-fifth" viewBox="0 0 24 24" fill="currentColor">' + starPath + '</svg>' +
            '</span>' +
          '</div>' +
        '</div>'
      );
    },
    mario: () =>
      '<svg class="fx-star-icon" viewBox="0 0 64 64" fill="currentColor" aria-hidden="true">' +
      '<path d="M32 4l8.4 17 18.8 2.7-13.6 13.3 3.2 18.7L32 46.8 15.2 55.7l3.2-18.7L4.8 23.7 23.6 21 32 4z" stroke="#b45309" stroke-width="2.5" stroke-linejoin="round"/>' +
      '<ellipse cx="26" cy="30" rx="2.3" ry="5" fill="#1e293b"/>' +
      '<ellipse cx="38" cy="30" rx="2.3" ry="5" fill="#1e293b"/>' +
      '</svg>',
    akatsuki: () => {
      const cloudSvg =
        '<svg viewBox="0 0 140 80" fill="none" aria-hidden="true">' +
        '<path d="M34 62h74c14 0 24-9 24-21 0-11-8-20-19-21-4-11-15-18-28-18-11 0-21 6-26 15-4-2-9-3-14-3-14 0-25 10-26 23-7 2-12 8-12 15 0 6 5 10 12 10h15z" fill="#dc2626" stroke="#ffffff" stroke-width="3.5" stroke-linejoin="round"/>' +
        '</svg>';
      const sharinganSvg =
        '<svg class="fx-sharingan" viewBox="0 0 120 120" aria-hidden="true">' +
        '<circle cx="60" cy="60" r="54" fill="#dc2626" stroke="#090406" stroke-width="5"/>' +
        '<circle cx="60" cy="60" r="34" fill="none" stroke="#090406" stroke-width="3"/>' +
        '<circle cx="60" cy="60" r="11" fill="#090406"/>' +
        '<circle cx="60" cy="26" r="7" fill="#090406"/>' +
        '<circle cx="90" cy="77" r="7" fill="#090406"/>' +
        '<circle cx="30" cy="77" r="7" fill="#090406"/>' +
        '</svg>';
      return (
        '<div class="fx-cloud c1">' + cloudSvg + '</div>' +
        '<div class="fx-cloud c2">' + cloudSvg + '</div>' +
        sharinganSvg
      );
    }
  };

  let activeThemeFxTimer = null;

  function playThemeTransition(themeId, onMidpoint) {
    const builder = SPECIAL_THEME_FX[themeId];
    if (!builder) {
      onMidpoint();
      return;
    }

    document.querySelectorAll(".theme-fx-overlay").forEach((el) => el.remove());
    if (activeThemeFxTimer) {
      clearTimeout(activeThemeFxTimer);
      activeThemeFxTimer = null;
    }

    const host = document.querySelector(".hero-shell") || document.querySelector("main") || document.body;
    const overlay = document.createElement("div");
    overlay.className = "theme-fx-overlay fx-" + themeId;
    overlay.setAttribute("aria-hidden", "true");
    overlay.innerHTML = builder();
    host.insertBefore(overlay, host.firstChild);

    // Troca o tema suavemente enquanto a animacao acontece atras do hero
    const midDelay = themeId === "vicecity" ? 760 : 260;
    const maxCleanup = themeId === "vicecity" ? 2150 : 1500;
    activeThemeFxTimer = setTimeout(() => {
      onMidpoint();
    }, midDelay);

    overlay.addEventListener("animationend", (e) => {
      if (e.target === overlay) overlay.remove();
    });
    setTimeout(() => {
      if (overlay.parentNode) overlay.remove();
    }, maxCleanup);
  }

  function getSavedTheme() {
    try {
      const saved = localStorage.getItem("vd_theme");
      if (saved && THEMES.some((t) => t.id === saved)) return saved;
    } catch {}
    return "vicecity";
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
        '<span style="font-size:0.78rem;opacity:0.8;">' + (t.badge || "") + "</span>";

      opt.addEventListener("click", () => {
        menu.hidden = true;
        btn.setAttribute("aria-expanded", "false");
        const currentTheme = document.documentElement.dataset.theme;
        if (currentTheme === t.id) return;
        playThemeTransition(t.id, () => applyTheme(t.id));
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
  // 1. ANIMATED COUNT-UP NUMBERS
  // =========================================================================
  const reducedMotion = false;
  const activeCountFrames = new WeakMap();

  function animateNumber(el, targetVal, durationMs, forceFromZero) {
    if (!el) return;
    const to = Math.max(0, parseInt(targetVal, 10) || 0);
    const prevAttr = el.dataset.currentCount;
    const isAnimating = activeCountFrames.has(el);
    if (!forceFromZero && prevAttr !== undefined && parseInt(prevAttr, 10) === to) {
      if (!isAnimating) el.textContent = to.toLocaleString("pt-BR");
      return;
    }

    const from = forceFromZero ? 0 : (prevAttr !== undefined ? (parseInt(prevAttr, 10) || 0) : 0);
    el.dataset.currentCount = String(to);

    const oldRaf = activeCountFrames.get(el);
    if (oldRaf) cancelAnimationFrame(oldRaf);

    if (from === to) {
      el.textContent = to.toLocaleString("pt-BR");
      activeCountFrames.delete(el);
      return;
    }

    const dur = durationMs || (from === 0 ? 1150 : 520);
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
        activeCountFrames.delete(el);
      }
    }

    activeCountFrames.set(el, requestAnimationFrame(step));
  }

  function parseSafeInt(raw) {
    const str = String(raw || "").trim();
    if (!str || str.indexOf("{{") >= 0) return 0;
    const n = parseInt(str.replace(/[^\d-]/g, ""), 10);
    return Number.isFinite(n) ? Math.max(0, n) : 0;
  }

  function initCountUps() {
    document.querySelectorAll("[data-countup]").forEach((el) => {
      const target = parseSafeInt(el.dataset.countup);
      el.textContent = "0";
      animateNumber(el, target, 1100, true);
    });
  }

  // =========================================================================
  // 2. SCROLL REVEAL (Somente elementos abaixo da dobra — zero flick no F5)
  // =========================================================================
  function initScrollReveal() {
    const els = document.querySelectorAll(".reveal");
    if (!els.length || typeof IntersectionObserver === "undefined") return;

    const vh = window.innerHeight || 900;
    const belowFold = [];
    els.forEach((el) => {
      const rect = el.getBoundingClientRect();
      if (rect.top > vh + 24) {
        el.classList.add("reveal-pending");
        belowFold.push(el);
      }
    });

    if (belowFold.length) {
      const obs = new IntersectionObserver(
        (entries) => {
          for (const entry of entries) {
            if (entry.isIntersecting) {
              entry.target.classList.remove("reveal-pending");
              entry.target.classList.add("reveal-animate");
              obs.unobserve(entry.target);
            }
          }
        },
        { threshold: 0.06 }
      );
      belowFold.forEach((el) => obs.observe(el));
    }

    // Animacao dos 3 passos surgindo de baixo na 1a vez que entram na tela
    const stepsRows = document.querySelectorAll(".steps-row");
    stepsRows.forEach((row) => {
      const cards = Array.from(row.querySelectorAll(".step-card"));
      if (!cards.length) return;
      cards.forEach((c, idx) => {
        c.style.setProperty("--step-i", String(idx));
        c.classList.add("step-rise-pending");
      });
      const stepObs = new IntersectionObserver(
        (entries) => {
          for (const entry of entries) {
            if (entry.isIntersecting) {
              cards.forEach((c) => {
                c.classList.remove("step-rise-pending");
                c.classList.add("step-rise-in");
              });
              stepObs.unobserve(entry.target);
            }
          }
        },
        { threshold: 0.12 }
      );
      stepObs.observe(row);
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
  function closeDrawerAnimated(drawer) {
    if (!drawer || !drawer.open || drawer.classList.contains("is-closing")) return;
    drawer.classList.add("is-closing");
    const finish = () => {
      drawer.classList.remove("is-closing");
      if (drawer.open) drawer.close();
    };
    drawer.addEventListener("animationend", finish, { once: true });
    setTimeout(finish, 260);
  }

  function initDrawerAndAbout() {
    const drawer = document.getElementById("nav-drawer");
    const openBtn = document.getElementById("open-menu-btn");
    const closeBtn = document.getElementById("close-menu-btn");
    const aboutModal = document.getElementById("about-modal");
    const closeAboutBtn = document.getElementById("close-about-btn");

    if (drawer) {
      let pressedOutside = false;
      const isOutside = (e) => {
        const r = drawer.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
      };
      drawer.addEventListener("pointerdown", (e) => { pressedOutside = isOutside(e); });
      drawer.addEventListener("pointerup", (e) => {
        if (pressedOutside && isOutside(e)) closeDrawerAnimated(drawer);
      });
    }
    wireDialogBackdropClose(aboutModal);

    if (openBtn && drawer) {
      openBtn.addEventListener("click", () => {
        drawer.classList.remove("is-closing");
        drawer.showModal();
        openBtn.setAttribute("aria-expanded", "true");
      });
      drawer.addEventListener("close", () => {
        drawer.classList.remove("is-closing");
        openBtn.setAttribute("aria-expanded", "false");
      });
    }
    if (closeBtn && drawer) {
      closeBtn.addEventListener("click", () => closeDrawerAnimated(drawer));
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
      el.addEventListener("click", () => closeDrawerAnimated(drawer));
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

  const activeTypeTimers = new WeakMap();

  function typewriterReveal(el, fullText, startDelayMs, stepMs) {
    if (!el) return;
    const prev = activeTypeTimers.get(el);
    if (prev) clearTimeout(prev);

    const text = String(fullText || "");
    if (reducedMotion || text.length === 0) {
      el.classList.remove("typing-caret");
      el.textContent = text;
      return;
    }

    el.textContent = "";
    const speed = stepMs || 16;
    let idx = 0;

    function tick() {
      el.classList.add("typing-caret");
      const chunk = text.length > 140 ? 2 : 1;
      idx = Math.min(text.length, idx + chunk);
      el.textContent = text.slice(0, idx);
      if (idx < text.length) {
        activeTypeTimers.set(el, setTimeout(tick, speed));
      } else {
        setTimeout(() => el.classList.remove("typing-caret"), 550);
      }
    }

    activeTypeTimers.set(el, setTimeout(tick, startDelayMs || 0));
  }

  function selectMuralComments(items) {
    if (!items || !items.length) return [];
    const maxMural = items.length >= 6 ? 4 : Math.max(1, Math.floor(items.length / 2));
    const scored = items.map((it, idx) => {
      const rate = it.rating != null ? Number(it.rating) : 8;
      const len = String(it.comment_text || "").length;
      const idealLenBonus = len >= 18 && len <= 190 ? 2 : (len < 18 ? 0.5 : -1);
      return { it, score: rate * 10 + idealLenBonus - idx * 0.05 };
    });
    scored.sort((a, b) => b.score - a.score);
    return scored.slice(0, maxMural).map((s) => s.it);
  }

  function renderMuralComments(muralEl, muralItems) {
    if (!muralEl) return;
    muralEl.textContent = "";
    if (!muralItems || !muralItems.length) {
      muralEl.hidden = true;
      return;
    }
    muralEl.hidden = false;
    const tilts = ["-2.1deg", "1.7deg", "1.3deg", "-1.8deg"];
    const offsets = ["0px", "8px", "-2px", "6px"];

    muralItems.forEach((item, i) => {
      const card = document.createElement("article");
      card.className = "mural-card";
      card.style.setProperty("--rot", tilts[i % tilts.length]);
      card.style.setProperty("--yoff", offsets[i % offsets.length]);

      const head = document.createElement("div");
      head.className = "mural-card-head";

      const author = document.createElement("span");
      author.className = "mural-card-author";
      author.textContent = item.author_name;
      head.appendChild(author);

      if (item.rating) {
        const badge = document.createElement("span");
        badge.className = "comment-rating-badge";
        badge.textContent = "★ " + item.rating + "/10";
        head.appendChild(badge);
      }

      const body = document.createElement("p");
      body.className = "mural-card-text";

      const dt = document.createElement("span");
      dt.className = "mural-card-date";
      dt.textContent = formatPtDate(item.created_at);

      card.appendChild(head);
      card.appendChild(body);
      card.appendChild(dt);
      muralEl.appendChild(card);

      typewriterReveal(body, item.comment_text, 120 + i * 260, 15);
    });
  }

  function renderCommentsList(container, items, hasMuralItems) {
    if (!container) return;
    container.textContent = "";
    if (!items || !items.length) {
      const empty = document.createElement("p");
      empty.style.cssText = "margin:0;color:var(--muted);font-size:0.88rem;";
      empty.textContent = hasMuralItems
        ? "Todos os comentários atuais estão em destaque no mural ao lado. Publique o seu!"
        : "Nenhum comentário ainda. Seja o primeiro a compartilhar sua experiência!";
      container.appendChild(empty);
      return;
    }
    items.forEach((item, idx) => {
      const wrap = document.createElement("article");
      wrap.className = "comment-item";

      const head = document.createElement("div");
      head.className = "comment-head";

      const authorWrap = document.createElement("span");
      authorWrap.style.cssText = "display:inline-flex;align-items:center;gap:0.45rem;flex-wrap:wrap;";
      const author = document.createElement("span");
      author.className = "comment-author";
      author.textContent = item.author_name;
      authorWrap.appendChild(author);

      if (item.rating) {
        const badge = document.createElement("span");
        badge.className = "comment-rating-badge";
        badge.textContent = "★ " + item.rating + "/10";
        authorWrap.appendChild(badge);
      }

      const dt = document.createElement("span");
      dt.className = "comment-date";
      dt.textContent = formatPtDate(item.created_at);

      head.appendChild(authorWrap);
      head.appendChild(dt);

      const body = document.createElement("p");
      body.className = "comment-text";

      wrap.appendChild(head);
      wrap.appendChild(body);
      container.appendChild(wrap);

      if (idx < 3) {
        typewriterReveal(body, item.comment_text, 160 + idx * 220, 14);
      } else {
        body.textContent = item.comment_text;
      }
    });
  }

  async function loadComments(toolId, listEl, countEl) {
    try {
      const resp = await fetch("/api/comments?tool=" + encodeURIComponent(toolId));
      const data = await resp.json();
      if (data && data.ok) {
        const allItems = data.items || [];
        if (countEl) animateNumber(countEl, allItems.length, 400);

        const muralEl = listEl && listEl.id === "comments-list" ? document.getElementById("comments-mural") : null;
        const layoutEl = muralEl ? muralEl.closest(".comments-layout") : null;

        if (muralEl) {
          if (allItems.length === 0) {
            muralEl.hidden = true;
            if (layoutEl) layoutEl.classList.add("is-empty");
            renderCommentsList(listEl, [], false);
          } else {
            if (layoutEl) layoutEl.classList.remove("is-empty");
            const muralItems = selectMuralComments(allItems);
            const muralIds = new Set(muralItems.map((it) => it.id));
            const remaining = allItems.filter((it) => !muralIds.has(it.id));
            renderMuralComments(muralEl, muralItems);
            renderCommentsList(listEl, remaining, muralItems.length > 0);
          }
        } else {
          renderCommentsList(listEl, allItems, false);
        }
      }
    } catch {}
  }

  function initCommentsWidget(toolId, formId, listId, countId) {
    const form = document.getElementById(formId || "comment-form");
    const listEl = document.getElementById(listId || "comments-list");
    const countEl = document.getElementById(countId || "comments-count");
    const commentModal = document.getElementById("comment-modal");
    const closeCommentBtn = document.getElementById("close-comment-btn");
    if (!listEl) return;

    if (commentModal) {
      wireDialogBackdropClose(commentModal);
      if (closeCommentBtn) closeCommentBtn.addEventListener("click", () => commentModal.close());
      document.querySelectorAll("[data-open-comment-modal]").forEach((btn) => {
        btn.addEventListener("click", () => {
          const fb = form ? form.querySelector(".form-feedback") : null;
          if (fb) { fb.textContent = ""; fb.className = "form-feedback"; }
          commentModal.showModal();
          const nameInput = form ? form.querySelector('[name="author_name"]') : null;
          if (nameInput) nameInput.focus();
        });
      });
    }

    // Seletor de nota 1 a 10 dentro do modal de comentario
    const ratingHidden = form ? form.querySelector('[name="rating"]') : null;
    const ratingBtns = form ? form.querySelectorAll(".rating-10-btn[data-rate]") : [];
    function setCommentRating(val) {
      if (ratingHidden) ratingHidden.value = String(val);
      ratingBtns.forEach((b) => {
        const active = parseInt(b.dataset.rate, 10) === val;
        b.classList.toggle("active", active);
        b.setAttribute("aria-pressed", active ? "true" : "false");
      });
    }
    if (ratingBtns.length) {
      setCommentRating(10);
      ratingBtns.forEach((b) => {
        b.addEventListener("click", () => setCommentRating(parseInt(b.dataset.rate, 10) || 10));
      });
    }

    loadComments(toolId, listEl, countEl);
    if (!form) return;

    form.addEventListener("submit", async (e) => {
      e.preventDefault();
      const nameEl = form.querySelector('[name="author_name"]');
      const textEl = form.querySelector('[name="comment_text"]');
      const fbEl = form.querySelector(".form-feedback");
      const btn = form.querySelector('button[type="submit"]');

      const nome = (nameEl.value || "").trim();
      const texto = (textEl.value || "").trim();
      const nota = ratingHidden ? (parseInt(ratingHidden.value, 10) || 10) : null;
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
            comment_text: texto,
            rating: nota
          })
        });
        const data = await resp.json();
        if (!resp.ok || !data.ok) throw new Error(data.error || "Falha ao comentar.");
        textEl.value = "";
        if (ratingBtns.length) setCommentRating(10);
        fbEl.textContent = "Comentário publicado!";
        fbEl.className = "form-feedback ok";
        await loadComments(toolId, listEl, countEl);
        if (commentModal && commentModal.open) {
          setTimeout(() => { if (commentModal.open) commentModal.close(); }, 750);
        }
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
    const contribBtns = document.querySelectorAll("[data-filter-contributor]");
    const filterBar = document.querySelector(".filter-bar");
    if (!tabs.length || !cards.length) return;

    let activeCategory = "all";
    let activeContributor = "";

    let badgeEl = null;
    function updateContributorBadge() {
      if (!filterBar) return;
      if (badgeEl) { badgeEl.remove(); badgeEl = null; }
      if (!activeContributor) return;
      badgeEl = document.createElement("span");
      badgeEl.className = "contributor-filter-badge";
      const txt = document.createElement("span");
      txt.textContent = "Contribuinte: " + activeContributor;
      const clr = document.createElement("button");
      clr.type = "button";
      clr.setAttribute("aria-label", "Limpar filtro de contribuinte");
      clr.textContent = "×";
      clr.addEventListener("click", () => {
        activeContributor = "";
        applyFilters();
      });
      badgeEl.appendChild(txt);
      badgeEl.appendChild(clr);
      filterBar.appendChild(badgeEl);
    }

    function applyFilters() {
      const targetContrib = activeContributor.toLowerCase();
      contribBtns.forEach((b) => {
        const isAct = targetContrib && (b.dataset.filterContributor || "").toLowerCase() === targetContrib;
        b.classList.toggle("active", Boolean(isAct));
        b.setAttribute("aria-pressed", isAct ? "true" : "false");
      });

      const counts = { all: 0, apps: 0, plataformas: 0, skills: 0 };
      let visibleIdx = 0;
      cards.forEach((card) => {
        const list = (card.dataset.contributors || "").toLowerCase().split(",").map((s) => s.trim()).filter(Boolean);
        const matchContrib = !targetContrib || list.includes(targetContrib);
        if (matchContrib) {
          counts.all++;
          if (counts[card.dataset.category] !== undefined) counts[card.dataset.category]++;
        }
        const matchCat = activeCategory === "all" || card.dataset.category === activeCategory;
        const shouldShow = matchCat && matchContrib;
        card.hidden = !shouldShow;
        card.classList.remove("card-filter-enter");
        if (shouldShow) {
          card.style.setProperty("--stagger", String(visibleIdx++));
          void card.offsetWidth;
          card.classList.add("card-filter-enter");
        }
      });

      tabs.forEach((t) => {
        const cEl = t.querySelector(".filter-count");
        if (cEl && counts[t.dataset.filter] !== undefined) {
          cEl.textContent = String(counts[t.dataset.filter]);
        }
      });

      updateContributorBadge();
    }

    tabs.forEach((tab) => {
      tab.addEventListener("click", () => {
        activeCategory = tab.dataset.filter;
        tabs.forEach((t) => {
          t.classList.toggle("active", t === tab);
          t.setAttribute("aria-selected", t === tab ? "true" : "false");
        });
        applyFilters();
      });
    });

    contribBtns.forEach((btn) => {
      btn.addEventListener("click", () => {
        const name = (btn.dataset.filterContributor || "").trim();
        if (!name) return;
        activeContributor = activeContributor.toLowerCase() === name.toLowerCase() ? "" : name;
        applyFilters();
        if (activeContributor) {
          const sec = document.getElementById("ferramentas");
          if (sec) sec.scrollIntoView({ behavior: reducedMotion ? "auto" : "smooth", block: "start" });
        }
      });
    });

    try {
      const params = new URLSearchParams(window.location.search);
      const fromUrl = (params.get("contribuinte") || "").trim();
      if (fromUrl) {
        activeContributor = fromUrl;
        applyFilters();
      }
    } catch {}

    // Gem modal with comments (sem redirecionar para Sugerir melhoria)
    const gemModal = document.getElementById("gem-modal");
    if (!gemModal) return;
    wireDialogBackdropClose(gemModal);

    const gemTitle = document.getElementById("gem-modal-title");
    const gemDesc = document.getElementById("gem-modal-desc");
    const gemLaunch = document.getElementById("gem-modal-launch");
    const gemCloseBtn = document.getElementById("close-gem-btn");
    const gemList = document.getElementById("gem-comments-list");
    const gemForm = document.getElementById("gem-comment-form");
    let currentGemId = "";

    if (gemCloseBtn) gemCloseBtn.addEventListener("click", () => gemModal.close());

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
      btn.addEventListener("click", (e) => {
        e.preventDefault();
        e.stopPropagation();
        currentGemId = btn.dataset.openGem;
        if (gemTitle) gemTitle.textContent = btn.dataset.gemTitle || "";
        if (gemDesc) gemDesc.textContent = btn.dataset.gemDesc || "";
        if (gemLaunch) gemLaunch.textContent = btn.dataset.gemLaunch || "";
        const fbEl = gemForm ? gemForm.querySelector(".form-feedback") : null;
        if (fbEl) { fbEl.textContent = ""; fbEl.className = "form-feedback"; }
        gemModal.showModal();
        loadComments(currentGemId, gemList, null);
        trackAccess(currentGemId, "");
      });
    });
  }

  // =========================================================================
  // 7B. CONTABILIZACAO DE ACESSOS + FLAG DIARIA DE VISUALIZACAO UNICA
  // =========================================================================
  function getTodayKey() {
    const d = new Date();
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, "0");
    const day = String(d.getDate()).padStart(2, "0");
    return y + "-" + m + "-" + day;
  }

  function getOrCreateVisitorId() {
    try {
      let vid = localStorage.getItem("vd_visitor_id");
      if (!vid) {
        vid = "v_" + Math.random().toString(36).slice(2) + "_" + Date.now().toString(36);
        localStorage.setItem("vd_visitor_id", vid);
      }
      return vid;
    } catch {
      return "";
    }
  }

  function initDailyViewFlag(toolId) {
    const key = (toolId || "hub").toLowerCase();
    const today = getTodayKey();
    const lsKey = "vd_daily_view_" + key;
    const ssKey = "vd_session_view_" + key;

    try {
      const seenDay = localStorage.getItem(lsKey) || sessionStorage.getItem(ssKey);
      if (seenDay === today) {
        return; // Ja contabilizado hoje para esta pessoa
      }
      localStorage.setItem(lsKey, today);
      sessionStorage.setItem(ssKey, today);
    } catch {}

    const visitorId = getOrCreateVisitorId();
    fetch("/api/track/view", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ tool_id: key, visitor_id: visitorId }),
      keepalive: true
    }).catch(() => {});
  }

  function trackAccess(toolId, targetUrl) {
    const payload = JSON.stringify({
      tool_id: (toolId || "hub").toLowerCase(),
      target_url: targetUrl || ""
    });
    try {
      if (navigator.sendBeacon) {
        const blob = new Blob([payload], { type: "application/json" });
        if (navigator.sendBeacon("/api/track/access", blob)) return;
      }
    } catch {}
    fetch("/api/track/access", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: payload,
      keepalive: true
    }).catch(() => {});
  }

  function initAccessTracking() {
    document.querySelectorAll("[data-track-access]").forEach((el) => {
      el.addEventListener("click", () => {
        const tool = el.dataset.trackAccess;
        const href = el.getAttribute("href") || "";
        trackAccess(tool, href);
      });
    });
  }

  // =========================================================================
  // 7C. LETREIRO INFINITO COM PARALLAX + CONTROLE DE PAUSA (WCAG 2.2.2)
  // =========================================================================
  function initMarqueeParallax() {
    const bar = document.querySelector(".marquee-bar");
    const parallaxEl = document.querySelector("[data-marquee-parallax]");
    const track = document.querySelector(".marquee-track");
    const toggleBtn = document.querySelector("[data-marquee-toggle]");
    if (!bar) return;

    // Clona antes de iniciar a animacao para evitar salto/flick no carregamento
    if (track) {
      if (track.children.length === 2) {
        const g1 = track.children[0].cloneNode(true);
        const g2 = track.children[1].cloneNode(true);
        g1.setAttribute("aria-hidden", "true");
        g1.querySelectorAll("a").forEach((a) => a.setAttribute("tabindex", "-1"));
        track.appendChild(g1);
        track.appendChild(g2);
      }
      track.classList.add("is-running");
    }

    if (toggleBtn) {
      toggleBtn.addEventListener("click", () => {
        const paused = bar.classList.toggle("is-paused");
        toggleBtn.setAttribute("aria-label", paused ? "Retomar letreiro" : "Pausar letreiro");
        toggleBtn.setAttribute("title", paused ? "Retomar letreiro" : "Pausar letreiro");
        toggleBtn.innerHTML = paused
          ? '<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><polygon points="6 4 20 12 6 20 6 4"/></svg>'
          : '<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/></svg>';
      });
    }

    if (parallaxEl && !reducedMotion) {
      let ticking = false;
      window.addEventListener("scroll", () => {
        if (ticking) return;
        ticking = true;
        requestAnimationFrame(() => {
          const shift = -(window.scrollY * 0.18) % 180;
          parallaxEl.style.setProperty("--marquee-shift", shift.toFixed(1) + "px");
          ticking = false;
        });
      }, { passive: true });
    }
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

        const accEl = document.getElementById("stat-accesses-total");
        if (accEl) animateNumber(accEl, data.totalAccesses, 520);

        const dlsEl = document.getElementById("stat-downloads-total");
        if (dlsEl) animateNumber(dlsEl, data.totalDownloads, 520);

        const thDlEl = document.getElementById("totvshub-downloads");
        if (thDlEl && data.tools && data.tools.totvshub) {
          animateNumber(thDlEl, data.tools.totvshub.downloads, 520);
        }

        const cmAccEl = document.getElementById("contentmaker-accesses");
        if (cmAccEl && data.tools && data.tools.contentmaker) {
          animateNumber(cmAccEl, data.tools.contentmaker.accesses, 520);
        }

        const scAccEl = document.getElementById("scope-accesses");
        if (scAccEl && data.tools && data.tools.scope) {
          animateNumber(scAccEl, data.tools.scope.accesses, 520);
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

    const urlPill = sim.querySelector(".replica-url-pill");
    const routes = {
      home: "http://contentmaker.totvs.io/",
      howto: "http://contentmaker.totvs.io/produzir/howto",
      webinar: "http://contentmaker.totvs.io/produzir/webinar",
      pub: "http://contentmaker.totvs.io/publicacoes",
      conta: "http://contentmaker.totvs.io/minha-conta"
    };
    sim.querySelectorAll(".sim-tab[data-sim-tab]").forEach((t) => {
      t.addEventListener("click", () => {
        if (urlPill) urlPill.textContent = routes[t.dataset.simTab] || "http://contentmaker.totvs.io/";
      });
    });
  }

  function initScopeSimulator() {
    const sim = document.getElementById("scope-sim");
    if (!sim) return;
    initSimTabs("#scope-sim");

    const urlPill = sim.querySelector(".replica-url-pill");
    const routes = {
      home: "https://scope.totvs.io/home",
      msrlock: "https://scope.totvs.io/msrlock",
      exporta: "https://scope.totvs.io/exporta-dados",
      err: "https://scope.totvs.io/error-log",
      dbt: "https://scope.totvs.io/dbtracer",
      console: "https://scope.totvs.io/console-log",
      prof: "https://scope.totvs.io/logprofiler",
      src: "https://scope.totvs.io/fontes"
    };
    sim.querySelectorAll(".sim-tab[data-sim-tab]").forEach((t) => {
      t.addEventListener("click", () => {
        if (urlPill) urlPill.textContent = routes[t.dataset.simTab] || "https://scope.totvs.io/home";
      });
    });

    sim.querySelectorAll("[data-scope-jump]").forEach((card) => {
      card.addEventListener("click", () => {
        const target = card.dataset.scopeJump;
        const tabBtn = sim.querySelector('.sim-tab[data-sim-tab="' + target + '"]');
        if (tabBtn) tabBtn.click();
      });
    });
  }

  // =========================================================================
  // BOOTSTRAP
  // =========================================================================
  document.addEventListener("DOMContentLoaded", () => {
    const pageTool = document.body.dataset.toolId || "hub";
    initThemeSwitcher();
    initDailyViewFlag(pageTool);
    initAccessTracking();
    initMarqueeParallax();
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
