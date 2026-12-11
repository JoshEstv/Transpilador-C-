using System.Text;

namespace TranspiladorCsGo;

public class Lexer
{
    private static readonly Dictionary<string, TokenType> Keywords = new()
    {
        ["using"] = TokenType.Using,
        ["namespace"] = TokenType.Namespace,
        ["class"] = TokenType.Class,
        ["public"] = TokenType.Public,
        ["private"] = TokenType.Private,
        ["static"] = TokenType.Static,
        ["void"] = TokenType.Void,
        ["int"] = TokenType.Int,
        ["double"] = TokenType.Double,
        ["float"] = TokenType.Float,
        ["string"] = TokenType.String,
        ["bool"] = TokenType.Bool,
        ["var"] = TokenType.Var,
        ["true"] = TokenType.True,
        ["false"] = TokenType.False,
        ["if"] = TokenType.If,
        ["else"] = TokenType.Else,
        ["while"] = TokenType.While,
        ["for"] = TokenType.For,
        ["return"] = TokenType.Return,
    };

    private static readonly Dictionary<string, TokenType> TwoCharOps = new()
    {
        ["&&"] = TokenType.And,
        ["||"] = TokenType.Or,
        ["=="] = TokenType.Eq,
        ["!="] = TokenType.Neq,
        ["<="] = TokenType.Lte,
        [">="] = TokenType.Gte,
        ["++"] = TokenType.Inc,
        ["--"] = TokenType.Dec,
    };

    private static readonly Dictionary<char, TokenType> OneCharOps = new()
    {
        ['+'] = TokenType.Plus,
        ['-'] = TokenType.Minus,
        ['*'] = TokenType.Star,
        ['/'] = TokenType.Slash,
        ['%'] = TokenType.Percent,
        ['!'] = TokenType.Not,
        ['<'] = TokenType.Lt,
        ['>'] = TokenType.Gt,
        ['='] = TokenType.Assign,
        ['('] = TokenType.LParen,
        [')'] = TokenType.RParen,
        ['{'] = TokenType.LBrace,
        ['}'] = TokenType.RBrace,
        ['['] = TokenType.LBracket,
        [']'] = TokenType.RBracket,
        [';'] = TokenType.Semi,
        [','] = TokenType.Comma,
        ['.'] = TokenType.Dot,
        [':'] = TokenType.Colon,
    };

    private readonly string _source;
    private int _pos;
    private int _line = 1;
    private int _column = 1;

    public Lexer(string source)
    {
        _source = source;
    }

    private char Current => _pos < _source.Length ? _source[_pos] : '\0';

    private char Peek(int offset = 1)
    {
        int idx = _pos + offset;
        return idx < _source.Length ? _source[idx] : '\0';
    }

    private char Advance()
    {
        char ch = Current;
        _pos++;
        if (ch == '\n')
        {
            _line++;
            _column = 1;
        }
        else
        {
            _column++;
        }
        return ch;
    }

    private void SkipWhitespaceAndComments()
    {
        while (_pos < _source.Length)
        {
            char ch = Current;
            if (ch is ' ' or '\t' or '\r' or '\n')
            {
                Advance();
            }
            else if (ch == '/' && Peek() == '/')
            {
                while (Current is not '\n' and not '\0')
                    Advance();
            }
            else if (ch == '/' && Peek() == '*')
            {
                int startLine = _line;
                Advance();
                Advance();
                while (!(Current == '*' && Peek() == '/'))
                {
                    if (Current == '\0')
                        throw new LexicalException($"Comentário de bloco não fechado na linha {startLine}");
                    Advance();
                }
                Advance();
                Advance();
            }
            else
            {
                break;
            }
        }
    }

    private Token ReadString()
    {
        int startLine = _line, startCol = _column;
        Advance(); // consome '"'
        var sb = new StringBuilder();
        while (Current != '"')
        {
            if (Current is '\0' or '\n')
                throw new LexicalException($"String não terminada na linha {startLine}, coluna {startCol}");

            if (Current == '\\')
            {
                sb.Append(Advance());
                if (Current != '\0')
                    sb.Append(Advance());
            }
            else
            {
                sb.Append(Advance());
            }
        }
        Advance(); // consome '"'
        return new Token(TokenType.StringLit, sb.ToString(), startLine, startCol);
    }

    private Token ReadNumber()
    {
        int startLine = _line, startCol = _column;
        var sb = new StringBuilder();
        bool isFloat = false;

        while (char.IsAsciiDigit(Current))
            sb.Append(Advance());

        if (Current == '.' && char.IsAsciiDigit(Peek()))
        {
            isFloat = true;
            sb.Append(Advance());
            while (char.IsAsciiDigit(Current))
                sb.Append(Advance());
        }

        if (Current is 'e' or 'E')
        {
            isFloat = true;
            sb.Append(Advance());
            if (Current is '+' or '-') sb.Append(Advance());
            if (!char.IsAsciiDigit(Current))
                throw new LexicalException($"Expoente inválido na linha {startLine}, coluna {startCol}");
            while (char.IsAsciiDigit(Current)) sb.Append(Advance());
        }

        if (Current is 'f' or 'F' or 'd' or 'D')
        {
            isFloat = true;
            sb.Append(Advance());
        }

        var type = isFloat ? TokenType.FloatLit : TokenType.IntLit;
        return new Token(type, sb.ToString(), startLine, startCol);
    }

    private Token ReadIdentifier()
    {
        int startLine = _line, startCol = _column;
        var sb = new StringBuilder();

        while (char.IsLetterOrDigit(Current) || Current == '_')
            sb.Append(Advance());

        string lexeme = sb.ToString();
        var type = Keywords.GetValueOrDefault(lexeme, TokenType.Ident);
        return new Token(type, lexeme, startLine, startCol);
    }

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();

        while (true)
        {
            SkipWhitespaceAndComments();
            if (_pos >= _source.Length)
            {
                tokens.Add(new Token(TokenType.Eof, string.Empty, _line, _column));
                break;
            }

            char ch = Current;
            int startLine = _line, startCol = _column;
            string twoChars = $"{ch}{Peek()}";

            if (ch == '"')
            {
                tokens.Add(ReadString());
            }
            else if (char.IsAsciiDigit(ch) || (ch == '.' && char.IsAsciiDigit(Peek())))
            {
                tokens.Add(ReadNumber());
            }
            else if (char.IsLetter(ch) || ch == '_')
            {
                tokens.Add(ReadIdentifier());
            }
            else if (TwoCharOps.TryGetValue(twoChars, out var twoType))
            {
                Advance();
                Advance();
                tokens.Add(new Token(twoType, twoChars, startLine, startCol));
            }
            else if (OneCharOps.TryGetValue(ch, out var oneType))
            {
                Advance();
                tokens.Add(new Token(oneType, ch.ToString(), startLine, startCol));
            }
            else
            {
                throw new LexicalException(
                    $"Caractere inesperado '{ch}' na linha {startLine}, coluna {startCol}"
                );
            }
        }

        return tokens;
    }
}
