# Making a design people can review

Make one HTML page that shows what you propose, attach it to the Feature as a design, and stop. People answer its choices and comment on its parts in ShipLean. Their answers and comments come back to you, and you make the next version.

## When to make one

Make a design when something on a Feature is easier to judge by looking than by reading: a screen, a choice between behaviours, a plan before it is built, a flow, or how an existing thing works.

Don't make one for a question with a short answer. Use `ask` or `record_decisions` and carry on. Don't make a page that only repeats a document that already exists: link to it.

## Before you draw

1. Read the Feature with `get_work_item`: its decisions, its questions, its attachments and the last comments. Never ask again about something that is settled.
2. Check what you are about to claim against the code or the running product. Mark what you could not check as a question.
3. Choose the look, in this order, and go to the next step only when the one before gives you nothing:
   1. The look the person asked for.
   2. The look of the product the page is about. Call `design_system` with the project and use its tokens, logo and rules. If it has no design system, look in that product's code for a theme, CSS variables, components or existing pages, and match them. The product may be in a different repository from the one you are in.
   3. Your own choice: one type scale, a few colours with clear jobs, light and dark. Tailwind with DaisyUI from a CDN is fine here.

Say in your handover which of the three you used.

## Every page

- **Show it.** Draw the screen, the flow or the before and after. For a screen that exists, use a real screenshot or redraw it in its own design system. Keep prose for what can't be drawn: reasons, costs and open questions.
- **Put what matters first.** The first screenful says what is proposed and what you need from the reader. The biggest decisions and risks should be obvious at a glance.
- **Use real content.** Names, numbers and states from the project, including long names, empty lists and errors. No lorem ipsum.
- **Structure the prose that is left** into short sections, cards, tables and side-by-side comparisons. Define a term the first time you use it.
- **Choose the layout on purpose.** Type, spacing and colour should make the page's point. A stack of identical cards has none.
- **Give every meaningful part a stable `id`:** each section, option, screen, claim, row and diagram node. People comment on parts, and a comment finds its place in the next version by that `id`. Keep the same `id` for the same thing from version to version, and never reuse one for something else.
- **Keep it inside the window.** Nested grid and flex children need `minmax(0, 1fr)` and `min-width: 0`. Wrap or shorten long names, paths and code.
- **Support light and dark** with `prefers-color-scheme`, and set the page background and text colour yourself.

The page runs in a closed frame. Scripts, links within the page and choice forms work. These don't: `localStorage`, cookies, `alert` and `confirm`, new windows, posting a form, and calling ShipLean's API. Start the file with `<!doctype html>`. Put CSS and scripts inline. A picture can be inline, or another attachment on the same Feature used by its plain file name.

## Pick the shape

One page often needs several of these.

### A screen

For anything with a UI.

- Draw it in the product's own design system, at the size people will use it, so it could pass for the real thing.
- Show the states that matter: empty, loading, an error, a long list, and a phone if people use one.
- Make it work when the point is how it behaves. Label what is faked.

### Options

For a choice between directions, or for before and after.

- Name the decision at the top.
- Show each option as it would really look or behave, side by side, with matching details lined up so the difference is easy to see.
- Make each option's cost as easy to see as its benefit.
- Recommend one when the evidence supports it, and say why in one line. Don't make the options look equal when you prefer one.
- State any assumption that would change the recommendation.
- Use a scorecard only when the criteria are clear and can be compared.

### A plan

For an approach someone should agree to before it is built.

- Start with the goal, how it works today and how it should work.
- Then the approach, at the level of its main decisions. Someone else should be able to build from it.
- Cover what can fail, moving existing data over, and what must keep working.
- End with the risks, and with open questions as options to choose from.
- Show the whole proposal, including the parts nobody disagrees about.

### An explanation

For something that already exists: how it works, why it was decided, what went wrong.

- Put the question at the top and answer it in one sentence, before any detail.
- Show only the slice the question is about, not the whole system.
- Make each claim its own part, so someone can object to exactly that one.
- Link to the evidence: a file, a line, a pull request. Don't paste logs or diffs.
- Keep what you checked apart from what you think.
- End with what you left out and where to look next.

### A diagram

For a flow, a structure or a set of states.

- Write it as inline SVG. Don't build boxes and arrows from `div`s, and don't use a diagram generator.
- One idea per diagram. Several small ones that build on each other beat one dense one.
- Assume the reader doesn't know the system. Show the main relationship first and put detail below it.
- Use `viewBox` with `width: 100%`, colours from the page's CSS variables, and labels of a few words. SVG text doesn't wrap, so longer text goes beside the picture.
- Give every node and arrow an `id` and a `<title>`. Draw a relationship you are unsure of as a question.

### A table

For records with the same fields.

- Say above it what the rows show.
- Order the columns by what the reader decides: what it is, the evidence, its status, what to do.
- Use a real `<table>`. Show status in words as well as colour.
- Use cards instead when each record has a different shape.

## Choices people can answer

Record every choice first, so it has a number: `record_decisions` for one you have a recommendation on, `ask` with `options` for one you don't. Then put it on the page next to the thing it changes, not in a list at the end.

```html
<form data-lavish-question="D4">
  <h3>D4 · What happens to the steps someone skips?</h3>
  <div class="option" id="d4-card">
    <!-- the option, drawn -->
    <label><input type="radio" name="D4" value="recommended"> A card on Recordings</label>
    <p>Recommended. It waits where people already look.</p>
    <p>Cost: it takes space above the first recordings.</p>
  </div>
  <div class="option" id="d4-settings">
    <!-- the option, drawn -->
    <label><input type="radio" name="D4" value="alternative:1"> Only in Settings</label>
    <p>Nothing extra on Recordings.</p>
    <p>Cost: most people won't open Settings.</p>
  </div>
  <button type="submit">Use this answer</button>
  <p role="status"></p>
</form>
<script>
  for (const form of document.querySelectorAll('form[data-lavish-question]')) {
    const status = form.querySelector('[role=status]');
    form.addEventListener('change', () => { status.textContent = ''; });
    form.addEventListener('submit', (event) => {
      event.preventDefault();
      const picked = form.querySelector('input:checked');
      if (!picked) { status.textContent = 'Pick one first.'; return; }
      if (!window.lavish) { status.textContent = 'Open this design in ShipLean to answer.'; return; }
      const question = form.dataset.lavishQuestion;
      const label = picked.closest('label').textContent.trim();
      window.lavish.queuePrompt(`${question}: ${label}`, { text: label, element: form, data: { question, answer: picked.value } });
      status.textContent = 'Picked. Confirm it in the Review panel.';
    });
  }
</script>
```

- For a decision, the value is `recommended`, or `alternative:1`, `alternative:2` and so on, in the order you recorded them. For a question, it is the option's text exactly as you asked it. Use the same words on the page as in ShipLean.
- One form per decision or question, and one answer per press. Picking an option sends nothing, so people can change their mind.
- Never send an answer from a script, and don't write "answered" on the page. The person confirms it in ShipLean.
- Put only the option's name inside the `<label>`. A click on a control answers, and a click anywhere else starts a comment, so the rest of the option stays open to comments.
- Use ordinary inputs, buttons and labels. Put `data-lavish-action` on anything else you make clickable.
- A choice without a number goes to the agent with the next batch and settles nothing. Use one only for something small about the page itself.

## Check it

Open the page in a browser and take pictures of it: light, dark, and 390 px wide. Look at them. Then check that:

- nothing scrolls sideways, overlaps or is cut off, including text inside the drawings
- every option can be picked, and the button says what happened
- every number matches the item, and no settled choice is still offered
- someone who hasn't read the Feature could say what you propose and what you need from them.

If you couldn't open it in a browser, say so when you hand it over.

## Hand it over

1. Attach it with `attach_file` and `design: true`, under a name that says what it is, such as `setup-choices.html`. The same name makes a new version and keeps the comments. A different idea gets a different name.
2. Log a `comment` on the Feature: what the page shows, which decisions it asks about, which look you used, and what you left out or couldn't check.
3. Stop. Don't wait for answers or poll for them. Work that doesn't depend on the answers goes on with your recommendations.

## When answers and comments come back

They arrive as one batch: answers people confirmed, comments with the part each one is about, and sometimes a message. Read all of it before you change anything, because two comments can pull in different directions.

- **Answers.** Build the chosen answer into the design and take the choice off the page. Keep one line that says what was decided.
- **Comments.** Give every one a reply with exactly one outcome:
  - *Changed:* say what is different now. This resolves the comment.
  - *Not changed:* say why. It stays open.
  - *A question back:* ask it plainly. It stays open.
- **Never claim a change you didn't make.** A wrongly resolved comment disappears from people's lists.
- When two people disagree, don't pick a winner. Record it as a decision and show both.
- Keep what nobody commented on as it was, so people can see what moved.

Before you send, compare the list you were given with the list you answered. Every comment needs a reply. Check the page again as above, then upload it under the same name. If the batch says how to return the page and the replies, do exactly that.

---

Adapted from Lavish's skill, playbooks and design guidance (lavish-axi 0.1.100), © 2026 Kun Chen, under the MIT licence. The full notice is in ShipLean's `docs/third-party-notices.md`.
