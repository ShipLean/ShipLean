# Making a design people can review

Make one HTML page that shows what you propose, attach it to the Feature as a design, and stop. People answer its choices and comment on its parts in ShipLean. Their answers and comments come back to you, and you make the next version.

## When to make one

Make a design when something on a Feature is easier to judge by looking than by reading: a screen, a choice between behaviours, a plan before it is built, a flow, or how an existing thing works.

Don't make one for a question with a short answer. Use `ask` or `record_decisions` and carry on. Don't make a page that only repeats a document that already exists: link to it.

## Before you draw

1. Read the Feature with `get_work_item`: its decisions, its questions, its attachments and the last comments. Never ask again about something that is settled.
2. Check what you are about to claim against the code or the running product. Mark what you could not check as a question.
3. Choose the look in this strict order, and go to the next step only when the one before truly gives you nothing:
   1. The look the person asked for.
   2. The look of the product the page is about, which may be in a different repository from the one you are in. Call `design_system` with the project and use its tokens, logo and rules. If it has none, look in that product's code for a theme, CSS variables, components or existing styled pages, and match them. A page that previews or mocks a product's screens draws them in that product's own design system, so it faithfully shows the product.
   3. Your own choice: one type scale, a few colours with clear jobs, light and dark. Tailwind with DaisyUI from a CDN is fine here.

Say which of the three you used in your comment, not on the page.

## The order of the page

Readers judge a page in its first screenful. Build it in this order:

1. **What changes, and why.** The title, then two or three sentences: what is wrong or missing today, what this proposes, and what is not built yet. When something is changing, show it as *Today* and *Proposed* side by side: two short cards, or a before and after.
2. **Decide here.** A short index of the open choices, each with its D or Q number and a question of a few words, linking to its form. Put the settled ones below it in one line, by number, so nobody reopens them. Put this beside the summary on a wide screen.
3. **The picture that orients.** One small diagram of how the thing fits: who acts, what moves, what is new. A reader who has never seen the system should understand everything below it.
4. **The body**, in the order the reader needs it: the screens or behaviour, then each choice next to the thing it changes.
5. **What is still unknown**, and what you left out and why.

Leave out detail that changes no decision and that nobody has to agree to, such as acceptance checks, long tables of modes, and the plan's tasks. Link to where it lives instead.

## How it should look

- **Make the decisions, risks, trade-offs and next steps obvious at a glance** with visual hierarchy: size, weight, position and colour.
- **Show, don't tell.** Explain flows, relationships and comparisons with drawn pictures, and show existing UI or state with screenshots of the real pages or redraws of them. Keep prose for what can't be shown: reasons, trade-offs and open questions.
- **Structure the prose that is left** into short sections, cards, tables, annotated snippets and side-by-side comparisons, never long paragraphs. Define a term the first time you use it.
- **Choose type, spacing, colour and layout on purpose**, so the page has a point of view. A stack of identical cards has none. Use the width: on a wide screen, put the things the reader compares side by side.
- **Use real content.** Names, numbers and states from the project, including long names, empty lists and errors. No lorem ipsum. Say once, near the top, that the data is a sample and the screens don't save; don't caption every mock-up with it.
- **Write in the reader's words.** Nothing about how you made the page goes on it: not the look you chose, not "redrawn, not a screenshot", not the values your forms send. Name options "A. Service account", not "Alternative 1".
- **Give every meaningful part a stable `id`:** each section, option, screen, claim, row and diagram node. People comment on parts, and a comment finds its place in the next version by that `id`. Keep the same `id` for the same thing from version to version, and never reuse one for something else.
- **Keep it inside the window at every level.** Nested grid and flex children need `minmax(0, 1fr)` tracks and `min-width: 0`, especially where badges, labels or code use a wide font. Wrap, shorten or contain long names, paths and code.
- **Support light and dark** with `prefers-color-scheme`, and set the page background and text colour yourself.

The page runs in a closed frame. Scripts, links within the page and choice forms work. These don't: `localStorage`, cookies, `alert` and `confirm`, new windows, posting a form, and calling ShipLean's API. Start the file with `<!doctype html>`. Put CSS, fonts and scripts inline, or use the system font stack. A picture can be inline, or another attachment on the same Feature used by its plain file name.

## Pick the shape

One page often needs several of these.

### A screen

For anything with a UI.

- Draw it in the product's own design system, at the size people will use it, so it could pass for the real thing.
- Draw it where it lives: the page around it, its navigation, breadcrumb and the signed-in role, not a panel floating on its own.
- Show the states that matter as a labelled set side by side, such as "A1 · default", "A2 · unsaved change", "A3 · limit reached", "A4 · read-only": empty, loading, an error, a long list, someone without rights, and a phone if people use one.
- Make it work when the point is how it behaves, for example with buttons that switch between its states.

### Options

For a choice between directions, or for before and after. Use before and after when the same thing changes over time, and options when the reader picks one of several.

- Name the decision at the top, as a question.
- Show each option concretely, as it would really look or behave, not as abstract pros and cons.
- Put the options side by side as A, B, C, and give each the same labelled rows in the same order: who does what, what people see, what happens when it goes wrong. End every option with its **Cost**. Reading across a row should show the difference without hunting.
- Recommend one when the evidence supports it, and say why in one line. Don't make the options look equal when you prefer one.
- State any assumption that would change the recommendation. Don't bury it.
- Use a scorecard only when the criteria are clear and can be compared.

### A plan

For an approach someone should agree to before it is built.

- Start with the goal, how it works today and how it should work.
- Then the approach, at the level of its main decisions. Someone else should be able to build from it.
- Cover what can fail, moving existing data over, and what must keep working, each in a line or two.
- End with the risks, and with open questions as options to choose from.
- Show the whole proposal in outline, including the parts nobody disagrees about, but link to the detail that changes no decision.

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

- Write it by hand as inline SVG: it lets you choose position, size and emphasis. Don't build boxes and arrows from `div`s, and don't use a diagram generator.
- Lead with the question it answers, and assume the reader doesn't know the system. One idea per diagram: several small ones that build on each other beat one dense one. For a large system, draw the main relationship small and put the detail in cards below it.
- Draw it at the size it shows: a `viewBox` about as wide as the space it fills (around 900 for the full width of the page) with `width: 100%`, so labels stay 12 to 14 px. A narrow `viewBox` stretched across the page makes everything huge.
- Label the arrows with what moves along them, and put a one-line key under the picture when line styles or colours mean something ("Solid = new. Dashed = only on a self-hosted pool.").
- Use colours from the page's CSS variables and `currentColor`, and labels of a few words. SVG text doesn't wrap, so longer text goes beside the picture.
- Give every node and arrow an `id` and a `<title>`. Draw a relationship you are unsure of as a question, and don't present one you haven't checked as fact.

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
  <div class="options">
    <div class="option" id="d4-card">
      <label><input type="radio" name="D4" value="recommended"> A. A card on Recordings</label>
      <span class="chip">Recommended</span>
      <!-- the option, drawn -->
      <dl>
        <dt>Ann sees</dt><dd>A card above her recordings until she finishes setup.</dd>
        <dt>Admin does</dt><dd>Nothing.</dd>
        <dt>Cost</dt><dd>It takes space above the first recordings.</dd>
      </dl>
    </div>
    <div class="option" id="d4-settings">
      <label><input type="radio" name="D4" value="alternative:1"> B. Only in Settings</label>
      <!-- the option, drawn -->
      <dl>
        <dt>Ann sees</dt><dd>Nothing, unless she opens Settings.</dd>
        <dt>Admin does</dt><dd>Reminds people who haven't finished.</dd>
        <dt>Cost</dt><dd>Most people won't open Settings.</dd>
      </dl>
    </div>
  </div>
  <button type="submit">Queue answer D4</button>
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

- For a decision, the value is `recommended`, or `alternative:1`, `alternative:2` and so on, in the order you recorded them. For a question, it is the option's text exactly as you asked it. Use the same words on the page as in ShipLean. The value is for ShipLean, not the reader: the label says "A.", "B." and the option's name.
- One form per decision or question, and one answer per press. Picking an option sends nothing, so people can change their mind. Don't tick an option in advance, the recommended one included.
- Don't add a box for the reason. The answer carries only the option, and anyone who wants to say why comments on it.
- Never send an answer from a script, and don't write "answered" on the page. The person confirms it in ShipLean.
- Put only the option's name inside the `<label>`. A click on a control answers, and a click anywhere else starts a comment, so the rest of the option stays open to comments.
- Use ordinary inputs, buttons and labels. Put `data-lavish-action` on anything else you make clickable.
- A choice without a number goes to the agent with the next batch and settles nothing. Use one only for something small about the page itself.

## Check it

Open the page in a browser and take pictures of it: light, dark, and 390 px wide. Look at them. Then check that:

- the first screenful, on its own, says what changes, what you need decided and how the thing fits
- nothing scrolls sideways, overlaps or is cut off, including text inside the drawings, and diagram labels are about the size of the body text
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
