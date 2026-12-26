namespace KwartoTV.App.Services;

/// <summary>
/// Makes a website made for a mouse (Netflix, any website tile) work like a TV app: the arrow keys move a big highlight
/// between titles and buttons, OK opens, holding OK (or Back) goes back, the rows scroll by themselves,
/// and the mouse pointer and scroll bars are hidden. Only five keys are needed: ▲ ▼ ◀ ▶ and OK.
/// ◀ at the left edge opens a KwartoTV side menu (Search, Home, Movies ... for Netflix; Back and KwartoTV home everywhere),
/// which replaces the site's own top bar (hidden on Netflix).
/// The highlight is a separate frame drawn over the page (the page's own styles and layout are not touched),
/// and styles are added as a constructed style sheet, which the site's security policy does not block.
/// </summary>
public static class TvWebScript
{
    public const string Script = @"
(function () {
  if (window.__kwTv || window.top !== window) return; window.__kwTv = true;
  var NF = /(^|\.)netflix\.com$/i.test(location.host);
  var css =
    'html{scrollbar-width:none!important} ::-webkit-scrollbar{display:none!important}' +
    'html.kw-nocursor, html.kw-nocursor *{cursor:none!important}' +
    'footer,.member-footer,.site-footer-wrapper{display:none!important}' +
    // the side menu replaces the site's top bar (shown again on search pages, and on Netflix's profile and sign-in pages)
    'html.kw-nf.kw-hidehead:not(.kw-search) .pinning-header, html.kw-nf.kw-hidehead:not(.kw-search) .main-header{display:none!important}';
  var sheet = null;
  function addCss() {
    try {
      if (!sheet) { sheet = new CSSStyleSheet(); sheet.replaceSync(css); }
      if (document.adoptedStyleSheets.indexOf(sheet) < 0) document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]);
    } catch (x) {
      if (document.getElementById('kw-tv-css')) return;
      var s = document.createElement('style'); s.id = 'kw-tv-css'; s.textContent = css; (document.head || document.documentElement).appendChild(s);
    }
  }

  // The highlight frame
  var ring = null;
  function makeRing() {
    if (ring && document.documentElement.contains(ring)) return ring;
    ring = document.createElement('div');
    var st = ring.style;
    st.position = 'fixed'; st.pointerEvents = 'none'; st.zIndex = '2147483647'; st.display = 'none';
    // thick white frame, red edge and a soft glow, so the highlight reads from the couch
    st.border = '6px solid #fff'; st.borderRadius = '10px'; st.boxSizing = 'border-box';
    st.boxShadow = '0 0 0 3px rgba(229,9,20,.95), 0 0 36px 10px rgba(255,255,255,.45), 0 0 60px 16px rgba(0,0,0,.6)';
    st.transition = 'left .14s ease-out, top .14s ease-out, width .14s ease-out, height .14s ease-out';
    document.documentElement.appendChild(ring);
    return ring;
  }

  var SEL = 'a[href],button,input,select,textarea,[role=button],[role=link],[role=tab],[role=menuitem],[role=option],[role=checkbox],video,[tabindex]:not([tabindex=""-1""])';
  // What to highlight first on each screen (the main Play button, the first profile, the first title).
  var PREFER = ['[data-uia=""play-button""]', '[data-uia*=""play-button""]', 'button.color-primary', '.profile-link', '[data-uia=""action-select-profile+primary""]',
    '.title-card-container a', '.slider-refocus', '[data-uia=""login-submit-button""]'];
  var cur = null, lastRect = null;

  function rectOf(el) {
    var r = el.getBoundingClientRect();
    // a link that wraps a picture can measure 0 x 0; use its first child with a size
    if ((r.width < 2 || r.height < 2) && el.firstElementChild) { var c = el.firstElementChild.getBoundingClientRect(); if (c.width > 2 && c.height > 2) return c; }
    return r;
  }
  function visible(el) {
    if (!el || el.disabled || el === ring) return false;
    var r = rectOf(el);
    if (r.width < 8 || r.height < 8) return false;
    if (r.bottom < -window.innerHeight || r.top > window.innerHeight * 2) return false;
    if (r.right < 0 || r.left > window.innerWidth) return false;
    var st = getComputedStyle(el);
    return st.visibility !== 'hidden' && st.display !== 'none' && parseFloat(st.opacity || '1') > 0.05;
  }
  // When a pop-up is open (title details, menus) only move inside it.
  function scope() {
    var m = document.querySelectorAll('[role=dialog],[aria-modal=true],.previewModal--container.detail-modal,.detail-modal-container');
    for (var i = m.length - 1; i >= 0; i--) if (visible(m[i]) && m[i].getBoundingClientRect().width > window.innerWidth * 0.3) return m[i];
    // A pop-up without those marks (a notice, a sign-in box): whatever covers the middle of the screen in a fixed layer.
    var el = document.elementFromPoint(window.innerWidth / 2, window.innerHeight / 2);
    for (; el && el !== document.body && el !== document.documentElement; el = el.parentElement) {
      var st = getComputedStyle(el);
      if (st.position === 'fixed' && el.getBoundingClientRect().width > window.innerWidth * 0.2 && el.querySelector(SEL)) {
        // the page's own fixed frame (a full-page app shell) is not a pop-up
        if (el.querySelectorAll(SEL).length > 60) break;
        return el;
      }
    }
    return document;
  }
  // Worth a stop for the remote: something a person would click (a label, a picture, a field), not an empty wrapper,
  // a hidden helper, a whole-page container or a decoration under another element.
  function meaningful(el) {
    var tag = el.tagName;
    if (tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA' || tag === 'VIDEO') return true;
    if (el.closest('[aria-hidden=""true""],[inert]')) return false;
    var r = rectOf(el);
    if (r.width < 24 || r.height < 18) return false;
    if (r.width * r.height > window.innerWidth * window.innerHeight * 0.6) return false;
    var hasText = (el.innerText || el.textContent || '').trim().length > 0;
    var hasPic = !!el.querySelector('img,svg,picture,video,[style*=""background-image""]') || /background-image/.test(el.getAttribute('style') || '');
    var hasName = !!(el.getAttribute('aria-label') || el.getAttribute('title') || el.getAttribute('alt'));
    if (!hasText && !hasPic && !hasName) return false;
    // a bare focusable box (tabindex only, no role, no link): only when it is small and looks like an item
    if (tag !== 'A' && tag !== 'BUTTON' && !el.getAttribute('role') && el.hasAttribute('tabindex') && r.width * r.height > window.innerWidth * window.innerHeight * 0.25) return false;
    return true;
  }
  // On screen and covered by something else (a sticky bar, a pop-up's dim layer): not reachable by a click either.
  function covered(el) {
    var r = rectOf(el);
    if (r.top < 0 || r.left < 0 || r.bottom > window.innerHeight || r.right > window.innerWidth) return false;
    var hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
    return !!hit && hit !== el && !el.contains(hit) && !hit.contains(el);
  }
  function overlap(a, b) {
    var w = Math.min(a.right, b.right) - Math.max(a.left, b.left), h = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
    return w > 0 && h > 0 ? (w * h) / Math.min(a.width * a.height, b.width * b.height) : 0;
  }
  function candidates() {
    var all = scope().querySelectorAll(SEL), out = [];
    for (var i = 0; i < all.length; i++) {
      var el = all[i];
      // a row's own scroll arrows are pressed for you at the end of the row
      if (visible(el) && meaningful(el) && (!covered(el) || isPlay(el)) && !el.closest('.handle,.handleNext,.handlePrev')) out.push(el);
    }
    // keep the outermost of nested candidates (a card link and the picture link inside it); but a title's Play button
    // stays itself even inside a clickable box (Netflix's pop-up wraps its buttons in one)
    out = out.filter(function (el) { return isPlay(el) || !out.some(function (o) { return o !== el && o.contains(el); }); });
    out = out.filter(function (el) { return isPlay(el) || !out.some(function (o) { return o !== el && el.contains(o) && isPlay(o); }); });
    // and one of two that sit on the same spot (a card and its own overlay button): the bigger one
    out.sort(function (a, b) { var ra = rectOf(a), rb = rectOf(b); return rb.width * rb.height - ra.width * ra.height; });
    var kept = [];
    out.forEach(function (el) { var r = rectOf(el); if (!kept.some(function (k) { return overlap(rectOf(k), r) > 0.6; })) kept.push(el); });
    return kept;
  }
  // a title's Play / Resume button (Netflix's pop-up and title page)
  var PLAYSEL = '[data-uia=""play-button""],[data-uia*=""play-button""],[data-uia=""resume-button""]';
  function isPlay(el) { return !!(NF && el && el.matches && (el.matches(PLAYSEL) || (el.closest && el.closest(PLAYSEL) === el))); }
  function playIn(s) {
    var l = s.querySelectorAll(PLAYSEL);
    for (var i = 0; i < l.length; i++) if (visible(l[i])) return l[i].closest('a,button,[role=button]') || l[i];
    return null;
  }
  // The pop-up scrolls inside itself (not the page): its scrolling box.
  function scroller(s) {
    for (var el = cur && s.contains(cur) ? cur : s.firstElementChild; el && el !== document.body; el = el.parentElement) {
      var st = getComputedStyle(el);
      if (/(auto|scroll)/.test(st.overflowY) && el.scrollHeight > el.clientHeight + 4) return el;
    }
    return null;
  }
  function onScreen(el) { var r = rectOf(el); return r.top >= 0 && r.top < window.innerHeight && r.left < window.innerWidth; }
  function preferred() {
    var s = scope();
    for (var i = 0; i < PREFER.length; i++) {
      var list = s.querySelectorAll(PREFER[i]);
      for (var j = 0; j < list.length; j++) if (visible(list[j]) && onScreen(list[j])) return list[j];
    }
    // A page built around a video (a single video page): start on the video, so OK plays it instead of a header link.
    var vids = s.querySelectorAll('video');
    for (var k = 0; k < vids.length; k++) if (visible(vids[k]) && onScreen(vids[k]) && rectOf(vids[k]).width > window.innerWidth * 0.3) return vids[k];
    var box = s.querySelector('input');
    if (box && visible(box) && onScreen(box)) return box;
    var c = candidates().filter(onScreen);
    c.sort(function (a, b) { var ra = rectOf(a), rb = rectOf(b); return (ra.top * 3 + ra.left) - (rb.top * 3 + rb.left); });
    return c[0] || null;
  }
  function center(r) { return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; }
  function pick(dir) {
    var list = candidates();
    var a = cur && document.contains(cur) && visible(cur) ? rectOf(cur) : lastRect;
    if (!a) return preferred();
    var ca = center(a), best = null, bs = 1e12;
    // Up/Down goes to the row above/below in the same column when there is anything there, like on a TV, instead of
    // jumping to a far corner that happens to be a little nearer.
    if (dir === 'up' || dir === 'down') {
      var inColumn = list.filter(function (el) { var r = rectOf(el); return r.left < a.right - 2 && r.right > a.left + 2 && (dir === 'down' ? r.top >= a.bottom - 4 : r.bottom <= a.top + 4); });
      if (inColumn.length) list = inColumn;
    }
    list.forEach(function (el) {
      if (el === cur || (cur && (el.contains(cur) || cur.contains(el)))) return;
      var r = rectOf(el), c = center(r), dx = c.x - ca.x, dy = c.y - ca.y, main, side;
      if (dir === 'right') { if (r.left < a.right - 4 && c.x <= ca.x + 4) return; if (r.bottom <= a.top || r.top >= a.bottom) return; main = Math.max(0, r.left - a.right); side = Math.abs(dy); }
      else if (dir === 'left') { if (r.right > a.left + 4 && c.x >= ca.x - 4) return; if (r.bottom <= a.top || r.top >= a.bottom) return; main = Math.max(0, a.left - r.right); side = Math.abs(dy); }
      else if (dir === 'down') { if (r.top < a.bottom - 4 && c.y <= ca.y + 4) return; main = Math.max(0, r.top - a.bottom); side = Math.abs(dx); }
      else { if (r.bottom > a.top + 4 && c.y >= ca.y - 4) return; main = Math.max(0, a.top - r.bottom); side = Math.abs(dx); }
      var s = main + side * (dir === 'up' || dir === 'down' ? 0.5 : 3);
      if (s < bs) { bs = s; best = el; }
    });
    return best;
  }
  function focus(el) {
    if (!el) return false;
    cur = el; lastRect = rectOf(el);
    // a text box only takes the keyboard when OK is pressed on it (then the on-screen keyboard opens)
    if (typing(el)) { if (typing(document.activeElement) && document.activeElement !== el) document.activeElement.blur(); }
    else { ourFocus = !!(NF && el.tagName === 'A' && rectOf(el).height >= 80); try { el.focus({ preventScroll: true }); } catch (x) { } ourFocus = false; }
    try { window.chrome.webview.postMessage('tvfocus:' + el.tagName + ' ' + ((el.getAttribute('aria-label') || el.textContent || el.getAttribute('href') || '').trim().slice(0, 40))); } catch (x) { }
    var r = rectOf(el);
    if (r.top < 80 || r.bottom > window.innerHeight - 40) { try { el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'smooth' }); } catch (x) { el.scrollIntoView(); } }
    draw();
    return true;
  }
  function draw() {
    var g = makeRing();
    if (menuOpen || !cur || !document.contains(cur) || !visible(cur) || watching()) { g.style.display = 'none'; return; }
    var r = rectOf(cur); lastRect = r;
    g.style.display = 'block';
    g.style.left = (r.left - 8) + 'px'; g.style.top = (r.top - 8) + 'px';
    g.style.width = (r.width + 16) + 'px'; g.style.height = (r.height + 16) + 'px';
  }
  (function loop() { try { draw(); } catch (x) { } requestAnimationFrame(loop); })();

  // At the end of a row, press the row's own next/previous arrow, then highlight the first new title.
  function pageRow(dir) {
    if (!cur) return false;
    var row = cur.closest('.lolomoRow,.rowContainer,[data-list-context],.slider,.scroll-wrap');
    if (!row) return false;
    // Already at the first (or last) title of the row: there is nothing to page to.
    var all = Array.prototype.filter.call(row.querySelectorAll(SEL), function (el) { return meaningful(el) && !el.closest('.handle,.handleNext,.handlePrev'); });
    all = all.filter(function (el) { return !all.some(function (o) { return o !== el && o.contains(el); }); });
    // The row's own arrow slides it (even from the last title in view: the titles after it are hidden from the page,
    // so they do not count here); a row without an arrow that scrolls sideways is scrolled.
    var h = edgeArrow(row, dir), sc = h ? null : hScroller(cur, row);
    if (h) nfPress(row, h);
    else if (sc) sc.scrollBy({ left: (dir === 'right' ? 1 : -1) * sc.clientWidth * 0.8, behavior: 'smooth' });
    else { if (NF) sketch('page ' + dir + ': no arrow, no scroll'); return false; }
    var was = cur;
    setTimeout(function () {
      if (cur !== was) return; // the highlight was moved meanwhile
      var best = null, bx = dir === 'right' ? 1e9 : -1e9;
      candidates().forEach(function (el) {
        if (!row.contains(el)) return; var r = rectOf(el);
        if (r.left < 0 || r.right > window.innerWidth) return;
        if (dir === 'right' ? r.left < bx : r.left > bx) { bx = r.left; best = el; }
      });
      if (best) focus(best);
    }, 750);
    return true;
  }
  // The arrow that slides a row: by its name or class, in the row or just around it, else whatever button sits at the
  // row's edge on screen (Netflix shows its arrows there, over the last title).
  function edgeArrow(row, dir) {
    var sel = dir === 'right'
      ? NF_NEXT + ', [class*=arrow i][class*=right i], [class*=chevron i][class*=right i], button[class*=next i], [role=button][class*=next i]'
      : NF_PREV + ', [class*=arrow i][class*=left i], [class*=chevron i][class*=left i], button[class*=prev i], [role=button][class*=prev i]';
    var ok = function (h) { return h && !h.disabled && h.getAttribute('aria-disabled') !== 'true' && !/disabled/i.test(String(h.className)); };
    var boxes = [row, row.parentElement, row.closest('.lolomoRow'), row.closest('[data-list-context]')];
    for (var i = 0; i < boxes.length; i++) {
      if (!boxes[i]) continue;
      var hs = boxes[i].querySelectorAll(sel);
      for (var k = 0; k < hs.length; k++) if (ok(hs[k]) && !hs[k].closest('a[href]')) return hs[k];
    }
    var r = rectOf(row), y = r.top + r.height / 2, x = dir === 'right' ? Math.min(window.innerWidth, r.right) - 14 : Math.max(0, r.left) + 14;
    for (var el = document.elementFromPoint(x, y); el && el !== document.body; el = el.parentElement) {
      if (el.closest('a[href]')) break;
      if (el.matches('button,[role=button],[class*=handle],[class*=arrow i],[class*=chevron i]') && ok(el)) return el;
    }
    return null;
  }
  // A box around the highlight that scrolls sideways (a row built as a scroller).
  function hScroller(el, stop) {
    for (var b = el.parentElement; b && b !== document.body; b = b.parentElement) {
      var cs = getComputedStyle(b);
      if (b.scrollWidth > b.clientWidth + 4 && /(auto|scroll)/.test(cs.overflowX)) return b;
      if (b === stop) stop = null;
    }
    return null;
  }
  // For the log, at most every 20 s: the highlight's place in the page (its parents' tags and classes), so a Netflix
  // page that changed its rows can be fixed from the log.
  var sketchAt = 0;
  function sketch(what) {
    if (Date.now() - sketchAt < 20000 || !cur) return; sketchAt = Date.now();
    var parts = [];
    for (var el = cur, n = 0; el && el !== document.body && n < 9; el = el.parentElement, n++) {
      var c = String(el.className && el.className.baseVal !== undefined ? el.className.baseVal : el.className || '').trim().split(/\s+/).slice(0, 3).join('.');
      parts.push(el.tagName.toLowerCase() + (el.id ? '#' + el.id : '') + (c ? '.' + c : '') + (el.getAttribute('data-list-context') ? '[ctx]' : '') + '(' + (el.parentElement ? el.parentElement.children.length : 0) + ')');
    }
    try { window.chrome.webview.postMessage('netflix:sketch ' + what + ' | ' + parts.join(' < ')); } catch (x) { }
  }
  // In a sliding row (Netflix and the like) Left/Right go to the next title in the row's own order, like a TV app:
  // when that title is off screen (or under the row's arrow), the row slides first and the highlight lands on it.
  var ROWS = '.lolomoRow,.rowContainer,[data-list-context],.slider,.scroll-wrap';
  // Netflix's rows (as Netflix's own pages build them, and as the NetflixController extension drives them): each title
  // is a "".slider-item-N"" where N is its place among the titles in view; titles out of view have no number. At the
  // edge, Netflix's own arrow (span.handleNext / handlePrev) slides the row and Netflix rebuilds the titles, numbered
  // again: the highlight then goes to the right place in the rebuilt row (found again by the row's id).
  var nfBusy = 0;
  function nfItem(el) { return el && el.closest ? el.closest('[class*=""slider-item-""]') : null; }
  function nfPos(item) { var m = /(?:^|\s)slider-item-(\d+)(?:\s|$)/.exec(item.className || ''); return m ? +m[1] : -1; }
  function nfTarget(item) { return item.querySelector('a[href*=""/watch""], a[href*=""/title""], a.slider-refocus, a[href], [role=link], [tabindex]') || item; }
  function nfVisible(row) { return Array.prototype.filter.call(row.querySelectorAll('[class*=""slider-item-""]'), function (x) { return nfPos(x) >= 0; }); }
  // a title's identity, the same after Netflix rebuilds the row: its /watch/ or /title/ number, else its name
  function nfKey(item) {
    var a = nfTarget(item), h = (a.getAttribute && a.getAttribute('href')) || '', m = /\/(?:watch|title)\/(\d+)/.exec(h);
    return m ? m[1] : ((a.getAttribute && a.getAttribute('aria-label')) || (item.innerText || item.textContent || '')).trim().slice(0, 80);
  }
  // For the log: what a row looks like where the edge failed (its classes, and anything that may be its arrow).
  function nfDiag(what, row, item) {
    try {
      var bits = [], n = 0;
      if (row) Array.prototype.forEach.call(row.querySelectorAll('*'), function (el) {
        if (n > 14) return;
        var c = String(el.className && el.className.baseVal !== undefined ? el.className.baseVal : el.className || '');
        var lab = (el.getAttribute('aria-label') || '') + ' ' + (el.getAttribute('role') || '');
        if (/handle|next|prev|arrow|more|slide|scroll/i.test(c + ' ' + lab) && !/slider-item|boxart|title-card/i.test(c)) { n++; bits.push(el.tagName + '.' + c.trim().split(/\s+/).slice(0, 3).join('.') + (lab.trim() ? '[' + lab.trim().slice(0, 30) + ']' : '')); }
      });
      window.chrome.webview.postMessage('netflix:edge ' + what + ' | item=' + (item ? String(item.className).slice(0, 60) : '-') +
        ' | row=' + (row ? row.tagName + '#' + (row.id || '') + '.' + String(row.className).trim().split(/\s+/).slice(0, 2).join('.') : '-') + ' | ' + bits.join(' , '));
    } catch (x) { }
  }
  function nfKeys(row) { return nfVisible(row).map(nfKey).join('|'); }
  // The row after a slide: the same element if Netflix kept it, else found again by its id or its place in the list.
  function nfRowAgain(row, id, ctx) {
    if (row && row.isConnected) return row;
    if (id && document.getElementById(id)) return document.getElementById(id);
    if (ctx) { var r = document.querySelector('[data-list-context=' + JSON.stringify(ctx) + ']'); if (r) return r; }
    return null;
  }
  function nfAfterSlide(row, before, pick) {
    var id = row.id, outer = row.closest('[data-list-context]'), ctx = outer ? outer.getAttribute('data-list-context') : null;
    nfBusy = Date.now() + 1200;
    setTimeout(function () {
      nfBusy = 0;
      var r = nfRowAgain(row, id, ctx); if (!r) { nfDiag('row gone after slide', null, null); return; }
      if (nfKeys(r) === before) nfDiag('did not slide', r, nfItem(cur));
      var items = nfVisible(r); if (!items.length) return;
      var it = pick(items); if (it) focus(nfTarget(it));
    }, 800);
  }
  var NF_NEXT = 'span.handleNext, .handleNext, .handle.next, [class*=handleNext], button[aria-label*=""next"" i], [role=button][aria-label*=""next"" i], [aria-label*=""more titles"" i], [aria-label*=""see more"" i]';
  var NF_PREV = 'span.handlePrev, .handlePrev, .handle.prev, [class*=handlePrev], button[aria-label*=""previous"" i], [role=button][aria-label*=""previous"" i], [aria-label*=""see previous"" i]';
  function nfHandle(row, dir) {
    // the arrow can sit in the row's slider or one level out (the whole lolomo row)
    var boxes = [row, row.closest('.lolomoRow'), row.closest('[data-list-context]')];
    for (var i = 0; i < boxes.length; i++) {
      if (!boxes[i]) continue;
      var h = boxes[i].querySelector(dir === 'right' ? NF_NEXT : NF_PREV);
      if (h && !h.disabled && h.getAttribute('aria-disabled') !== 'true' && !/disabled/i.test(String(h.className))) return h;
    }
    return null;
  }
  // Press the row's arrow like a mouse does: Netflix shows (and arms) the arrows only while the pointer is over the row.
  function nfPress(row, h) {
    var r = rectOf(h), x = r.left + r.width / 2, y = r.top + r.height / 2;
    var o = { bubbles: true, cancelable: true, view: window, clientX: x, clientY: y, button: 0 };
    try { [row.closest('.lolomoRow') || row, h].forEach(function (t) { t.dispatchEvent(new MouseEvent('mouseover', o)); t.dispatchEvent(new MouseEvent('mouseenter', { bubbles: false, clientX: x, clientY: y })); t.dispatchEvent(new MouseEvent('mousemove', o)); }); } catch (x) { }
    try { h.dispatchEvent(new PointerEvent('pointerdown', o)); h.dispatchEvent(new MouseEvent('mousedown', o)); h.dispatchEvent(new PointerEvent('pointerup', o)); h.dispatchEvent(new MouseEvent('mouseup', o)); } catch (x) { }
    h.click();
  }
  function nfStep(dir) {
    var item = nfItem(cur); if (!item || nfPos(item) < 0) { sketch('row ' + dir + ': not a numbered title'); return null; }
    var row = item.closest('[id^=""row-""]') || item.closest('.lolomoRow, .rowContainer');
    if (!row) return null;
    if (Date.now() < nfBusy) return true;   // the row is still sliding
    var next = dir === 'right' ? item.nextElementSibling : item.previousElementSibling;
    if (next && !/slider-item-/.test(next.className || '')) next = null;
    var h = nfHandle(row, dir);
    if (!next && !h) { nfDiag('no arrow ' + dir, row, item); return false; }   // the row's very end (or an arrow not found)
    var edge = !next || nfPos(next) < 0;
    if (!edge) {
      var after = dir === 'right' ? next.nextElementSibling : next.previousElementSibling, nr = rectOf(next);
      // the neighbour is the half-shown title at the edge: an unnumbered title follows it, or it is cut by the screen
      // (or sits under the row's arrow)
      edge = (after && /slider-item-/.test(after.className || '') && nfPos(after) < 0) ||
        (dir === 'right' ? nr.right > window.innerWidth - (h ? rectOf(h).width * 0.5 : 2) : nr.left < (h ? rectOf(h).width * 0.5 : 2));
    }
    if (!edge || !h) { if (next) { focus(nfTarget(next)); return true; } return false; }
    var want = next ? nfKey(next) : null, was = nfKey(item), before = nfKeys(row);
    nfPress(row, h);
    // after the slide (Netflix rebuilds the titles): the title that was next, found again by its number; else the one
    // after the title that had the highlight; else the first full title (sliding right) or the last full one (left)
    nfAfterSlide(row, before, function (items) {
      var byKey = function (k) { return items.filter(function (x) { return nfKey(x) === k; }); };
      var sorted = items.slice().sort(function (a, b) { return nfPos(a) - nfPos(b); });
      if (want) {
        var w = byKey(want);
        if (w.length) return dir === 'right' ? w[0] : w[w.length - 1];
      } else {
        var c = byKey(was)[0];
        if (c) { var i = sorted.indexOf(c), n = sorted[i + (dir === 'right' ? 1 : -1)]; return n || c; }
      }
      if (dir === 'right') return items.filter(function (x) { return nfPos(x) === 1; })[0] || sorted[0];
      var max = nfPos(sorted[sorted.length - 1]);
      return items.filter(function (x) { return nfPos(x) === max - 1; })[0] || sorted[sorted.length - 1];
    });
    return true;
  }
  // The control nearest to where the highlight was (its rectangle), for when the page replaced it.
  function nearest(r) {
    var cx = r.left + r.width / 2, cy = r.top + r.height / 2, best = null, bd = 1e9;
    Array.prototype.forEach.call(scope().querySelectorAll(SEL), function (el) {
      if (!meaningful(el) || !visible(el)) return;
      var q = rectOf(el), d = Math.abs(q.left + q.width / 2 - cx) + Math.abs(q.top + q.height / 2 - cy);
      if (d < bd) { bd = d; best = el; }
    });
    return bd < Math.max(120, r.width) ? best : null;
  }
  // Netflix's newer pages: the class names are scrambled (default-ltr-...-cache-...), so a row is known by its shape: the
  // biggest box around the highlighted title that is still about one title high. Nothing here depends on a name.
  function geoRow(el) {
    var h = rectOf(el).height, best = null;
    for (var b = el.parentElement; b && b !== document.body; b = b.parentElement) {
      var r = rectOf(b);
      if (r.height > Math.max(h * 2.4, h + 120)) break;
      if (r.width > window.innerWidth * 0.5) best = b;
    }
    return best;
  }
  // The row's titles from left to right, also those out of view or hidden from screen readers.
  function geoTitles(row) {
    var a = rectOf(cur), l = Array.prototype.filter.call(row.querySelectorAll(SEL), function (el) {
      if (el === cur) return true;
      if (el.contains(cur) || cur.contains(el)) return false;
      var r = rectOf(el);
      return r.width > a.width * 0.6 && r.height > a.height * 0.6 && r.top < a.bottom - a.height * 0.4 && r.bottom > a.top + a.height * 0.4;
    });
    l = l.filter(function (el) { return !l.some(function (o) { return o !== el && o.contains(el); }); });
    return l.sort(function (x, y) { return rectOf(x).left - rectOf(y).left; });
  }
  function geoClip(row) {
    var left = Math.max(0, rectOf(row).left), right = Math.min(window.innerWidth, rectOf(row).right);
    for (var b = cur.parentElement; b && row.contains(b); b = b.parentElement)
      if (getComputedStyle(b).overflowX !== 'visible') { left = Math.max(left, rectOf(b).left); right = Math.min(right, rectOf(b).right); }
    return { left: left, right: right };
  }
  function geoShown(el, c) { var r = rectOf(el); return r.width > 0 && r.left >= c.left - 6 && r.right <= c.right + 6; }
  // The arrow: a narrow button at the row's edge, whatever its name or language.
  function geoArrow(row, dir) {
    var a = rectOf(cur), c = geoClip(row), best = null, bd = 1e9;
    Array.prototype.forEach.call(row.querySelectorAll('button,[role=button],[tabindex]'), function (el) {
      if (el === cur || el.contains(cur) || cur.contains(el) || el.disabled || el.getAttribute('aria-disabled') === 'true') return;
      var r = rectOf(el), mid = r.left + r.width / 2, y = r.top + r.height / 2;
      if (r.width < 8 || r.width > Math.max(90, a.width * 0.55) || y < a.top || y > a.bottom) return;
      var d = Math.abs(mid - (dir === 'right' ? c.right : c.left));
      if (d < Math.max(80, window.innerWidth * 0.06) && d < bd) { bd = d; best = el; }
    });
    return best;
  }
  function geoKey(el) { return el.getAttribute('href') || el.getAttribute('data-uia') || el.getAttribute('aria-label') || (el.textContent || '').trim().slice(0, 60); }
  var geoBusy = false;
  function geoLog(what, row) {
    var tag = function (e) { var r = rectOf(e), st = getComputedStyle(e); return e.tagName.toLowerCase() + '[' + (e.getAttribute('data-uia') || e.getAttribute('aria-label') || '').slice(0, 24) + ' ' + [r.left, r.top, r.width, r.height].map(Math.round).join(',') + ' ' + st.overflowX + (st.transform !== 'none' ? ' tr' : '') + ' ' + e.scrollWidth + '/' + e.clientWidth + ' n' + e.children.length + ']'; };
    try {
      var up = [], b = cur; for (; b && up.length < 9; b = b.parentElement) { up.push(tag(b)); if (b === row) break; }
      var btn = Array.prototype.filter.call(row.querySelectorAll('button,[role=button]'), function (e) { return !cur.contains(e); }).slice(-6).map(tag);
      window.chrome.webview.postMessage('netflix:row ' + what + ' | ' + up.join(' < ') + ' | buttons ' + btn.join(' '));
    } catch (x) { }
  }
  // The box that holds both titles (the strip that slides), and how far this script has moved it (the CSS translate
  // property, which adds to the page's own transform instead of replacing it).
  function geoStrip(a, b) { for (var e = a.parentElement; e && e !== document.body; e = e.parentElement) if (e.contains(b)) return e; return null; }
  function geoOff(strip) { return strip ? parseFloat(strip.style.translate) || 0 : 0; }
  function geoTo(strip, x) { strip.style.translate = Math.abs(x) < 0.5 ? '' : x + 'px 0px'; }
  function geoAnim(set, from, to, done) {
    var t0 = performance.now(), over = false;
    function end() { if (over) return; over = true; set(to); done(); }
    if (document.hidden) { end(); return; }
    (function f() { if (over) return; var k = Math.min(1, (performance.now() - t0) / 150); if (k >= 1) { end(); return; } set(from + (to - from) * (1 - Math.pow(1 - k, 3))); requestAnimationFrame(f); })();
    setTimeout(end, 260);
  }
  // Left/Right in such a row: always the title beside this one in the same row, never one of another row. When it is
  // out of view the row slides by just that one title: its scroller, or the strip itself; only when the page has not
  // built the next titles yet is Netflix's own arrow pressed, with the titles held in place while it pages. At the last
  // title Right stays there; at the first one Left opens the side menu. False: not a row of titles.
  function geoStep(dir) {
    if (geoBusy) return true;
    if (rectOf(cur).height < 80) return false;
    var row = geoRow(cur); if (!row) return false;
    var right = dir === 'right', sign = right ? 1 : -1, list = geoTitles(row), i = list.indexOf(cur), next = list[i + sign] || null, clip = geoClip(row);
    if (list.length < 3) return false;
    if (next && geoShown(next, clip) && !covered(next)) { focus(next); return true; }
    var was = cur, x0 = rectOf(cur).left, w = rectOf(cur).width;
    var seen = list.filter(function (t) { return geoShown(t, clip); }).map(geoKey);
    // how far the row must go for [el] to be whole in view, with a part of the title after it
    function need(el, l) {
      var r = rectOf(el), k = l.indexOf(el), pad = l[k + sign] ? w * 0.3 : (clip.right >= window.innerWidth - 2 || clip.left <= 2 ? 44 : 0);
      return right ? Math.max(0, r.right + pad - clip.right) : Math.min(0, r.left - pad - clip.left);
    }
    function slideStrip(strip, el, l) {
      var t = geoOff(strip), to = t - need(el, l), r = rectOf(el);
      // the first title: back to where the page itself puts it
      if (!right && !l[l.indexOf(el) - 1] && r.left - t >= clip.left - 2 && r.right - t <= clip.right + 2) to = 0;
      geoAnim(function (x) { geoTo(strip, x); }, t, to, function () { geoBusy = false; });
    }
    function scrollIt(kind) {
      return function () {
        for (var b = cur.parentElement; b && row.contains(b); b = b.parentElement) {
          if (b.scrollWidth <= b.clientWidth + 8 || !kind.test(getComputedStyle(b).overflowX)) continue;
          b.style.scrollBehavior = 'auto'; b.style.scrollSnapType = 'none';
          var p = b.scrollLeft, by = next ? need(next, list) : sign * w * 1.1;
          b.scrollLeft = p + by; var to = b.scrollLeft;
          if (Math.abs(to - p) <= 4) continue;
          if (!next) return 'wait';
          b.scrollLeft = p; focus(next);
          (function (box) { geoAnim(function (x) { box.scrollLeft = x; }, p, to, function () { geoBusy = false; }); })(b);
          return 'done';
        }
        return '';
      };
    }
    function shift() {
      var strip = next && geoStrip(was, next); if (!strip) return '';
      var h = geoArrow(row, dir); if (h && strip.contains(h)) return '';
      focus(next); slideStrip(strip, next, list); return 'done';
    }
    var pinned = null, raw0 = x0;
    function arrow() {
      if (right && !next && list.length === 10 && /top\s*10/i.test(((row.parentElement || row).textContent || '').slice(0, 400))) return '';
      var h = geoArrow(row, dir); if (!h) return '';
      pinned = list.length > 1 ? geoStrip(was, list[i - sign] || list[i + sign] || was) : null;
      if (pinned && pinned.contains(h)) pinned = null;
      raw0 = x0 - geoOff(pinned); nfPress(row, h); cur = was;
      (function hold() {
        if (!pinned) return;
        if (!was.isConnected) { if (pinned.isConnected) geoTo(pinned, 0); pinned = null; return; }
        geoTo(pinned, geoOff(pinned) + x0 - rectOf(was).left); requestAnimationFrame(hold);
      })();
      return 'wait';
    }
    function into() { if (!next) return ''; next.scrollIntoView({ block: 'nearest', inline: right ? 'end' : 'start', behavior: 'instant' }); return 'wait'; }
    var ways = [['scroll', scrollIt(/auto|scroll/)], ['shift', shift], ['arrow', arrow], ['hidden scroll', scrollIt(/hidden|clip/)], ['into view', into]];
    function moved() { return !was.isConnected || Math.abs(rectOf(was).left - geoOff(pinned) - raw0) > 8 || geoTitles(row).length > list.length; }
    function land() {
      var hold = pinned; pinned = null; geoBusy = false; nfUnhover(row);
      if (cur !== was && was.isConnected) return;   // the highlight was moved meanwhile
      if (was.isConnected) {
        cur = was; var l = geoTitles(row), el = l[l.indexOf(was) + sign], st = el && geoStrip(was, el);
        if (el) { focus(el); if (st && !geoShown(el, clip)) { geoBusy = true; slideStrip(st, el, l); } return; }
      }
      if (hold && hold.isConnected) geoTo(hold, 0);
      var base = was.isConnected ? was : null, r = row.isConnected ? row : null;
      var pool = candidates().filter(function (e) { var q = rectOf(e); return (r ? r.contains(e) : q.top < lastRect.bottom && q.bottom > lastRect.top) && q.left >= 0 && q.right <= window.innerWidth && q.height > lastRect.height * 0.6 && e !== base; });
      pool.sort(function (m, n) { return (rectOf(m).left - rectOf(n).left) * sign; });
      var fresh = pool.filter(function (e) { return seen.indexOf(geoKey(e)) < 0; })[0];
      if (base && fresh && (rectOf(fresh).left - rectOf(base).left) * sign <= 0) fresh = null;
      if (fresh) focus(fresh);
      else if (base) { if (!right) openMenu(); else focus(base); }   // the row's very end
      else if (pool[0]) focus(pool[0]);
    }
    function go(k) {
      if (cur !== was && was.isConnected) { pinned = null; geoBusy = false; return; }
      if (k >= ways.length) {
        pinned = null; geoBusy = false; nfUnhover(row);
        if (next) geoLog(dir + ' did not move', row); else if (!right) openMenu();
        return;
      }
      var how = ways[k][1]();
      if (!how) { go(k + 1); return; }
      if (how === 'done' || next) geoOnce(ways[k][0], row);
      if (how === 'done') return;
      var n = 0; (function wait() { if (moved()) setTimeout(land, ways[k][0] === 'arrow' ? 600 : 60); else if (++n > 7) { pinned = null; go(k + 1); } else setTimeout(wait, 100); })();
    }
    geoBusy = true; nfBusy = Math.max(nfBusy, Date.now() + 500);
    // no title is under a pretend mouse here, only the row: its arrows appear without a title's preview
    if (!next) try { row.dispatchEvent(new MouseEvent('mouseover', { bubbles: true, clientX: x0 + 20, clientY: rectOf(row).top + 2 })); } catch (x) { }
    if (next) go(0); else setTimeout(function () { nfBusy = Date.now() + 1800; go(0); }, 90);
    return true;
  }
  function nfUnhover(row) { try { row.dispatchEvent(new MouseEvent('mouseout', { bubbles: true, relatedTarget: document.body })); } catch (x) { } }
  // For the log, once per way: how this Netflix moves its rows.
  var geoSaid = {};
  function geoOnce(way, row) { if (!geoSaid[way]) { geoSaid[way] = 1; geoLog('slid by ' + way, row); } }

  // While the remote's keys are used the page must not see the mouse pointer resting on it: when a row slides under it
  // Netflix would open that title's preview. A real move of the mouse (or the phone's mouse pad) gives it back.
  var keysUsed = false, ourFocus = false, px = null, py = null;
  if (NF) {
    ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'].forEach(function (t) {
      window.addEventListener(t, function (e) {
        if (!e.isTrusted) return;
        var same = px === null || (e.screenX === px && e.screenY === py);
        px = e.screenX; py = e.screenY;
        if (!same) keysUsed = false;
        if (keysUsed && !watching()) e.stopImmediatePropagation();
      }, true);
    });
    // The highlight's own focus is not told to the page either: it opens previews and pages rows on focus.
    ['focus', 'focusin'].forEach(function (t) { window.addEventListener(t, function (e) { if (ourFocus && e.target !== window) e.stopImmediatePropagation(); }, true); });
    window.addEventListener('keydown', function (e) {
      if (!/^(Arrow|Enter)/.test(e.key) || keysUsed || watching()) return;
      keysUsed = true;
      try { var h = document.querySelectorAll(':hover'), t = h[h.length - 1]; if (t) t.dispatchEvent(new MouseEvent('mouseout', { bubbles: true, relatedTarget: document.body })); } catch (x) { }
    }, true);
  }
  function rowStep(dir) {
    if (!cur) return false;
    if (NF && !cur.closest(ROWS)) return geoStep(dir);
    if (NF) { var nf = nfStep(dir); if (nf !== null) return nf; }
    var row = cur.closest(ROWS);
    if (!row) return false;
    var cards = Array.prototype.filter.call(row.querySelectorAll(SEL), function (el) { return meaningful(el) && !el.closest('.handle,.handleNext,.handlePrev'); });
    cards = cards.filter(function (el) { return !cards.some(function (o) { return o !== el && o.contains(el); }); });
    var i = cards.indexOf(cur);
    if (i < 0) for (var k = 0; k < cards.length; k++) if (cards[k].contains(cur) || cur.contains(cards[k])) { i = k; break; }
    if (i < 0) return false;
    var next = cards[i + (dir === 'right' ? 1 : -1)];
    if (!next) return false;
    var r = rectOf(next);
    if (r.width > 0 && r.left >= 0 && r.right <= window.innerWidth && !covered(next)) { focus(next); return true; }
    var h = row.querySelector(dir === 'right' ? '.handleNext,.handle.next,.scroll-wrap__btn.next,[aria-label*=""next"" i],[aria-label*=""more titles"" i]' : '.handlePrev,.handle.prev,.scroll-wrap__btn.prev,[aria-label*=""previous"" i]');
    if (h && !h.disabled && h.getAttribute('aria-disabled') !== 'true') h.click();
    else try { next.scrollIntoView({ block: 'nearest', inline: 'nearest' }); } catch (x) { }
    cur = next;
    setTimeout(function () { if (cur === next) focus(next); }, 650);
    return true;
  }
  function typing(el) { return el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable); }
  function netflixWatch() { return /netflix\./.test(location.host) && /\/watch\//.test(location.pathname); }
  function fullVideo() { var f = document.fullscreenElement; return !!f && (f.tagName === 'VIDEO' || !!f.querySelector('video')); }
  // Netflix's player controls, like the Netflix TV app: ▲ or ▼ while watching shows them and the highlight moves on
  // its buttons (Audio & Subtitles, Episodes, Next, Speed...); Back or 8 s without a key hides them again.
  var ctlUntil = 0;
  function inControls() { return netflixWatch() && Date.now() < ctlUntil; }
  function wakeControls() {
    var t = document.querySelector('.watch-video, [data-uia=""player""]') || document.body, r = t.getBoundingClientRect();
    try { t.dispatchEvent(new MouseEvent('mousemove', { bubbles: true, clientX: r.left + r.width / 2 + Math.random() * 6, clientY: r.top + r.height / 2 })); } catch (x) { }
  }
  function enterControls(dir) {
    ctlUntil = Date.now() + 8000; wakeControls();
    setTimeout(function () {
      var want = document.querySelector('[data-uia=""interrupt-autoplay-continue""]') ||
        document.querySelector(dir === 'down' ? '[data-uia=""control-audio-subtitle""]' : '[data-uia=""control-play-pause-pause""],[data-uia=""control-play-pause-play""]') ||
        document.querySelector('[data-uia^=""control-""]');
      if (want) focus(want);
    }, 250);
  }
  setInterval(function () { if (inControls()) wakeControls(); }, 2000);
  function watching() { return (netflixWatch() && !inControls()) || fullVideo(); }
  function theVideo() { var f = document.fullscreenElement, v = (f && (f.tagName === 'VIDEO' ? f : f.querySelector('video'))) || document.querySelector('video'); return v; }
  // A site's home page (/, /browse, /en, /en-us/ ...): Back from here returns to KwartoTV.
  function atRoot() { return /^\/(browse|[a-z]{2}(-[a-z]{2})?)?\/?$/i.test(location.pathname); }
  // OK on a video: play it fullscreen (the site's own player box, so its subtitles stay).
  function playFull(v) {
    var box = v.closest('[class*=player i],[id*=player i]') || v;
    if (box.getBoundingClientRect().width < v.getBoundingClientRect().width * 0.9) box = v;
    try { var r = box.requestFullscreen(); if (r && r.catch) r.catch(function () { }); } catch (x) { }
    if (v.paused) v.play().catch(function () { });
  }
  function back() {
    var m = scope();
    if (m !== document) {
      var close = m.querySelector('[aria-label*=""close"" i],.previewModal-close,[data-uia*=""close""]');
      if (!close) close = Array.prototype.find.call(m.querySelectorAll('[class*=""close"" i],' + SEL), function (b) { return /^\s*[x×✕✖]\s*$/i.test(b.textContent || '') || /close/i.test(String(b.className)); });
      if (close) { close.click(); cur = null; return; }
    }
    if (fullVideo()) { document.exitFullscreen().catch(function () { }); return; }
    // Never back into a sign-in page (after signing in, Back would ask to sign in again): back to KwartoTV instead.
    var ref = document.referrer || '';
    var fromSignIn = /accounts\.google\.|\/(login|signin|ServiceLogin|passport)/i.test(ref);
    if (!fromSignIn && (netflixWatch() || (history.length > 1 && !atRoot()))) { history.back(); cur = null; return; }
    window.chrome.webview.postMessage('home');
  }

  // The KwartoTV side menu (◀ at the left edge opens it) and the first-load hint. They live in their own shadow root,
  // so the site's styles do not reach them, styled by a constructed style sheet; built without innerHTML (Trusted Types).
  var UICSS = ':host{all:initial}' +
    '.menu{position:fixed;left:0;top:0;bottom:0;width:500px;box-sizing:border-box;padding:56px 0 40px;display:flex;flex-direction:column;gap:6px;' +
    'background:linear-gradient(90deg,rgba(8,8,12,.95) 0,rgba(8,8,12,.9) 78%,rgba(8,8,12,0) 100%);color:#fff;font:600 30px/1.2 ""Segoe UI"",system-ui,sans-serif;' +
    'transform:translateX(-105%);transition:transform .18s ease-out;pointer-events:auto}' +
    '.menu.open{transform:none}' +
    '.brand{font-size:26px;font-weight:800;letter-spacing:.08em;color:#e50914;padding:0 46px 22px}' +
    '.item{display:flex;align-items:center;gap:22px;margin:0 40px 0 18px;padding:13px 22px;border-radius:14px;border-left:6px solid transparent;color:rgba(255,255,255,.8);transition:transform .12s,background .12s}' +
    '.item.gap{margin-top:22px}.item.here{border-left-color:#e50914;color:#fff}' +
    '.item.sel{background:#fff;color:#000;transform:scale(1.05);box-shadow:0 0 34px rgba(255,255,255,.35)}' +
    '.ic{width:46px;text-align:center;font-size:30px}' +
    '.hint{position:fixed;left:32px;bottom:32px;padding:14px 26px;border-radius:12px;background:rgba(0,0,0,.8);color:#fff;font:600 26px/1.2 ""Segoe UI"",system-ui,sans-serif;white-space:pre;transition:opacity .8s;pointer-events:none;z-index:1}' +
    '.hint.gone{opacity:0}';
  // [icon, label, what it does]: a path on the site, 'search:<fallback path>', 'back' or 'home'
  var ITEMS = (NF ? [['🔍', 'Search', 'search:/search'], ['🏠', 'Home', '/browse'], ['📺', 'TV Shows', '/browse/genre/83'], ['🎬', 'Movies', '/browse/genre/34399'],
      ['🔥', 'New & Popular', '/latest'], ['➕', 'My List', '/browse/my-list']]
    : []).concat([['⟵', 'Back', 'back'], ['⌂', 'KwartoTV home', 'home']]);
  var ui = null, uiRoot = null, uiSheet = null, menu = null, menuOpen = false, sel = 0;
  function makeUi() {
    if (ui && document.documentElement.contains(ui)) return uiRoot;
    ui = document.createElement('div'); ui.id = 'kw-tv-ui';
    var st = ui.style; st.position = 'fixed'; st.left = '0'; st.top = '0'; st.width = '0'; st.height = '0'; st.zIndex = '2147483646'; st.pointerEvents = 'none';
    uiRoot = ui.attachShadow({ mode: 'open' }); menu = null;
    try { if (!uiSheet) { uiSheet = new CSSStyleSheet(); uiSheet.replaceSync(UICSS); } uiRoot.adoptedStyleSheets = [uiSheet]; }
    catch (x) { var s = document.createElement('style'); s.textContent = UICSS; uiRoot.appendChild(s); }
    document.documentElement.appendChild(ui);
    return uiRoot;
  }
  // the menu item for the screen you are on
  function hereIndex() {
    var p = location.pathname.replace(/\/$/, '') || '/';
    for (var i = 0; i < ITEMS.length; i++) if (ITEMS[i][2].replace(/^search:/, '') === p) return i;
    return -1;
  }
  function itemClass(i, here) { return 'item' + (ITEMS[i][2] === 'back' && i > 0 ? ' gap' : '') + (i === here ? ' here' : '') + (i === sel ? ' sel' : ''); }
  function renderMenu() {
    var root = makeUi();
    if (!menu) {
      menu = document.createElement('div'); menu.className = 'menu';
      var b = document.createElement('div'); b.className = 'brand'; b.textContent = 'KWARTOTV'; menu.appendChild(b);
      ITEMS.forEach(function (it, i) {
        var d = document.createElement('div'), ic = document.createElement('span'), l = document.createElement('span');
        d.className = 'item'; ic.className = 'ic'; ic.textContent = it[0]; l.textContent = it[1];
        d.appendChild(ic); d.appendChild(l);
        d.addEventListener('click', function () { sel = i; runItem(); });
        menu.appendChild(d);
      });
      root.appendChild(menu);
      menu.getBoundingClientRect(); // lay it out closed first, so opening slides in
    }
    var here = hereIndex(), items = menu.querySelectorAll('.item');
    for (var i = 0; i < items.length; i++) items[i].className = itemClass(i, here);
    menu.classList.toggle('open', menuOpen);
    ui.setAttribute('data-menu', menuOpen ? 'open' : 'closed');
  }
  function openMenu() { var h = hereIndex(); sel = h >= 0 ? h : 0; menuOpen = true; renderMenu(); try { window.chrome.webview.postMessage('tvfocus:MENU'); } catch (x) { } }
  function closeMenu() { if (!menuOpen) return; menuOpen = false; renderMenu(); draw(); }
  function moveMenu(d) { sel = Math.max(0, Math.min(ITEMS.length - 1, sel + d)); renderMenu(); }
  function runItem() {
    var a = ITEMS[sel][2];
    closeMenu();
    if (a === 'back') back();
    else if (a === 'home') window.chrome.webview.postMessage('home');
    else if (a.indexOf('search:') === 0) openSearch(a.slice(7));
    else if (location.pathname.replace(/\/$/, '') !== a) location.href = location.origin + a;
  }
  // Search: show the site's top bar again and put the keyboard in its search box (the on-screen keyboard opens);
  // when the page has no search box, open the site's search page.
  var SEARCH_IN = 'input[type=search],input[data-uia*=""search"" i],input[name*=""search"" i],input[placeholder*=""search"" i],input[aria-label*=""search"" i],input[class*=""search"" i]';
  var SEARCH_BTN = '.searchTab,[data-uia*=""search-box-launcher"" i],button[aria-label*=""search"" i],[role=button][aria-label*=""search"" i],[class*=""search"" i] button';
  function firstVisible(q) { var l = document.querySelectorAll(q); for (var i = 0; i < l.length; i++) if (visible(l[i])) return l[i]; return null; }
  function openSearch(url) {
    document.documentElement.classList.add('kw-search');
    setTimeout(function () {
      var box = firstVisible(SEARCH_IN), btn = box ? null : firstVisible(SEARCH_BTN);
      if (btn) btn.click();
      setTimeout(function () {
        box = box || firstVisible(SEARCH_IN);
        if (box) { focus(box); box.focus(); try { box.click(); } catch (x) { } }
        else location.href = location.origin + url;
      }, btn ? 500 : 0);
    }, 80);
  }
  // A short hint the first time a site opens: the menu, OK and hold OK.
  function hint() {
    try { if (sessionStorage.getItem('kwTvHint')) return; sessionStorage.setItem('kwTvHint', '1'); } catch (x) { }
    var h = document.createElement('div'); h.className = 'hint'; h.textContent = '◀ Menu   OK: Piliin   Hold OK: Bumalik';
    makeUi().appendChild(h);
    setTimeout(function () { h.classList.add('gone'); }, 4000);
    setTimeout(function () { if (h.parentNode) h.parentNode.removeChild(h); }, 5000);
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { setTimeout(hint, 800); }); else setTimeout(hint, 800);

  // Which site parts are hidden: Netflix's top bar except on its profile, sign-in and account pages;
  // both show it again on search pages.
  function siteClasses() {
    var h = document.documentElement, p = location.pathname;
    h.classList.toggle('kw-nf', NF);
    var hide = (NF && !/^\/(login|signup|loginhelp|profiles|manageprofiles|youraccount|account)/i.test(p) && !document.querySelector('.profiles-gate-container,.list-profiles,[data-uia*=""profile-gate"" i]'));
    h.classList.toggle('kw-hidehead', hide && !/search/i.test(p));
  }

  // Highlight something as soon as a screen or a pop-up appears, so the remote works right away.
  // Start from the page as it is: the first check must not mistake the start for a page change (it moved the highlight back).
  var lastScope = document, lastPath = location.pathname, stash = null;
  setInterval(function () {
    try {
      addCss(); siteClasses();
      if (location.pathname !== lastPath && !/search/i.test(location.pathname)) document.documentElement.classList.remove('kw-search');
      if (menuOpen || watching() || typing(document.activeElement) || Date.now() < nfBusy) return;
      var s = scope();
      var lost = !cur || !document.contains(cur) || !visible(cur) || (s !== document && !s.contains(cur));
      if (lost || s !== lastScope || location.pathname !== lastPath) {
        if (s !== lastScope && s !== document) stash = cur; // remember the title the pop-up was opened from
        var back2 = s === document && s !== lastScope && stash && document.contains(stash) && visible(stash) ? stash : null;
        if (back2) { focus(back2); stash = null; }
        else if (lost && s === lastScope && cur && lastRect && !document.contains(cur) && nearest(lastRect)) { focus(nearest(lastRect)); }   // the page rebuilt what had the highlight (Netflix's rows): the title now in its place
        else if (lost || s !== lastScope) { var p = preferred(); if (p) focus(p); }
        lastScope = s; lastPath = location.pathname;
      }
    } catch (x) { }
  }, 400);

  // OK: a short press (released within half a second) opens or plays; holding it goes back, once, while still held.
  var okAt = 0, okTimer = 0, okLong = false;
  function okDown(e) {
    e.preventDefault(); e.stopImmediatePropagation();
    if (e.repeat) return; // the key repeating while held
    clearTimeout(okTimer); okAt = Date.now(); okLong = false;
    okTimer = setTimeout(holdBack, 500);
  }
  function holdBack() { okLong = true; if (menuOpen) closeMenu(); back(); }
  function okShort() {
    if (menuOpen) { runItem(); return; }
    if (watching()) {
      // On Netflix: ""Are you still watching?"" is answered by OK; play/pause goes through Netflix's own player.
      if (netflixWatch() && window.__kwNetflix) { if (window.__kwNetflix.cont() === 'none') window.__kwNetflix.toggle(); return; }
      var v = theVideo(); if (v) { if (v.paused) v.play(); else v.pause(); } return;
    }
    var el = cur && document.contains(cur) ? cur : (document.activeElement !== document.body ? document.activeElement : null);
    if (!el) return;
    if (el.tagName === 'VIDEO') playFull(el); else { if (typing(el)) el.focus(); el.click(); }
  }
  window.addEventListener('keyup', function (e) {
    if (e.key !== 'Enter' || !okAt) return;
    e.preventDefault(); e.stopImmediatePropagation();
    clearTimeout(okTimer);
    var held = Date.now() - okAt; okAt = 0;
    if (!okLong) { if (held >= 500) holdBack(); else okShort(); }
  }, true);

  // The pointer hides while the remote's keys are used, and comes back when the mouse (or the phone's Mouse pad) moves.
  document.addEventListener('mousemove', function () { document.documentElement.classList.remove('kw-nocursor'); }, true);
  var edgeEl = null, edgeAt = 0;
  window.addEventListener('keydown', function (e) {
    if (e.key === 'F1') return;
    document.documentElement.classList.add('kw-nocursor');
    var isBack = e.key === 'Escape' || e.key === 'BrowserBack';
    // The side menu: ▲ ▼ move, ▶ or Back closes it, OK opens the item, hold OK goes back.
    if (menuOpen) {
      if (e.key === 'Enter') { okDown(e); return; }
      e.preventDefault(); e.stopImmediatePropagation();
      if (e.key === 'ArrowUp' || e.key === 'ArrowDown') moveMenu(e.key === 'ArrowDown' ? 1 : -1);
      else if (e.key === 'ArrowRight' || isBack || e.key === 'Backspace') closeMenu();
      return;
    }
    // KwartoTV's Netflix bar is open: every key goes to it (◀ ▶ choose, OK presses, Back hides it).
    if (netflixWatch() && window.__kwNfBar && window.__kwNfBar.isOpen()) {
      if (e.key === 'Enter' && e.repeat) { e.preventDefault(); e.stopImmediatePropagation(); return; }
      if (/^(Arrow(Up|Down|Left|Right)|Enter|Escape|BrowserBack|Backspace)$/.test(e.key)) { e.preventDefault(); e.stopImmediatePropagation(); window.__kwNfBar.key(e.key); }
      return;
    }
    // Netflix's controls shown: the highlight moves on them; Back hides them (and stays in the video).
    if (inControls()) {
      ctlUntil = Date.now() + 8000; wakeControls();
      if (isBack || e.key === 'Backspace') { e.preventDefault(); e.stopImmediatePropagation(); ctlUntil = 0; cur = null; try { document.activeElement && document.activeElement.blur(); } catch (x) { } return; }
    }
    // While a video plays: OK pauses/plays, hold OK or Back leaves, ◀ ▶ skip 10 s. On Netflix its own player keys also
    // work; ▲ ▼ show Netflix's controls (as on the Netflix TV app).
    if (watching()) {
      if (netflixWatch() && (e.key === 'ArrowUp' || e.key === 'ArrowDown')) {
        e.preventDefault(); e.stopImmediatePropagation();
        if (window.__kwNfBar) window.__kwNfBar.show(e.key === 'ArrowDown' ? 'down' : 'up'); else enterControls(e.key === 'ArrowDown' ? 'down' : 'up');
        return;
      }
      var v = theVideo();
      if (isBack || e.key === 'Backspace') { e.preventDefault(); e.stopPropagation(); back(); }
      else if (e.key === 'Enter') okDown(e);
      else if (e.key === ' ') { if (v) { e.preventDefault(); e.stopPropagation(); if (v.paused) v.play(); else v.pause(); } }
      else if (!netflixWatch() && v && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) {
        e.preventDefault(); e.stopImmediatePropagation();
        try { v.currentTime = Math.max(0, v.currentTime + (e.key === 'ArrowRight' ? 10 : -10)); } catch (x) { }
      }
      return;
    }
    var t = document.activeElement, dir = { ArrowUp: 'up', ArrowDown: 'down', ArrowLeft: 'left', ArrowRight: 'right' }[e.key];
    if (dir) {
      if (typing(t) && (dir === 'left' || dir === 'right')) return;
      e.preventDefault(); e.stopImmediatePropagation();
      if ((dir === 'left' || dir === 'right') && rowStep(dir)) { edgeEl = null; return; }
      var n = pick(dir);
      if (n) { focus(n); edgeEl = null; }
      else if (dir === 'left') {
        // nothing further left: page the row back if it can, otherwise (or when paging changed nothing) open the side menu
        if (edgeEl === cur && Date.now() - edgeAt > 900) { edgeEl = null; openMenu(); }
        else if (pageRow('left')) { if (edgeEl !== cur) { edgeEl = cur; edgeAt = Date.now(); } }
        else { edgeEl = null; openMenu(); }
      }
      else if (dir === 'right') pageRow(dir);
      else {
        // In a title's pop-up, Up at the top goes to its Play / Resume button; otherwise the pop-up (or page) scrolls.
        var sc = scope(), pb = NF && dir === 'up' && sc !== document ? playIn(sc) : null;
        if (pb && pb !== cur) focus(pb);
        else { var box = sc !== document ? scroller(sc) : null; var dy = (dir === 'down' ? 1 : -1) * window.innerHeight * 0.5;
          if (box) box.scrollBy({ top: dy, behavior: 'smooth' }); else window.scrollBy({ top: dy, behavior: 'smooth' }); }
      }
    } else if (e.key === 'Enter') {
      if (typing(t)) return; // in a text box OK belongs to the box (it sends the search)
      okDown(e);
    } else if (isBack || (e.key === 'Backspace' && !typing(t))) {
      e.preventDefault(); e.stopImmediatePropagation(); back();
    }
  }, true);
  // a real mouse click moves the highlight too (and a click on the page closes the side menu)
  document.addEventListener('pointerdown', function (e) {
    if (e.target === ui) return;
    closeMenu();
    var el = e.target.closest && e.target.closest(SEL); if (el) { cur = el; draw(); }
  }, true);
  addCss();
})();";
}
