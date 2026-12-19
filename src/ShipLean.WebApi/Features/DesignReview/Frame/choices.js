// shiplean-frame: choices
// SHIP-2551 choice forms (C2, D9, D20). Adapted from the API of lavish-axi 0.1.100 (MIT, (c) 2026 Kun Chen; docs/third-party-notices.md).
// A submit of a `form[data-lavish-question]`, or a call to `window.lavish.queuePrompt`, sends one `choice` to the panel. Picking an option sends
// nothing, and nothing here records an answer: the person confirms it in ShipLean's panel. Uses only `sl` from bridge.js.
(function () {
  const LIMITS = { value: 10000, label: 200, q: 200 };
  // C2: the panel drops a message whose JSON is over 16 KB of UTF-8, so the value is cut further until the whole message fits.
  const MAX_BYTES = 16000;
  const QUESTION = '[data-lavish-question]';
  const encoder = new TextEncoder();

  function cut(text, limit) {
    const out = String(text);
    if (out.length <= limit) {
      return out;
    }
    const last = out.charCodeAt(limit - 1);
    return out.slice(0, last >= 0xd800 && last <= 0xdbff ? limit - 1 : limit);
  }

  function bytesOf(message) {
    return encoder.encode(JSON.stringify(message)).length;
  }

  function sendChoice(q, value, label) {
    const message = {
      sl: 1,
      type: 'choice',
      q: q === null || q === undefined || String(q) === '' ? null : cut(q, LIMITS.q),
      value: cut(value, LIMITS.value),
      label: cut(label, LIMITS.label),
    };
    while (message.value.length > 0 && bytesOf(message) > MAX_BYTES) {
      message.value = cut(message.value, Math.min(message.value.length - 1, Math.floor(message.value.length * 0.9)));
    }
    sl.send('choice', { q: message.q, value: message.value, label: message.label });
  }

  // One user action is one task. A counter that moves on one task after it was first read tells the two apart: a choice queued in the same
  // task as a submit (the page's own onclick, or its listener on document or window) is the one choice for that action.
  let turn = 0;
  let turnPending = false;
  let queuedTurn = -1;

  function currentTurn() {
    if (!turnPending) {
      turnPending = true;
      setTimeout(function () {
        turn += 1;
        turnPending = false;
      }, 0);
    }
    return turn;
  }

  // Which question a call is for: Lavish's data.question, else the element's (options.element) own or enclosing [data-lavish-question], else queueKey.
  function questionOf(o, data) {
    if (typeof data.question === 'string' && data.question !== '') {
      return data.question;
    }
    if (o.element && typeof o.element.closest === 'function') {
      const holder = o.element.closest(QUESTION);
      if (holder) {
        return holder.getAttribute('data-lavish-question');
      }
    }
    return typeof o.queueKey === 'string' && o.queueKey !== '' ? o.queueKey : null;
  }

  window.lavish = {
    queuePrompt: function (prompt, options) {
      const o = options || {};
      const data = o.data || {};
      const text = prompt === undefined || prompt === null ? '' : String(prompt);
      const value = data.answer === undefined || data.answer === null ? text : String(data.answer);
      const label = typeof o.text === 'string' && o.text !== '' ? o.text : text;
      queuedTurn = currentTurn();
      sendChoice(questionOf(o, data), value, label);
    },
    // Lavish pages call it after queuePrompt; nothing is held back here, so there is nothing to send.
    sendQueuedPrompts: function () {},
  };

  function labelOf(input) {
    const box = input.closest('label') || (input.labels && input.labels[0]);
    return ((box && box.textContent) || input.value || '').trim();
  }

  function picked(form) {
    const checked = form.querySelector('input:checked');
    if (checked) {
      return { value: checked.value, label: labelOf(checked) };
    }
    const select = form.querySelector('select');
    if (select && select.value) {
      return { value: select.value, label: (select.selectedOptions[0] && select.selectedOptions[0].textContent.trim()) || select.value };
    }
    const field = form.querySelector('input[type=text], input:not([type]), textarea');
    if (field && field.value.trim() !== '') {
      return { value: field.value.trim(), label: field.value.trim() };
    }
    return null;
  }

  // The form never posts: form-action 'none' blocks it, and this stops the attempt. The derived choice waits one task so a page handler
  // anywhere on the path (document or window, capture or bubble) that calls queuePrompt counts as the send.
  document.addEventListener('submit', function (event) {
    const target = event.target;
    const holder = target && typeof target.closest === 'function' ? target.closest(QUESTION) : null;
    if (!holder) {
      return;
    }
    event.preventDefault();
    const started = currentTurn();
    setTimeout(function () {
      if (queuedTurn === started) {
        return;
      }
      const choice = picked(holder);
      if (choice) {
        sendChoice(holder.getAttribute('data-lavish-question'), choice.value, choice.label);
      }
    }, 0);
  });

  // Colours from the mock-up: the picked option outlined in the accent, the receipt in the accent until it is settled, then green.
  const style = document.createElement('style');
  style.textContent =
    ':root{--lavish-accent:#c8401e;--lavish-ok:#1c7a4d}' +
    ':root[data-theme=dark]{--lavish-accent:#f0643f;--lavish-ok:#6fcf9b}' +
    '[data-lavish-option]{outline:2px solid var(--lavish-accent);outline-offset:2px;border-radius:10px}' +
    '[data-lavish-state=done] [data-lavish-option]{outline-color:var(--lavish-ok)}' +
    '[data-lavish-state=picked] [data-lavish-receipt]{color:var(--lavish-accent)}' +
    '[data-lavish-state=done] [data-lavish-receipt]{color:var(--lavish-ok)}' +
    '[data-lavish-receipt]{font-weight:600}' +
    'p[data-lavish-receipt=own]{margin:0;font-size:13px}';
  document.head.appendChild(style);

  // The receipt is the page's own [role=status] when it has one (its first text is put back on clear), else a margin-less <p> made only when
  // there is text to show and removed on clear.
  const firstText = new WeakMap();

  function showReceipt(form, text) {
    let status = form.querySelector('[role=status]');
    if (!status) {
      status = document.createElement('p');
      status.setAttribute('role', 'status');
      status.setAttribute('data-lavish-receipt', 'own');
      form.appendChild(status);
    } else if (!status.hasAttribute('data-lavish-receipt')) {
      firstText.set(status, status.textContent);
      status.setAttribute('data-lavish-receipt', 'page');
    }
    status.textContent = text;
  }

  function clearReceipt(form) {
    const status = form.querySelector('[data-lavish-receipt]');
    if (!status) {
      return;
    }
    if (status.getAttribute('data-lavish-receipt') === 'own') {
      status.remove();
      return;
    }
    status.textContent = firstText.get(status) || '';
    status.removeAttribute('data-lavish-receipt');
  }

  // The option card of a radio: the widest ancestor inside the form that holds no other radio of the same group.
  function optionOf(form, input) {
    let card = input.closest('label') || input;
    while (card.parentElement && card.parentElement !== form && card.parentElement.querySelectorAll('input[type=radio]').length === 1) {
      card = card.parentElement;
    }
    return card;
  }

  const applied = new WeakMap();

  // answers: { "<question>": { value, label, done } }. Picked waits for the person's confirmation; done is settled and can't be changed here.
  sl.on('answers', function (message) {
    const answers = message.answers && typeof message.answers === 'object' ? message.answers : {};
    document.querySelectorAll(QUESTION).forEach(function (form) {
      const key = form.getAttribute('data-lavish-question');
      const answer = Object.prototype.hasOwnProperty.call(answers, key) ? answers[key] : null;
      const done = !!(answer && answer.done);
      const radios = form.querySelectorAll('input[type=radio]');
      const signature = answer ? (done ? 'done:' : 'picked:') + answer.value : '';
      const changed = applied.get(form) !== signature;
      applied.set(form, signature);
      form.querySelectorAll('[data-lavish-option]').forEach(function (card) {
        card.removeAttribute('data-lavish-option');
      });
      radios.forEach(function (input) {
        if (changed && answer && input.value === answer.value) {
          input.checked = true;
        }
        if (done && !input.disabled) {
          input.disabled = true;
          input.setAttribute('data-lavish-locked', '');
        } else if (!done && input.hasAttribute('data-lavish-locked')) {
          input.disabled = false;
          input.removeAttribute('data-lavish-locked');
        }
        if (answer && input.checked && input.value === answer.value) {
          optionOf(form, input).setAttribute('data-lavish-option', '');
        }
      });
      if (!answer) {
        form.removeAttribute('data-lavish-state');
        clearReceipt(form);
        return;
      }
      form.setAttribute('data-lavish-state', done ? 'done' : 'picked');
      showReceipt(form, done ? 'Answered · ' + answer.label : 'Confirm it in the panel');
    });
  });
})();
