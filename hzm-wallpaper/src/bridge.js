(function () {
  'use strict';
  if (window.__hzmHost) return;

  // The host keeps the original page untouched. This small bridge only adds:
  //  1) a floating "back to wallpaper" pill while the room is in interactive mode;
  //  2) a feed for mouse events while the page sits behind the desktop icons.
  var host = window.__hzmHost = {
    mode: 'wallpaper',
    synthetic: false,
    toastTimer: 0,
    lastNameHint: 0
  };

  // Pointer capture cannot succeed for events synthesized from the host.
  // Real interactive-mode events keep the browser's native capture behaviour.
  try {
    var proto = Element.prototype;
    var originalSet = proto.setPointerCapture;
    var originalRelease = proto.releasePointerCapture;
    proto.setPointerCapture = function (id) {
      if (host.mode === 'wallpaper') return;
      try { return originalSet.apply(this, arguments); } catch (e) { }
    };
    proto.releasePointerCapture = function (id) {
      if (host.mode === 'wallpaper') return;
      try { return originalRelease.apply(this, arguments); } catch (e) { }
    };
  } catch (e) { }

  function makeToast() {
    var el = document.getElementById('hzm-host-toast');
    if (el) return el;
    if (!document.body) return null;
    el = document.createElement('div');
    el.id = 'hzm-host-toast';
    el.style.cssText = [
      'position:fixed', 'left:50%', 'top:16px', 'transform:translateX(-50%)',
      'z-index:2147483646', 'max-width:min(86vw,560px)', 'box-sizing:border-box',
      'padding:8px 16px', 'border:1px solid rgba(124,91,54,.32)', 'border-radius:999px',
      'background:rgba(255,249,232,.94)', 'color:#624e3e', 'font:600 13px/1.45 system-ui,"Microsoft YaHei",sans-serif',
      'text-align:center', 'box-shadow:0 5px 18px rgba(70,48,28,.18)',
      'pointer-events:none', 'user-select:none', 'opacity:0', 'transition:opacity .28s ease',
      'display:none', 'white-space:normal'
    ].join(';');
    document.body.appendChild(el);
    return el;
  }

  function toast(text, ms) {
    var el = makeToast();
    if (!el) return;
    el.textContent = text;
    el.style.display = 'block';
    // Force a style flush so the opacity transition runs every time.
    void el.offsetWidth;
    el.style.opacity = '1';
    clearTimeout(host.toastTimer);
    host.toastTimer = setTimeout(function () {
      el.style.opacity = '0';
      setTimeout(function () { if (el.style.opacity === '0') el.style.display = 'none'; }, 320);
    }, ms || 3600);
  }
  host.toast = toast;

  function makePill() {
    var pill = document.getElementById('hzm-host-pill');
    if (pill) return pill;
    if (!document.body) return null;
    pill = document.createElement('div');
    pill.id = 'hzm-host-pill';
    pill.style.cssText = [
      'position:fixed', 'top:12px', 'right:14px', 'z-index:2147483647',
      'display:none', 'align-items:center', 'gap:6px', 'box-sizing:border-box',
      'padding:5px 6px 5px 12px', 'border:1px solid rgba(124,91,54,.32)', 'border-radius:999px',
      'background:rgba(255,249,232,.93)', 'color:#6b533f',
      'font:600 12px/1.3 system-ui,"Microsoft YaHei",sans-serif',
      'box-shadow:0 4px 14px rgba(70,48,28,.18)', 'backdrop-filter:blur(6px)',
      'user-select:none', 'touch-action:manipulation'
    ].join(';');
    var label = document.createElement('span');
    label.textContent = '小冻 · 完整互动';
    label.style.cssText = 'white-space:nowrap;pointer-events:none';
    var button = document.createElement('button');
    button.type = 'button';
    button.textContent = '回到互动壁纸';
    button.title = '回到互动壁纸（Ctrl+Alt+D）';
    button.style.cssText = [
      'cursor:pointer', 'border:1px solid #d8b78f', 'border-radius:999px',
      'background:#fffaf0', 'color:#7a5433', 'font:700 12px/1.2 system-ui,"Microsoft YaHei",sans-serif',
      'padding:5px 10px', 'white-space:nowrap', 'outline:none'
    ].join(';');
    button.addEventListener('click', function (ev) {
      ev.preventDefault();
      ev.stopPropagation();
      post({ type: 'host-action', action: 'wallpaper' });
    });
    pill.appendChild(label);
    pill.appendChild(button);
    document.body.appendChild(pill);
    return pill;
  }

  function updatePill() {
    var pill = makePill();
    if (pill) pill.style.display = host.mode === 'interactive' ? 'flex' : 'none';
  }

  function post(msg) {
    try { if (window.chrome && chrome.webview) chrome.webview.postMessage(msg); } catch (e) { }
  }

  function fire(target, Type, name, init) {
    try { target.dispatchEvent(new Type(name, init)); } catch (e) { }
  }

  function syntheticMouse(m) {
    if (host.mode !== 'wallpaper') return;
    // Naming needs a real keyboard and therefore interactive mode.
    var nameEl = document.getElementById('name');
    if (nameEl && !nameEl.hidden) {
      if (m.kind === 'down' && Date.now() - host.lastNameHint > 2500) {
        host.lastNameHint = Date.now();
        toast('先按 Ctrl+Alt+D 进入完整互动模式，给小冻起个名字吧', 3200);
      }
      return;
    }
    var dpr = window.devicePixelRatio || 1;
    var x = m.x / dpr, y = m.y / dpr;
    var target = document.elementFromPoint(x, y) || document.body || document.documentElement;
    if (!target) return;
    var base = {
      clientX: x, clientY: y,
      screenX: (window.screenX || 0) + x, screenY: (window.screenY || 0) + y,
      bubbles: true, cancelable: true, composed: true, view: window,
      buttons: m.buttons | 0, button: m.button | 0
    };
    var ptr = {
      clientX: x, clientY: y,
      screenX: (window.screenX || 0) + x, screenY: (window.screenY || 0) + y,
      bubbles: true, cancelable: true, composed: true, view: window,
      buttons: m.buttons | 0, button: m.button | 0,
      pointerId: 1, pointerType: 'mouse', isPrimary: true, width: 1, height: 1,
      pressure: (m.buttons ? 0.5 : 0)
    };
    host.synthetic = true;
    try {
      if (m.kind === 'move') {
        fire(target, PointerEvent, 'pointermove', ptr);
        fire(target, MouseEvent, 'mousemove', base);
      } else if (m.kind === 'down') {
        fire(target, PointerEvent, 'pointerdown', ptr);
        fire(target, MouseEvent, 'mousedown', base);
      } else if (m.kind === 'up') {
        fire(target, PointerEvent, 'pointerup', ptr);
        fire(target, MouseEvent, 'mouseup', base);
        if (m.button === 0) fire(target, MouseEvent, 'click', base);
        else if (m.button === 2) fire(target, MouseEvent, 'contextmenu', base);
      } else if (m.kind === 'leave') {
        fire(target, PointerEvent, 'pointerleave', ptr);
        fire(target, MouseEvent, 'mouseleave', base);
      }
    } finally {
      host.synthetic = false;
    }
  }
  // Exposed for diagnostics and automated checks; the host-side feed uses the
  // same message path (chrome.webview.postMessage from the native host).
  host.mouse = syntheticMouse;

  function onHostMessage(ev) {
    var m = ev.data;
    if (!m || typeof m !== 'object') return;
    if (m.type === 'host-mode') {
      host.mode = m.mode === 'interactive' ? 'interactive' : 'wallpaper';
      updatePill();
      if (host.mode === 'wallpaper') {
        // Name inputs cannot be typed into from the wallpaper layer.
        var active = document.activeElement;
        if (active && active.blur) { try { active.blur(); } catch (e) { } }
      }
      if (m.toast) toast(m.toast, m.ms || 3600);
      return;
    }
    if (m.type === 'host-toast') { toast(m.text, m.ms || 3600); return; }
    if (m.type === 'mouse') { syntheticMouse(m); return; }
  }

  if (window.chrome && chrome.webview) {
    chrome.webview.addEventListener('message', onHostMessage);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', updatePill, { once: true });
  } else {
    updatePill();
  }
})();
