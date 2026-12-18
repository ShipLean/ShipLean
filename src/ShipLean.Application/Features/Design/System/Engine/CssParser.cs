using System.Text;

namespace ShipLean.Application.Features.Design;

// A small CSS reader: it drops comments, keeps strings whole, ignores ';', '{' and '}' inside brackets or strings, and nests blocks.
internal sealed class CssParser
{
    private readonly string _css;
    private int _pos;

    private CssParser(string css) => _css = css;

    public static CssBlock Parse(string css) => new CssParser(css).ParseBody(true);

    private CssBlock ParseBody(bool topLevel)
    {
        var declarations = new List<CssDeclaration>();
        var rules = new List<CssRule>();
        while (_pos < _css.Length)
        {
            var (text, terminator) = ReadStatement();
            var statement = text.Trim();
            if (terminator == '{')
            {
                var inner = ParseBody(false);
                rules.Add(new CssRule(statement, inner.Declarations, inner.Rules, true));
                continue;
            }

            AddStatement(statement, declarations, rules);
            if (terminator == '}' && !topLevel)
            {
                break;
            }
        }

        return new CssBlock(declarations, rules);
    }

    private static void AddStatement(string statement, List<CssDeclaration> declarations, List<CssRule> rules)
    {
        if (statement.Length == 0)
        {
            return;
        }

        if (statement[0] == '@')
        {
            var nameEnd = statement.IndexOfAny([' ', '\t', '\r', '\n', '(', ':']);
            if (nameEnd > 0 && statement[nameEnd] == ':')
            {
                declarations.Add(new CssDeclaration(statement[..nameEnd], statement[(nameEnd + 1)..].Trim()));
            }
            else
            {
                rules.Add(new CssRule(statement, [], [], false));
            }

            return;
        }

        var colon = statement.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0)
        {
            declarations.Add(new CssDeclaration(statement[..colon].Trim(), statement[(colon + 1)..].Trim()));
        }
    }

    // Reads up to the next ';', '{' or '}' outside brackets and strings, and returns the text without comments and that character.
    private (string Text, char Terminator) ReadStatement()
    {
        var text = new StringBuilder();
        var depth = 0;
        while (_pos < _css.Length)
        {
            var c = _css[_pos];
            if (c == '/' && _pos + 1 < _css.Length && _css[_pos + 1] == '*')
            {
                SkipComment();
                continue;
            }

            if (c is '"' or '\'')
            {
                text.Append(ReadString(c));
                continue;
            }

            _pos++;
            if (c is '(' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth == 0 && c is ';' or '{' or '}')
            {
                return (text.ToString(), c);
            }

            text.Append(c);
        }

        return (text.ToString(), '\0');
    }

    private void SkipComment()
    {
        var end = _css.IndexOf("*/", _pos + 2, StringComparison.Ordinal);
        _pos = end < 0 ? _css.Length : end + 2;
    }

    private string ReadString(char quote)
    {
        var start = _pos;
        _pos++;
        while (_pos < _css.Length && _css[_pos] != quote)
        {
            _pos += _css[_pos] == '\\' ? 2 : 1;
        }

        _pos = Math.Min(_pos + 1, _css.Length);
        return _css[start.._pos];
    }
}
