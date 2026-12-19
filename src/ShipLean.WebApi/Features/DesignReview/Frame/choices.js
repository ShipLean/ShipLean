// SHIP-2551 choice forms (C2, D9, D20). Adapted from the API of lavish-axi 0.1.100 (MIT, (c) 2026 Kun Chen; docs/third-party-notices.md).
// A submit of a `form[data-lavish-question]`, or a call to `window.lavish.queuePrompt`, sends one `choice` to the panel. Picking an option sends
// nothing, and nothing here records an answer: the person confirms it in ShipLean's panel. Uses only `sl` from bridge.js.
(function () {
  const LIMITS = { value: 10000, label: 200, q: 200 };

  function cut(text, limit) {
    let out = String(text);
    if (out.length <= limit) {
      return out;
    }
    const last = out.charCodeAt(limit - 1);
    out = out.slice(0, last >= 0xd800 && last <= 0xdbff ? limit - 1 : limit);
    return out;
  }

  function sendChoice(q, value, label) {
    const name = q === null || q === undefined || String(q) === '' ? null : cut(q, LIMITS.q);
    sl.send('choice', { q: name, value: cut(value, LIMITS.value), label: cut(label, LIMITS.label) });
  }

  // Set while a submit event is going through the page's own handlers: one of them may call queuePrompt, which then counts as the send.
  let sentInSubmit = false;

  window.lavish = {
    queuePrompt: function (prompt, options) {
      const o = options || {};
      const data = o.data || {};
      const q = typeof data.question === 'string' ? data.question : null;
      const text = prompt === undefined || prompt === null ? '' : String(prompt);
      const value = data.answer === undefined || data.answer === null ? text : String(data.answer);
      const label = typeof o.text === 'string' && o.text !== '' ? o.text : text;
      sentInSubmit = true;
      sendChoice(q, value, label);
    },
  };

  function labelOf(input) {
    const box = input.closest('label') || (input.id ? document.querySelector('label[for="' + input.id + '"]') : null);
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

  // Capture runs before the page's handlers, bubble after them. The form never posts: form-action 'none' blocks it, and this stops the attempt.
  document.addEventListener(
    'submit',
    function () {
      sentInSubmit = false;
    },
    true,
  );
  document.addEventListener('submit', function (event) {
    const form = event.target;
    if (!form || typeof form.matches !== 'function' || !form.matches('form[data-lavish-question]')) {
      return;
    }
    event.preventDefault();
    if (sentInSubmit) {
      return;
    }
    const choice = picked(form);
    if (choice) {
      sendChoice(form.getAttribute('data-lavish-question'), choice.value, choice.label);
    }
  });

  const style = document.createElement('style');
  style.textContent =
    'form[data-lavish-state=picked]{outline:2px solid #c2410c;outline-offset:4px}' +
    'form[data-lavish-state=done]{outline:2px solid #15803d;outline-offset:4px}' +
    '[data-lavish-receipt]{font-weight:600;font-size:13px}';
  document.head.appendChild(style);

  function receipt(form) {
    let status = form.querySelector('[role=status]');
    if (!status) {
      status = document.createElement('p');
      status.setAttribute('role', 'status');
      form.appendChild(status);
    }
    status.setAttribute('data-lavish-receipt', '');
    return status;
  }

  // answers: { "<question>": { value, label, done } }. Picked waits for the person's confirmation; done is settled and can't be changed here.
  sl.on('answers', function (message) {
    const answers = message.answers || {};
    document.querySelectorAll('form[data-lavish-question]').forEach(function (form) {
      const answer = answers[form.getAttribute('data-lavish-question')];
      const status = receipt(form);
      form.querySelectorAll('input[type=radio]').forEach(function (input) {
        if (answer && input.value === answer.value) {
          input.checked = true;
        }
        input.disabled = !!(answer && answer.done);
      });
      if (!answer) {
        form.removeAttribute('data-lavish-state');
        status.textContent = '';
        return;
      }
      form.setAttribute('data-lavish-state', answer.done ? 'done' : 'picked');
      status.textContent = answer.done ? 'Answered · ' + answer.label : 'Confirm it in the panel';
    });
  });
})();
