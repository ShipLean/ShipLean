# Aurora design

Aurora is a calm, teal-on-slate product with a compact density. It uses Inter for text and the system mono for code, on a cool near-white page in light and a deep navy page in dark. Both themes follow the system setting; a page can force one with `data-theme="light"` or `data-theme="dark"` on `<html>`.

Read the values from `design/tokens.css`. The roles are mapped in `design/design-system.json`.

## Colour rules

- Page background is `--color-bg`; panels, cards and tables sit on `--color-surface`; edges use `--color-border`.
- Main text is `--color-text`; secondary text is `--color-muted`.
- One main action per screen, in `--color-primary` with `--color-primary-fg` text.
- `--color-danger` is for delete and errors, `--color-ok` for done, `--color-warn` for needs attention.
- `--color-accent-soft` is a hover or selected background, with `--color-text` on it.
- Never write a hex colour in a component. Use a token.

## Contrast

Ratios are computed from the token values. Text pairs need 4.5:1; the status colours need 3:1 as shapes, and all of them also pass 4.5:1, so they can be used for text.

| Pair | Light | Dark | Needs |
|---|---|---|---|
| text on bg | 17.03 | 16.05 | 4.5 |
| text on surface | 17.85 | 14.60 | 4.5 |
| muted on bg | 7.18 | 8.49 | 4.5 |
| muted on surface | 7.53 | 7.72 | 4.5 |
| primary-fg on primary | 6.41 | 9.07 | 4.5 |
| text on accent-soft | 15.70 | 11.99 | 4.5 |
| primary on bg | 6.12 | 10.24 | 3 |
| primary on surface | 6.41 | 9.31 | 3 |
| danger on bg | 5.63 | 7.44 | 3 |
| danger on surface | 5.90 | 6.77 | 3 |
| ok on bg | 5.13 | 10.74 | 3 |
| ok on surface | 5.38 | 9.77 | 3 |
| warn on bg | 4.98 | 11.22 | 3 |
| warn on surface | 5.22 | 10.20 | 3 |

## Files

| File | What it holds |
|---|---|
| `design/design-system.json` | The manifest: tier, token roles and scales, logo and screen paths |
| `design/tokens.css` | Colours, type, space, radius and shadow, light and dark |
| `design/logo/` | Mark, lockups, mono mark and favicon, as SVG |
| `design/screens/` | Screenshots of the built app, one light and one dark picture per screen |
