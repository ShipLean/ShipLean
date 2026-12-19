// shiplean-frame: bridge
// SHIP-2551 review frame bridge (C2, C3). Plain ES2019, no imports. The only way the in-frame scripts talk to ShipLean's panel.
// `sl.send` posts C2's envelope to the parent; `sl.on` registers a handler for a message from the parent. Nothing else leaves the page.
const sl = (function () {
  const handlers = Object.create(null);

  window.addEventListener('message', function (event) {
    const data = event.data;
    if (event.source !== parent || !data || typeof data !== 'object' || data.sl !== 1 || typeof data.type !== 'string') {
      return;
    }
    const list = handlers[data.type];
    if (!list) {
      return;
    }
    list.slice().forEach(function (handler) {
      handler(data);
    });
  });

  return {
    send: function (type, fields) {
      parent.postMessage(Object.assign({}, fields, { sl: 1, type: type }), '*');
    },
    on: function (type, handler) {
      if (!handlers[type]) {
        handlers[type] = [];
      }
      handlers[type].push(handler);
    },
  };
})();

// The script is the last thing in the page, so the later files have registered their handlers by the time this message goes out.
if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', function () {
    sl.send('ready', {});
  });
} else {
  sl.send('ready', {});
}
