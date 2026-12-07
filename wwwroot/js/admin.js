(function () {
  const $ = (s) => document.querySelector(s);
  const sb = $('#sidebar'), bd = $('#backdrop');

  $('#sidebarToggle')?.addEventListener('click', (e) => {
    e.preventDefault();
    if (window.innerWidth >= 992) {
      const nextPinned = !document.body.classList.contains('sidebar-pinned');
      document.body.classList.remove('sidebar-hover-init', 'sidebar-no-anim');
      document.body.classList.toggle('sidebar-pinned', nextPinned);
      if (!nextPinned) {
        sb?.classList.remove('hover-expanded');
        try { sessionStorage.removeItem('sidebar-keep-hover'); } catch (_) {}
      }
      try { localStorage.setItem('sidebar-pinned', nextPinned ? '1' : '0'); } catch (_) {}
    } else {
      sb?.classList.remove('hover-expanded');
      sb?.classList.toggle('open');
      bd?.classList.toggle('show');
    }
  });
  bd?.addEventListener('click', () => { sb?.classList.remove('open'); bd?.classList.remove('show'); });

  // Desktop hover sidebar: stay open while hovering or across clicks inside sidebar, close cleanly when leaving
  if (sb) {
    let isUnloading = false;
    window.addEventListener('beforeunload', () => { isUnloading = true; });
    window.addEventListener('pageshow', (e) => {
      isUnloading = false;
      document.body.classList.remove('sidebar-hover-init', 'sidebar-no-anim');
      if (e.persisted && !document.body.classList.contains('sidebar-pinned') && !sb.matches(':hover')) {
        sb.classList.remove('hover-expanded');
        try { sessionStorage.removeItem('sidebar-keep-hover'); } catch (_) {}
      }
    });

    const clearHover = () => {
      sb.classList.remove('hover-expanded');
      document.body.classList.remove('sidebar-hover-init');
      try { sessionStorage.removeItem('sidebar-keep-hover'); } catch (_) {}
    };

    sb.addEventListener('mouseenter', () => {
      if (window.innerWidth >= 992 && !document.body.classList.contains('sidebar-pinned')) {
        sb.classList.add('hover-expanded');
      }
    });
    sb.addEventListener('mousedown', (e) => {
      if (window.innerWidth >= 992) {
        if (!document.body.classList.contains('sidebar-pinned')) {
          sb.classList.add('hover-expanded');
        }
        if (e.target.closest('a[href]')) {
          try { sessionStorage.setItem('sidebar-keep-hover', '1'); } catch (_) {}
        }
      }
    });
    sb.addEventListener('click', (e) => {
      if (window.innerWidth >= 992 && e.target.closest('a[href]')) {
        try { sessionStorage.setItem('sidebar-keep-hover', '1'); } catch (_) {}
      }
    });
    sb.addEventListener('mouseleave', () => {
      if (window.innerWidth >= 992 && !isUnloading && !document.body.classList.contains('sidebar-pinned')) {
        clearHover();
      }
    });
    document.addEventListener('pointerdown', (e) => {
      if (window.innerWidth < 992 || document.body.classList.contains('sidebar-pinned')) return;
      if (sb.classList.contains('hover-expanded') && !sb.contains(e.target)) {
        clearHover();
      }
    });
    window.addEventListener('blur', () => {
      if (window.innerWidth >= 992 && !isUnloading && !document.body.classList.contains('sidebar-pinned')) {
        clearHover();
      }
    });
    document.addEventListener('mousemove', (e) => {
      if (window.innerWidth < 992) return;
      if (!sb.classList.contains('hover-expanded') || document.body.classList.contains('sidebar-pinned')) return;
      const r = sb.getBoundingClientRect();
      if (!sb.contains(e.target) && (e.clientX > r.right + 2 || e.clientX < r.left || e.clientY < r.top || e.clientY > r.bottom)) {
        clearHover();
      }
    }, { passive: true });
  }
  try { sessionStorage.removeItem('sidebar-hovering'); } catch (_) {}
  document.documentElement.classList.remove('sidebar-hovering');

  const themeBtn = $('#themeToggle');
  function normalizeTheme(v) {
    if (!v) return null;
    v = String(v).trim().toLowerCase();
    if (v === 'white' || v === 'light') return 'white';
    if (v === 'black' || v === 'dark') return 'black';
    return null;
  }
  function getCookie(name) {
    const m = document.cookie.match(new RegExp('(^|; )' + name + '=([^;]+)'));
    return m ? decodeURIComponent(m[2]) : null;
  }
  const applyTheme = (t, persistServer) => {
    t = normalizeTheme(t) || 'white';
    const bs = t === 'black' ? 'dark' : 'light';

    document.documentElement.dataset.theme = t;
    document.documentElement.setAttribute('data-theme', t);
    document.documentElement.setAttribute('data-pub-theme', t);
    document.documentElement.setAttribute('data-bs-theme', bs);
    document.documentElement.classList.remove('theme-white', 'theme-light', 'theme-black', 'theme-dark');
    document.documentElement.classList.add('theme-' + t, 'theme-' + bs);

    if (document.body) {
      document.body.classList.remove('theme-white', 'theme-light', 'theme-black', 'theme-dark');
      document.body.classList.add('theme-' + t, 'theme-' + bs);
    }

    try {
      localStorage.setItem('theme', t);
      localStorage.setItem('theme-v3', '1');
      localStorage.removeItem('theme-v2');
      localStorage.removeItem('cms-theme');
      localStorage.removeItem('admin-theme');
      localStorage.removeItem('pub-theme');
      localStorage.removeItem('gdc_theme');
      localStorage.removeItem('selected-theme');
    } catch (_) {}

    const cVal = t + ";path=/;max-age=31536000;SameSite=Lax";
    document.cookie = "theme=" + cVal;
    document.cookie = "cms_theme=" + cVal;
    document.cookie = "admin_theme=" + cVal;
    document.cookie = "pub_theme=" + cVal;
    document.cookie = "gdc_theme=" + cVal;

    if (persistServer) {
      try {
        if (window.fetch) {
          fetch('/Admin/Settings/SetTheme?theme=' + encodeURIComponent(t), {
            method: 'POST',
            headers: { 'X-Requested-With': 'XMLHttpRequest' },
            credentials: 'same-origin'
          }).catch(function () {});
        }
      } catch (_) {}
    }

    if (themeBtn) {
      themeBtn.innerHTML = t === 'black' ? '<i class="bi bi-sun-fill text-warning"></i>' : '<i class="bi bi-moon-stars-fill"></i>';
      themeBtn.title = t === 'black' ? 'Switch to White (Light) Theme' : 'Switch to Black (Dark) Theme';
    }
  };

  const initialTheme = (localStorage.getItem('theme-v3') ? normalizeTheme(localStorage.getItem('theme')) : null)
    || normalizeTheme(document.documentElement.getAttribute('data-theme'))
    || normalizeTheme(document.documentElement.getAttribute('data-pub-theme'))
    || normalizeTheme(getCookie('theme'))
    || 'white';

  applyTheme(initialTheme, false);

  window.addEventListener('storage', (e) => {
    if (e.key === 'theme' || e.key === 'theme-v3') {
      const normalized = normalizeTheme(localStorage.getItem('theme'));
      if (normalized) {
        applyTheme(normalized, false);
      }
    }
  });

  themeBtn?.addEventListener('click', (e) => {
    e.preventDefault();
    const cur = normalizeTheme(
      document.documentElement.getAttribute('data-theme') ||
      localStorage.getItem('theme')
    ) || 'white';
    const next = cur === 'black' ? 'white' : 'black';
    applyTheme(next, true);
    window.dispatchEvent(new Event('themechange'));
  });

  // Confirmation dialog for any form with data-confirm
  const modalEl = $('#confirmModal');
  if (modalEl) {
    const modal = new bootstrap.Modal(modalEl); let pending = null;
    document.addEventListener('submit', (e) => {
      const f = e.target; const msg = f.dataset?.confirm;
      if (msg && !f.dataset.confirmed) { e.preventDefault(); pending = f; $('#confirmText').textContent = msg; modal.show(); }
    });
    $('#confirmOk').addEventListener('click', () => {
      if (pending) {
        pending.dataset.confirmed = '1';
        modal.hide();
        try { window.__cmsSaveScroll && window.__cmsSaveScroll(); } catch (_) {}
        pending.submit();
      }
    });
  }

  // Auto-submit filter selects
  document.querySelectorAll('[data-autosubmit]').forEach(el => el.addEventListener('change', () => el.form.submit()));
  // Prevent double submit (unless handled via AJAX filter form)
  document.addEventListener('submit', (e) => {
    const f = e.target;
    if (f.dataset.ajaxFilter === 'true') return;
    if (f.dataset.confirm && !f.dataset.confirmed) return;
    f.querySelectorAll('button[type=submit]:not([data-keep])').forEach(b => { setTimeout(() => b.disabled = true, 0); });
  });
  // Attendance status helpers and live summary
  function refreshAttendanceSummary() {
    const table = document.querySelector('#attTable');
    if (!table) return;
    ['Present', 'Absent', 'Leave'].forEach(status => {
      const count = table.querySelectorAll('input[type=radio][value="' + status + '"]:checked').length;
      const target = document.querySelector('[data-att-count="' + status + '"]');
      if (target) target.textContent = count;
    });
  }
  document.querySelectorAll('.attendance-status-input').forEach(r => r.addEventListener('change', refreshAttendanceSummary));
  document.querySelectorAll('[data-mark-all]').forEach(b => b.addEventListener('click', () => {
    document.querySelectorAll('input[type=radio][value="' + b.dataset.markAll + '"]').forEach(r => {
      r.checked = true;
      r.dispatchEvent(new Event('change', { bubbles: true }));
    });
    refreshAttendanceSummary();
  }));
  refreshAttendanceSummary();
  // Password show/hide toggle buttons
  document.addEventListener('click', (e) => {
    const btn = e.target.closest('[data-toggle-pw]');
    if (!btn) return;
    const inp = document.querySelector(btn.dataset.togglePw);
    if (!inp) return;
    const show = inp.type === 'password';
    inp.type = show ? 'text' : 'password';
    const ic = btn.querySelector('i');
    if (ic) ic.className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
  });

  // Searchable foreign-key selects (search by Roll No, Registration No, Name, or Invoice No)
  function autoFillPaymentAmount(sel) {
    if (sel.id !== 'f_StudentFeeId') return;
    const amtInput = document.getElementById('f_Amount');
    if (!amtInput) return;
    const opt = sel.options[sel.selectedIndex];
    const m = opt?.textContent?.match(/\[Due:\s*Rs\s*([\d,]+)\]/i);
    if (m && (!amtInput.value || amtInput.value === '0' || amtInput.dataset.autofilled === '1')) {
      amtInput.value = m[1].replace(/,/g, '');
      amtInput.dataset.autofilled = '1';
    }
  }

  document.querySelectorAll('.select-search-input').forEach(inp => {
    const sel = document.querySelector(inp.dataset.select || inp.dataset.targetSelect);
    const box = inp.closest('.searchable-select-wrap')?.querySelector('.select-search-results');
    if (!sel) return;
    const getAllOpts = () => Array.from(sel.options).filter(o => o.value !== '').map(o => ({ value: o.value, text: o.textContent }));

    autoFillPaymentAmount(sel);
    sel.addEventListener('change', () => autoFillPaymentAmount(sel));

    function rankOption(text, term) {
      const lower = text.toLowerCase();
      if (lower.startsWith(term)) return 0;
      const parts = lower.split(/[\s|—\-()\[\]:]+/).filter(Boolean);
      if (parts.some(p => p.startsWith(term))) return 1;
      if (lower.includes(term)) return 2;
      return 99;
    }

    function renderResults(q, showAllOnEmpty) {
      const allOpts = getAllOpts();
      const term = q.trim().toLowerCase();
      let firstMatch = null;
      let bestRank = 99;
      Array.from(sel.options).forEach(o => {
        if (!o.value) return;
        const rk = !term ? 0 : rankOption(o.textContent, term);
        const hit = rk < 99;
        o.hidden = !hit;
        if (hit && rk < bestRank) { bestRank = rk; firstMatch = o; }
      });
      if (!box) {
        if (term && firstMatch) { sel.value = firstMatch.value; }
        return;
      }
      if (!term && !showAllOnEmpty) { box.classList.add('d-none'); box.innerHTML = ''; return; }
      const matches = allOpts
        .map(o => ({ ...o, rk: !term ? 0 : rankOption(o.text, term) }))
        .filter(o => o.rk < 99)
        .sort((a, b) => a.rk - b.rk || a.text.localeCompare(b.text))
        .slice(0, 20);
      if (matches.length === 0) {
        box.innerHTML = '<div class="list-group-item small text-muted">No matching record found.</div>';
        box.classList.remove('d-none');
        return;
      }
      if (term && firstMatch) {
        sel.value = firstMatch.value;
        autoFillPaymentAmount(sel);
      }
      box.innerHTML = matches.map(m =>
        `<button type="button" class="list-group-item list-group-item-action small py-2 text-start" data-val="${m.value}">${m.text.replace(/[&<>]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;'}[c]))}</button>`
      ).join('');
      box.classList.remove('d-none');
    }

    inp.addEventListener('input', () => renderResults(inp.value, false));
    inp.addEventListener('focus', () => renderResults(inp.value, true));
    if (box) {
      box.addEventListener('click', (e) => {
        const btn = e.target.closest('[data-val]');
        if (!btn) return;
        Array.from(sel.options).forEach(o => o.hidden = false);
        sel.value = btn.dataset.val;
        inp.value = btn.textContent;
        box.classList.add('d-none');
        autoFillPaymentAmount(sel);
        if (inp.dataset.autosubmitSelect === 'true' && sel.form) {
          sel.dispatchEvent(new Event('change', { bubbles: true }));
          if (sel.form.dataset.ajaxFilter === 'true') {
            sel.form.dispatchEvent(new CustomEvent('ajax-filter-submit', { bubbles: true }));
          } else {
            sel.form.submit();
          }
        }
      });
      document.addEventListener('click', (e) => {
        if (!inp.closest('.searchable-select-wrap')?.contains(e.target)) box.classList.add('d-none');
      });
    }
  });

  // Live prefix autocomplete for Student search inputs ([data-student-autocomplete="true"])
  document.querySelectorAll('[data-student-autocomplete="true"]').forEach(inp => {
    const wrap = inp.closest('.position-relative') || inp.parentElement;
    if (wrap) wrap.style.position = 'relative';
    const menu = document.createElement('div');
    menu.className = 'list-group position-absolute w-100 shadow-sm d-none';
    menu.style.zIndex = '1060';
    menu.style.maxHeight = '260px';
    menu.style.overflowY = 'auto';
    menu.style.top = '100%';
    menu.style.left = '0';
    (wrap || inp.parentElement).appendChild(menu);

    let timer = null;
    inp.addEventListener('input', () => {
      clearTimeout(timer);
      const q = inp.value.trim();
      if (!q) { menu.classList.add('d-none'); menu.innerHTML = ''; return; }
      timer = setTimeout(async () => {
        try {
          const form = inp.closest('form');
          const deptId = form?.querySelector('[name="DepartmentId"],[name="departmentId"]')?.value || inp.dataset.deptId || '';
          const semId = form?.querySelector('[name="SemesterId"],[name="semesterId"]')?.value || inp.dataset.semId || '';
          const url = `/Account/StudentSuggestions?q=${encodeURIComponent(q)}&departmentId=${encodeURIComponent(deptId)}&semesterId=${encodeURIComponent(semId)}`;
          const res = await fetch(url, { headers: { 'Accept': 'application/json' } });
          if (!res.ok) return;
          const items = await res.json();
          if (!Array.isArray(items) || items.length === 0) {
            menu.classList.add('d-none');
            menu.innerHTML = '';
            return;
          }
          menu.innerHTML = items.map(s => {
            const roll = s.rollNo ? `${s.rollNo} · ` : '';
            const reg = s.registrationNo ? ` (${s.registrationNo})` : '';
            const meta = [s.department, s.semester, s.session].filter(Boolean).join(' · ');
            const safeName = (s.fullName || '').replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            const pickVal = (s.registrationNo || s.rollNo || s.fullName || '').replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            return `<button type="button" class="list-group-item list-group-item-action small py-2 text-start" data-pick="${pickVal}" data-student-id="${s.id}" data-student-name="${safeName}">
              <div class="fw-semibold">${safeName} <span class="text-muted fw-normal">${roll}${reg}</span></div>
              ${meta ? `<div class="text-muted" style="font-size:0.75rem">${meta}</div>` : ''}
            </button>`;
          }).join('');
          menu.classList.remove('d-none');
        } catch (_) {}
      }, 140);
    });

    menu.addEventListener('click', (e) => {
      const btn = e.target.closest('[data-pick]');
      if (!btn) return;
      inp.value = btn.dataset.studentName || btn.dataset.pick;
      menu.classList.add('d-none');
      if (inp.form) {
        let hid = inp.form.querySelector('input[name="focusedStudentId"],input[name="StudentId"]');
        if (btn.dataset.studentId && inp.dataset.focusStudent === 'true') {
          if (!hid) {
            hid = document.createElement('input');
            hid.type = 'hidden';
            hid.name = 'focusedStudentId';
            inp.form.appendChild(hid);
          }
          hid.value = btn.dataset.studentId;
        }
        if (inp.form.dataset.ajaxFilter === 'true') {
          inp.form.dispatchEvent(new CustomEvent('ajax-filter-submit', { bubbles: true }));
        } else {
          inp.form.submit();
        }
      }
    });
    document.addEventListener('click', (e) => {
      if (!menu.contains(e.target) && e.target !== inp) menu.classList.add('d-none');
    });
  });

  // Live prefix autocomplete for Users & Roles search inputs ([data-user-autocomplete="true"])
  document.querySelectorAll('[data-user-autocomplete="true"]').forEach(inp => {
    const wrap = inp.closest('.position-relative') || inp.parentElement;
    if (wrap) wrap.style.position = 'relative';
    const menu = document.createElement('div');
    menu.className = 'list-group position-absolute w-100 shadow-sm d-none';
    menu.style.zIndex = '1060';
    menu.style.maxHeight = '260px';
    menu.style.overflowY = 'auto';
    menu.style.top = '100%';
    menu.style.left = '0';
    (wrap || inp.parentElement).appendChild(menu);

    let timer = null;
    inp.addEventListener('input', () => {
      clearTimeout(timer);
      const q = inp.value.trim();
      if (!q) { menu.classList.add('d-none'); menu.innerHTML = ''; return; }
      timer = setTimeout(async () => {
        try {
          const form = inp.closest('form');
          const deptId = form?.querySelector('[name="departmentId"],[name="DepartmentId"]')?.value || '';
          const tab = form?.querySelector('[name="tab"]')?.value || '';
          const role = form?.querySelector('[name="role"]')?.value || '';
          const url = `/Account/UserSuggestions?q=${encodeURIComponent(q)}&departmentId=${encodeURIComponent(deptId)}&tab=${encodeURIComponent(tab)}&role=${encodeURIComponent(role)}`;
          const res = await fetch(url, { headers: { 'Accept': 'application/json' } });
          if (!res.ok) return;
          const items = await res.json();
          if (!Array.isArray(items) || items.length === 0) {
            menu.classList.add('d-none');
            menu.innerHTML = '';
            return;
          }
          menu.innerHTML = items.map(u => {
            const safeName = (u.fullName || '').replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            const safeCode = (u.code || '').replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            const meta = [u.role, u.department, u.email].filter(Boolean).join(' · ');
            return `<button type="button" class="list-group-item list-group-item-action small py-2 text-start" data-pick="${safeName}">
              <div class="fw-semibold">${safeName} <span class="text-muted fw-normal">${safeCode ? `(${safeCode})` : ''}</span></div>
              ${meta ? `<div class="text-muted" style="font-size:0.75rem">${meta}</div>` : ''}
            </button>`;
          }).join('');
          menu.classList.remove('d-none');
        } catch (_) {}
      }, 140);
    });

    menu.addEventListener('click', (e) => {
      const btn = e.target.closest('[data-pick]');
      if (!btn) return;
      inp.value = btn.dataset.pick;
      menu.classList.add('d-none');
      if (inp.form) inp.form.submit();
    });
    document.addEventListener('click', (e) => {
      if (!menu.contains(e.target) && e.target !== inp) menu.classList.add('d-none');
    });
  });

  // Scroll position persistence across filter changes, actions, Edit/Details roundtrips, and POST->Redirect->GET
  (function () {
    const KEY = 'cms-scroll-pos';
    const MAP_KEY = 'cms-scroll-map';
    function normPath(p) {
      if (!p) return '/';
      return p.replace(/\/+$/, '').replace(/\/index$/i, '').toLowerCase() || '/';
    }
    const curNorm = normPath(location.pathname);
    try {
      let restoreY = null;
      const hashTarget = location.hash ? document.querySelector(location.hash) : null;
      if (hashTarget) {
        if ('scrollRestoration' in history) history.scrollRestoration = 'manual';
        const scrollToHash = () => hashTarget.scrollIntoView({ block: 'start', behavior: 'instant' });
        scrollToHash();
        requestAnimationFrame(scrollToHash);
        setTimeout(scrollToHash, 80);
      } else {
        const raw = sessionStorage.getItem(KEY);
        if (raw) {
          sessionStorage.removeItem(KEY);
          const saved = JSON.parse(raw);
          if (saved && typeof saved.y === 'number' && saved.y > 0 && (saved.path === location.pathname || saved.base === curNorm)) {
            restoreY = saved.y;
          }
        }
        if (restoreY === null) {
          const mapRaw = sessionStorage.getItem(MAP_KEY);
          if (mapRaw) {
            const map = JSON.parse(mapRaw);
            if (map && typeof map[curNorm] === 'number' && map[curNorm] > 0) {
              restoreY = map[curNorm];
            }
          }
        }
        if (restoreY !== null && restoreY > 0) {
          if ('scrollRestoration' in history) history.scrollRestoration = 'manual';
          const applyRestore = () => window.scrollTo({ top: restoreY, behavior: 'instant' });
          applyRestore();
          requestAnimationFrame(applyRestore);
          setTimeout(applyRestore, 60);
          setTimeout(applyRestore, 160);
          window.addEventListener('load', applyRestore, { once: true });
        }
      }
    } catch (_) {}
    const saveScroll = () => {
      try {
        sessionStorage.setItem(KEY, JSON.stringify({ path: location.pathname, base: curNorm, y: window.scrollY }));
        const mapRaw = sessionStorage.getItem(MAP_KEY);
        const map = mapRaw ? JSON.parse(mapRaw) : {};
        map[curNorm] = window.scrollY;
        sessionStorage.setItem(MAP_KEY, JSON.stringify(map));
      } catch (_) {}
    };
    window.__cmsSaveScroll = saveScroll;
    window.addEventListener('beforeunload', saveScroll);
    document.addEventListener('submit', saveScroll, true);
    document.addEventListener('change', (e) => { if (e.target && e.target.matches && e.target.matches('select,input')) saveScroll(); }, true);
    document.addEventListener('click', (e) => {
      const a = e.target && e.target.closest ? e.target.closest('a[href],button[type="submit"]') : null;
      if (!a) return;
      if (a.closest('#sidebar')) {
        try {
          const targetHref = a.getAttribute('href');
          if (targetHref) {
            const targetNorm = normPath(targetHref.split('?')[0]);
            if (targetNorm !== curNorm) {
              sessionStorage.removeItem(KEY);
              const mapRaw = sessionStorage.getItem(MAP_KEY);
              if (mapRaw) {
                const map = JSON.parse(mapRaw);
                delete map[targetNorm];
                sessionStorage.setItem(MAP_KEY, JSON.stringify(map));
              }
            }
          }
        } catch (_) {}
      } else {
        saveScroll();
      }
    }, true);
  })();

  // Quick live table filter for Attendance & Marks tables (by Roll No, Reg No, or Name)
  document.querySelectorAll('[data-table-filter]').forEach(inp => {
    const tbl = document.querySelector(inp.dataset.tableFilter);
    if (!tbl) return;
    inp.addEventListener('input', () => {
      const term = inp.value.trim().toLowerCase();
      tbl.querySelectorAll('tbody tr').forEach(tr => {
        tr.style.display = (!term || tr.textContent.toLowerCase().includes(term)) ? '' : 'none';
      });
    });
  });
  // ---------- Multi-select (Ctrl/Cmd+click, Shift+click range, checkboxes, Ctrl+A) + "Delete selected" bar ----------
  (function () {
    const bar = document.getElementById('bulk-bar'), form = document.getElementById('bulk-form');
    if (!bar || !form) return;
    const items = () => Array.from(document.querySelectorAll('[data-bulk-id]'));
    const countEl = document.getElementById('bulk-count');
    let last = null;
    const isSel = (el) => el.classList.contains('bulk-selected');
    function set(el, on) {
      el.classList.toggle('bulk-selected', on);
      const c = el.querySelector('.bulk-chk'); if (c) c.checked = on;
    }
    function refresh() {
      const sel = items().filter(isSel);
      countEl.textContent = sel.length;
      bar.hidden = sel.length === 0;
      document.body.classList.toggle('bulk-selecting', sel.length > 0);
      const all = document.querySelector('.bulk-all');
      if (all) { const n = items().length; all.checked = n > 0 && sel.length === n; all.indeterminate = sel.length > 0 && sel.length < n; }
    }
    document.addEventListener('mousedown', (e) => { if (e.shiftKey && e.target.closest('[data-bulk-id]')) e.preventDefault(); });
    document.addEventListener('click', (e) => {
      const chk = e.target.closest('.bulk-chk');
      const row = e.target.closest('[data-bulk-id]');
      if (e.target.closest('.bulk-all')) {
        const on = e.target.closest('.bulk-all').checked; items().forEach(i => set(i, on)); refresh(); return;
      }
      if (!row || e.target.closest('#bulk-bar')) return;
      if (chk) {                       // tick box
        if (e.shiftKey && last) rangeTo(row, chk.checked); else set(row, chk.checked);
        last = row; refresh(); return;
      }
      if (e.ctrlKey || e.metaKey) {    // Ctrl+click toggles
        e.preventDefault(); set(row, !isSel(row)); last = row; refresh(); return;
      }
      if (e.shiftKey && last) {        // Shift+click selects the range
        e.preventDefault(); rangeTo(row, true); refresh(); return;
      }
    }, true);
    function rangeTo(row, on) {
      const list = items(), a = list.indexOf(last), b = list.indexOf(row);
      if (a < 0 || b < 0) { set(row, on); return; }
      list.slice(Math.min(a, b), Math.max(a, b) + 1).forEach(i => set(i, on));
    }
    document.addEventListener('keydown', (e) => {
      const tag = (e.target.tagName || '').toLowerCase();
      if (['input', 'select', 'textarea'].includes(tag) || e.target.isContentEditable) return;
      if (e.key === 'Escape') { items().forEach(i => set(i, false)); refresh(); }
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'a' && items().length) { e.preventDefault(); items().forEach(i => set(i, true)); refresh(); }
    });
    document.getElementById('bulk-clear').addEventListener('click', () => { items().forEach(i => set(i, false)); refresh(); });
    function submitBulk(actionUrl, confirmMsg) {
      const sel = items().filter(isSel); if (!sel.length) return;
      const box = document.getElementById('bulk-ids'); box.innerHTML = '';
      sel.forEach(i => { const h = document.createElement('input'); h.type = 'hidden'; h.name = 'ids'; h.value = i.dataset.bulkId; box.appendChild(h); });
      if (actionUrl) form.setAttribute('action', actionUrl);
      form.dataset.confirm = confirmMsg;
      delete form.dataset.confirmed;
      form.requestSubmit();
    }
    const bulkDeleteBtn = document.getElementById('bulk-delete');
    if (bulkDeleteBtn) {
      bulkDeleteBtn.addEventListener('click', () => {
        const sel = items().filter(isSel);
        submitBulk(null, 'Delete ' + sel.length + ' selected ' + (form.dataset.noun || 'records') + '?');
      });
    }
    bar.querySelectorAll('[data-bulk-action]').forEach(btn => {
      btn.addEventListener('click', () => {
        const sel = items().filter(isSel); if (!sel.length) return;
        const tpl = btn.dataset.bulkConfirm || 'Apply action to {count} selected {noun}?';
        const msg = tpl.replace('{count}', String(sel.length)).replace('{noun}', form.dataset.noun || 'records');
        submitBulk(btn.dataset.bulkAction, msg);
      });
    });
    refresh();
  })();
})();
