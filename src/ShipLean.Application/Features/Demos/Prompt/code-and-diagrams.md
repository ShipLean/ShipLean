# Code and diagrams (step 9)

### Code

Code is for work with no screen, one short slide after the clip, or a retro theme about code. It never stands in for a screen.

Code is shown in colour, in a window, never as plain monospace. Render it in Python with Pygments (its `highlight` function with `HtmlFormatter(style="monokai", noclasses=True)` and the lexer for the language) and put the HTML in a dark window: rounded corners, a title bar with three dots and the file or tool name, 18 to 22 px text, at most about 14 lines. Trim long lines and responses with `…` rather than shrinking the font. If Pygments isn't installed, colour it by hand with `<span style="color:…">` for keywords, strings, numbers and comments.

### Diagrams

When you explain how three or more parts connect (a webhook goes to a job, then to a comment), draw a small diagram instead of saying it: three to six boxes with short labels and arrows between them, left to right, in HTML and CSS or inline SVG on the slide, in the tokens' colours. Use one when there are three or more parts and an order or direction; never for a list. Draw only parts the data or the code names.
