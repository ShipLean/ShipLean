// shiplean-frame: annotate
// SHIP-2551 review frame, in-page annotation (C2, C3): picking, pins and part tracking. Adapted from the artifact SDK of lavish-axi 0.1.100
// (MIT, Copyright (c) 2026 Kun Chen): the selector builder, the control bypass, the text-range selection and the shadow-root overlay.
// Left out on purpose: the layout audit, the load token, attachments, Mermaid and table helpers, revisions and window.lavish.
// Uses only `sl` from bridge.js. There is no comment box here: ShipLean draws the card outside the frame.
(function () {
  const LIMITS = { selector: 1000, name: 200, quote: 500, snippet: 2000 };
  // Links stay controls (a[href] is not Lavish's rule, ShipLean's: a plain click on a link follows it). The native and ARIA widget list is Lavish's. A data-lavish-question form is not a control: its controls are, the rest of it (an option card's heading or image) can be picked.
  const CONTROLS = "[data-sl-annotate],a[href],[data-lavish-action]";
  const ACCENT = '#2f5bd8';

  let picking = true;
  let ignoreNextClick = false;
  let picked = null; // { el, range|null }
  let hovered = null;
  let pinList = [];
  let tracked = null; // { key, anchor }
  let pinData = []; // the pins the panel last sent: { id, n, on, anchor }
  let lastReport = '';
  let lastSelection = '';

  // ---- text helpers -------------------------------------------------------------------------------------------------------------------

  function cut(text, limit) {
    if (text.length <= limit) {
      return text;
    }
    const last = text.charCodeAt(limit - 1);
    return text.slice(0, last >= 0xd800 && last <= 0xdbff ? limit - 1 : limit);
  }

  function squash(text) {
    return String(text || '').trim().replace(/\s+/g, ' ');
  }

  // ---- shadow root: everything this script draws lives here, outside the page's own DOM tree ----------------------------------------------

  let shadow = null;
  let layer = null;
  let pinLayer = null;
  const pinEls = new Map(); // pin id -> its button, kept across redraws so a press that spans one still clicks
  let pinSig = '';

  function ensureShadow() {
    if (shadow) {
      return shadow;
    }
    const host = document.createElement('div');
    host.setAttribute('data-sl-annotate', '');
    host.style.cssText = 'all:initial;position:fixed;top:0;left:0;width:0;height:0;z-index:2147483647;';
    shadow = host.attachShadow({ mode: 'closed' });
    const style = document.createElement('style');
    style.textContent =
      '.box{position:fixed;box-sizing:border-box;pointer-events:none;border-radius:3px}' +
      '.hover{outline:2px solid rgba(47,91,216,.45);outline-offset:1px}' +
      '.pick{outline:3px solid ' + ACCENT + ';outline-offset:2px;background:rgba(47,91,216,.08)}' +
      '.text{background:rgba(47,91,216,.28);border-bottom:2px solid ' + ACCENT + '}' +
      '.pin{position:fixed;box-sizing:border-box;width:26px;height:26px;margin:-13px 0 0 -13px;border-radius:50%;background:' + ACCENT + ';color:#fff;' +
      'border:2px solid #fff;box-shadow:0 1px 4px rgba(0,0,0,.35);font:600 12px/22px system-ui,sans-serif;text-align:center;cursor:pointer;' +
      'pointer-events:auto;padding:0}' +
      '.pin.on{box-shadow:0 0 0 3px rgba(47,91,216,.45),0 1px 4px rgba(0,0,0,.35);transform:scale(1.15)}';
    layer = document.createElement('div');
    pinLayer = document.createElement('div');
    shadow.appendChild(style);
    shadow.appendChild(layer);
    shadow.appendChild(pinLayer);
    document.documentElement.appendChild(host);
    return shadow;
  }

  function box(cls, rect) {
    const el = document.createElement('div');
    el.className = 'box ' + cls;
    el.style.left = rect.left + 'px';
    el.style.top = rect.top + 'px';
    el.style.width = rect.width + 'px';
    el.style.height = rect.height + 'px';
    return el;
  }

  // ---- anchors ------------------------------------------------------------------------------------------------------------------------

  function selectsOnly(parts) {
    try {
      return document.querySelectorAll(parts.join(' > ')).length === 1;
    } catch (e) {
      return true;
    }
  }

  // Lavish's selector builder: id when it is unique, else tag and nth-of-type up the tree until the selector is unique.
  function selectorOf(el) {
    if (!el || !el.tagName) {
      return '';
    }
    const parts = [];
    let node = el;
    while (node && node.nodeType === 1 && (parts.length < 5 || !selectsOnly(parts))) {
      let part = node.localName || node.tagName.toLowerCase();
      if (node.id) {
        const idPart = part + '#' + CSS.escape(node.id);
        if (selectsOnly([idPart].concat(parts))) {
          parts.unshift(idPart);
          break;
        }
        part = idPart;
      }
      const parentEl = node.parentElement;
      if (parentEl) {
        const same = Array.prototype.filter.call(parentEl.children, function (x) {
          return x.tagName === node.tagName;
        });
        if (same.length > 1) {
          part += ':nth-of-type(' + (same.indexOf(node) + 1) + ')';
        }
      }
      parts.unshift(part);
      node = parentEl;
    }
    return parts.join(' > ');
  }

  // The part's own data-name or id, else the nearest ancestor's.
  function nameOf(el) {
    for (let node = el; node && node.nodeType === 1; node = node.parentElement) {
      const name = node.getAttribute('data-name') || node.id || '';
      if (name) {
        return cut(name, LIMITS.name);
      }
    }
    return null;
  }

  function anchorOfElement(el) {
    return {
      selector: cut(selectorOf(el), LIMITS.selector),
      name: nameOf(el),
      textStart: null,
      textEnd: null,
      quote: cut(squash(el.textContent), LIMITS.quote),
      snippet: cut(el.outerHTML || '', LIMITS.snippet),
    };
  }

  const NOT_RENDERED = 'script,style,template,noscript';

  // The text nodes of el that are rendered: not inside script, style, template or noscript.
  function renderedTextNodes(el) {
    const walker = document.createTreeWalker(el, NodeFilter.SHOW_TEXT, {
      acceptNode: function (n) {
        return n.parentElement && n.parentElement.closest(NOT_RENDERED) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT;
      },
    });
    const nodes = [];
    let n = walker.nextNode();
    while (n) {
      nodes.push(n);
      n = walker.nextNode();
    }
    return nodes;
  }

  function renderedText(el) {
    return renderedTextNodes(el).map(function (n) { return n.nodeValue; }).join('');
  }

  function offsetWithin(root, node, offset) {
    const point = document.createRange();
    point.setStart(node, offset);
    point.collapse(true);
    let pos = 0;
    const nodes = renderedTextNodes(root);
    for (let i = 0; i < nodes.length; i++) {
      const t = nodes[i];
      if (t === node) {
        return pos + offset;
      }
      if (point.comparePoint(t, t.nodeValue.length) >= 0) {
        break;
      }
      pos += t.nodeValue.length;
    }
    return pos;
  }

  function anchorOfRange(ancestor, range, text) {
    const start = offsetWithin(ancestor, range.startContainer, range.startOffset);
    const end = offsetWithin(ancestor, range.endContainer, range.endOffset);
    return {
      selector: cut(selectorOf(ancestor), LIMITS.selector),
      name: nameOf(ancestor),
      textStart: Math.min(start, end),
      textEnd: Math.max(start, end),
      quote: cut(text, LIMITS.quote),
      snippet: cut(ancestor.outerHTML || '', LIMITS.snippet),
    };
  }

  function rangeFor(el, start, end) {
    const nodes = renderedTextNodes(el);
    const range = document.createRange();
    let pos = 0;
    let started = false;
    for (let i = 0; i < nodes.length; i++) {
      const node = nodes[i];
      const len = node.nodeValue.length;
      if (!started && start <= pos + len) {
        range.setStart(node, start - pos);
        started = true;
      }
      if (started && end <= pos + len) {
        range.setEnd(node, end - pos);
        return range;
      }
      pos += len;
    }
    return null;
  }

  // The place the quote (whitespace-tolerant) occurs in the element's rendered text nearest `near`, as a range, or null.
  function findQuote(el, quote, near) {
    const words = quote.split(' ').filter(Boolean);
    if (!words.length) {
      return null;
    }
    const pattern = new RegExp(words.map(function (w) { return w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }).join('\\s+'), 'g');
    const text = renderedText(el);
    let best = null;
    let match = pattern.exec(text);
    while (match) {
      if (!best || Math.abs(match.index - near) < Math.abs(best.index - near)) {
        best = match;
      }
      match = pattern.exec(text);
    }
    return best ? rangeFor(el, best.index, best.index + best[0].length) : null;
  }

  // The part an anchor names in this version, or null. A text anchor is found when its quote is still at its offsets or anywhere in the
  // element's text; an element anchor is found when its selector still matches.
  function resolve(anchor) {
    let el = null;
    try {
      el = anchor.selector ? document.querySelector(anchor.selector) : null;
    } catch (e) {
      el = null;
    }
    if (!el) {
      return null;
    }
    if (anchor.textStart !== null && anchor.textEnd !== null) {
      const range = rangeFor(el, anchor.textStart, anchor.textEnd);
      if (range && (!anchor.quote || squash(range.toString()).indexOf(anchor.quote) >= 0)) {
        return { el: el, range: range };
      }
      const moved = anchor.quote ? findQuote(el, anchor.quote, anchor.textStart) : null;
      return moved ? { el: el, range: moved } : null;
    }
    return { el: el, range: null };
  }

  function rectOf(part) {
    const r = (part.range || part.el).getBoundingClientRect();
    return { x: r.left, y: r.top, w: r.width, h: r.height };
  }

  // ---- drawing ------------------------------------------------------------------------------------------------------------------------

  function draw() {
    ensureShadow();
    layer.textContent = '';
    syncPins();
    if (hovered && (!picked || picked.el !== hovered)) {
      layer.appendChild(box('hover', hovered.getBoundingClientRect()));
    }
    if (picked) {
      if (picked.range) {
        Array.prototype.forEach.call(picked.range.getClientRects(), function (r) {
          if (r.width > 0 && r.height > 0) {
            layer.appendChild(box('text', r));
          }
        });
      } else {
        layer.appendChild(box('pick', picked.el.getBoundingClientRect()));
      }
    }
  }

  // Updates the pin buttons in place, keyed by comment id: new ones are made, moved ones repositioned, gone ones removed. A button that
  // still exists is never recreated, so a press that spans a redraw still ends in a click.
  function syncPins() {
    const live = new Set();
    pinList.forEach(function (pin) {
      const part = pin.part;
      const r = (part.range || part.el).getBoundingClientRect();
      if (!r.width && !r.height) {
        return;
      }
      live.add(pin.id);
      let el = pinEls.get(pin.id);
      if (!el) {
        el = document.createElement('button');
        el.type = 'button';
        el.addEventListener('click', function (event) {
          if (!event.isTrusted) {
            return;
          }
          event.preventDefault();
          event.stopPropagation();
          sl.send('pin', { id: pin.id });
        });
        pinEls.set(pin.id, el);
        pinLayer.appendChild(el);
      }
      const cls = pin.on ? 'pin on' : 'pin';
      if (el.className !== cls) {
        el.className = cls;
      }
      const label = String(pin.n);
      if (el.textContent !== label) {
        el.textContent = label;
      }
      const left = r.right + 'px';
      const top = r.top + 'px';
      if (el.style.left !== left) {
        el.style.left = left;
      }
      if (el.style.top !== top) {
        el.style.top = top;
      }
    });
    pinEls.forEach(function (el, id) {
      if (!live.has(id)) {
        el.remove();
        pinEls.delete(id);
      }
    });
  }

  // What a redraw of the pins would change: id, number, state and box of every resolved part.
  function pinSignature() {
    return JSON.stringify(
      pinList.map(function (pin) {
        const r = (pin.part.range || pin.part.el).getBoundingClientRect();
        return [pin.id, pin.n, pin.on, r.right, r.top, r.width, r.height];
      }),
    );
  }

  // ---- reporting, throttled -----------------------------------------------------------------------------------------------------------

  let frame = 0;
  let lastScrollSent = 0;
  let scrollTimer = 0;

  function reportRect() {
    if (!tracked) {
      return;
    }
    const part = resolve(tracked.anchor);
    sl.send('rect', { key: tracked.key, rect: part ? rectOf(part) : null, vh: window.innerHeight });
  }

  function onLayout() {
    if (frame) {
      return;
    }
    frame = requestAnimationFrame(function () {
      frame = 0;
      if (shadow && (picked || hovered || pinList.length)) {
        draw();
      }
      reportRect();
    });
  }

  function onScroll() {
    onLayout();
    const now = Date.now();
    const wait = 100 - (now - lastScrollSent);
    const send = function () {
      scrollTimer = 0;
      lastScrollSent = Date.now();
      sl.send('scroll', { y: window.scrollY });
    };
    if (wait <= 0) {
      send();
    } else if (!scrollTimer) {
      scrollTimer = setTimeout(send, wait);
    }
  }

  window.addEventListener('scroll', onScroll, true);
  window.addEventListener('resize', onLayout);
  if (typeof ResizeObserver === 'function') {
    new ResizeObserver(onLayout).observe(document.documentElement);
  }

  // ---- picking ------------------------------------------------------------------------------------------------------------------------

  // Lavish's isNativeInteractiveControl: native controls, and ARIA widgets unless the target is a link inside the widget.
  function isNativeInteractiveControl(el) {
    if (!el || !el.closest) {
      return false;
    }
    if (el.closest("button,input,select,textarea,option,optgroup,label,summary,[contenteditable]:not([contenteditable='false'])")) {
      return true;
    }
    const widget = el.closest(
      "[role='button'],[role='checkbox'],[role='combobox'],[role='menuitem'],[role='menuitemcheckbox'],[role='menuitemradio'],[role='option'],[role='radio'],[role='switch'],[role='tab'],[role='treeitem']",
    );
    if (!widget) {
      return false;
    }
    const link = el.closest('a[href]');
    return !(link && widget.contains(link));
  }

  function isControl(el) {
    return !!(el && el.closest && (el.closest(CONTROLS) || isNativeInteractiveControl(el)));
  }

  function elementOf(node) {
    if (!node) {
      return document.body;
    }
    return node.nodeType === 1 ? node : node.parentElement || document.body;
  }

  function pickElement(target) {
    let el = target;
    if (el.closest && el.ownerSVGElement) {
      // Inside an SVG: the closest node with an id or data-name, else the whole <svg>.
      const svg = el.ownerSVGElement;
      let node = el;
      while (node && node !== svg && !(node.id || node.getAttribute('data-name'))) {
        node = node.parentElement;
      }
      el = node && node !== svg ? node : svg;
    }
    if (el === document.documentElement || el === document.body) {
      return;
    }
    picked = { el: el, range: null };
    lastSelection = '';
    draw();
    sl.send('picked', { anchor: anchorOfElement(el), rect: rectOf(picked) });
  }

  // A triple click selects up to the start of the next block, which would make the whole page the common ancestor: pull both ends in to the
  // first and last text the range really covers.
  function trimmed(range) {
    const walker = document.createTreeWalker(range.commonAncestorContainer, NodeFilter.SHOW_TEXT);
    const out = range.cloneRange();
    let first = null;
    let last = null;
    let node = range.commonAncestorContainer.nodeType === 3 ? range.commonAncestorContainer : walker.nextNode();
    while (node) {
      if (range.intersectsNode(node)) {
        const from = node === range.startContainer ? range.startOffset : 0;
        const to = node === range.endContainer ? range.endOffset : node.nodeValue.length;
        if (to > from && node.nodeValue.slice(from, to).trim()) {
          first = first || { node: node, offset: from };
          last = { node: node, offset: to };
        }
      }
      node = walker.nextNode();
    }
    if (first && last) {
      out.setStart(first.node, first.offset);
      out.setEnd(last.node, last.offset);
    }
    return out;
  }

  function pickSelection() {
    const selection = document.getSelection();
    if (!selection || selection.rangeCount === 0) {
      return false;
    }
    const range = trimmed(selection.getRangeAt(0));
    const text = squash(range.toString());
    if (range.collapsed || !text) {
      return false;
    }
    const ancestor = elementOf(range.commonAncestorContainer);
    if (isControl(ancestor)) {
      return false;
    }
    picked = { el: ancestor, range: range.cloneRange() };
    const anchor = anchorOfRange(ancestor, picked.range, text);
    const key = JSON.stringify(anchor);
    if (key === lastSelection) {
      return true; // the same selection again (a click inside it): not a new pick
    }
    lastSelection = key;
    draw();
    sl.send('picked', { anchor: anchor, rect: rectOf(picked) });
    return true;
  }

  document.addEventListener(
    'mouseover',
    function (event) {
      if (!picking || !event.isTrusted || isControl(event.target)) {
        return;
      }
      hovered = event.target === document.documentElement || event.target === document.body ? null : event.target;
      draw();
    },
    true,
  );
  document.addEventListener(
    'mouseout',
    function () {
      if (hovered) {
        hovered = null;
        draw();
      }
    },
    true,
  );
  document.addEventListener(
    'mousedown',
    function () {
      ignoreNextClick = false;
    },
    true,
  );
  document.addEventListener(
    'mouseup',
    function (event) {
      if (!picking || !event.isTrusted || isControl(event.target)) {
        return;
      }
      if (pickSelection()) {
        ignoreNextClick = true;
      }
    },
    true,
  );
  document.addEventListener(
    'click',
    function (event) {
      if (!picking || !event.isTrusted || isControl(event.target)) {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
      if (ignoreNextClick) {
        ignoreNextClick = false;
        return;
      }
      pickElement(event.target);
    },
    true,
  );

  // ---- messages from the panel --------------------------------------------------------------------------------------------------------

  sl.on('mode', function (data) {
    picking = !!data.on;
    if (!picking) {
      hovered = null;
      picked = null;
      lastSelection = '';
      draw();
    }
  });

  sl.on('clear', function () {
    picked = null;
    lastSelection = '';
    draw();
  });

  // Resolves the current pin set against the document as it is now: fills pinList and returns the found and missing ids.
  function resolvePins() {
    const found = [];
    const missing = [];
    pinList = [];
    pinData.forEach(function (pin) {
      const part = pin.anchor ? resolve(pin.anchor) : null;
      if (part) {
        found.push(pin.id);
        pinList.push({ id: pin.id, n: pin.n, on: !!pin.on, part: part });
      } else {
        missing.push(pin.id);
      }
    });
    return { found: found, missing: missing };
  }

  sl.on('pins', function (data) {
    pinData = Array.isArray(data.pins) ? data.pins : [];
    const report = resolvePins();
    lastReport = JSON.stringify(report);
    pinSig = pinSignature();
    draw();
    sl.send('pins', report);
  });

  // A page that redraws itself (innerHTML) detaches the parts the pins held: watch the document, throttled, and report when the set changes.
  let watchTimer = 0;
  function onMutation() {
    if (watchTimer || !pinData.length) {
      return;
    }
    watchTimer = setTimeout(function () {
      watchTimer = 0;
      const report = resolvePins();
      const sig = pinSignature();
      if (sig !== pinSig) {
        pinSig = sig;
        draw();
      }
      const json = JSON.stringify(report);
      if (json !== lastReport) {
        lastReport = json;
        sl.send('pins', report);
      }
    }, 200);
  }
  new MutationObserver(onMutation).observe(document.documentElement, { childList: true, subtree: true, characterData: true, attributes: true });

  sl.on('track', function (data) {
    tracked = data.key === null || data.key === undefined ? null : { key: data.key, anchor: data.anchor };
    reportRect();
  });

  sl.on('goto', function (data) {
    if (data.anchor) {
      const part = resolve(data.anchor);
      if (part) {
        elementOf(part.range ? part.range.startContainer : part.el).scrollIntoView({ block: 'center' });
      }
    } else if (typeof data.y === 'number') {
      window.scrollTo(0, data.y);
    }
  });
})();
