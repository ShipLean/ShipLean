# Code and diagrams (step 9)

### The interface of an API or a job

- **Read the interface from the code**, in the repository checkout you run in (or the project's repository in the data): the tool or endpoint name, its parameters with types and defaults, and what it returns.
- **One slide per tool or endpoint**, as a coloured code block (step 9, Code): the signature, then an example call and a trimmed response, with the points about it on the left. Show only fields that exist in the code. Label an example you built from the code as an example; if the local copy runs, a real call to it with `curl` is better.
- **Before and after:** what a caller had to do before, then the call now.

### Code

Code is for work with no screen, one short slide after the clip, or a retro theme about code. It never stands in for a screen.

Code is shown in colour, in a window, never as plain monospace. Render it in Python with Pygments (its `highlight` function with `HtmlFormatter(style="monokai", noclasses=True)` and the lexer for the language) and put the HTML in a dark window: rounded corners, a title bar with three dots and the file or tool name, 18 to 22 px text, at most about 14 lines. Trim long lines and responses with `…` rather than shrinking the font. If Pygments isn't installed, colour it by hand with `<span style="color:…">` for keywords, strings, numbers and comments.

### Diagrams

When you explain how three or more parts connect (a webhook goes to a job, then to a comment), draw a small diagram instead of saying it: three to six boxes with short labels and arrows between them, left to right, in HTML and CSS or inline SVG on the slide, in the tokens' colours. Use one when there are three or more parts and an order or direction; never for a list. Draw only parts the data or the code names.
