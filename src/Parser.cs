namespace TranspiladorCsGo;

public class Parser
{
    private static readonly HashSet<TokenType> TypeTokens =
    [
        TokenType.Void, TokenType.Int, TokenType.Double,
        TokenType.Float, TokenType.String, TokenType.Bool
    ];

    private static readonly HashSet<TokenType> ModifierTokens =
    [
        TokenType.Public, TokenType.Private, TokenType.Static
    ];

    private readonly List<Token> _tokens;
    private int _pos;

    public Parser(List<Token> tokens)
    {
        _tokens = tokens;
    }

    private Token Current => _tokens[_pos];

    private Token Peek(int offset = 1)
    {
        int idx = _pos + offset;
        return idx < _tokens.Count ? _tokens[idx] : _tokens[^1];
    }

    private bool Check(TokenType type) => Current.Type == type;

    private Token Advance()
    {
        var tok = Current;
        if (_pos < _tokens.Count - 1)
            _pos++;
        return tok;
    }

    private Token? Match(params TokenType[] types)
    {
        if (types.Contains(Current.Type))
            return Advance();
        return null;
    }

    private Token Expect(TokenType type, string? msg = null)
    {
        if (Check(type))
            return Advance();

        var tok = Current;
        string detail = msg ?? $"Esperado {type}";
        throw new SyntaxException(
            $"{detail}, encontrado '{tok.Value}' ({tok.Type}) na linha {tok.Line}, coluna {tok.Column}"
        );
    }

    public ProgramNode Parse()
    {
        while (Check(TokenType.Using))
            ParseUsing();

        bool hasNamespace = Match(TokenType.Namespace) is not null;
        bool namespaceBlock = false;
        if (hasNamespace)
        {
            Expect(TokenType.Ident, "Esperado nome do namespace");
            while (Match(TokenType.Dot) is not null)
                Expect(TokenType.Ident, "Esperado identificador após '.'");

            if (Match(TokenType.Semi) is null)
            {
                Expect(TokenType.LBrace, "Esperado ';' ou '{' após namespace");
                namespaceBlock = true;
            }

            while (Check(TokenType.Using))
                ParseUsing();
        }

        var functions = new List<FuncDeclNode>();
        var statements = new List<AstNode>();

        if (IsClassStart())
        {
            functions = ParseClass();
        }
        else if (hasNamespace)
        {
            throw new SyntaxException(
                $"Esperada classe no namespace na linha {Current.Line}, coluna {Current.Column}"
            );
        }
        else
        {
            while (!Check(TokenType.Eof))
            {
                if (IsFuncDecl())
                    functions.Add(ParseFuncDecl());
                else
                    statements.Add(ParseStatement());
            }
        }

        if (namespaceBlock)
            Expect(TokenType.RBrace, "Esperado '}' para fechar namespace");

        Expect(TokenType.Eof, "Esperado fim do arquivo");
        return new ProgramNode(functions, statements);
    }

    private void ParseUsing()
    {
        Expect(TokenType.Using);
        Expect(TokenType.Ident, "Esperado namespace após 'using'");
        while (Match(TokenType.Dot) is not null)
            Expect(TokenType.Ident, "Esperado identificador após '.'");
        Expect(TokenType.Semi, "Esperado ';' após diretiva using");
    }

    private bool IsClassStart()
    {
        int offset = 0;
        while (ModifierTokens.Contains(Peek(offset).Type))
            offset++;
        return Peek(offset).Type == TokenType.Class;
    }

    private List<FuncDeclNode> ParseClass()
    {
        while (Match(TokenType.Public, TokenType.Private, TokenType.Static) is not null) { }

        Expect(TokenType.Class);
        Expect(TokenType.Ident, "Esperado nome da classe");
        Expect(TokenType.LBrace, "Esperado '{' para iniciar corpo da classe");

        var funcs = new List<FuncDeclNode>();
        while (!Check(TokenType.RBrace) && !Check(TokenType.Eof))
            funcs.Add(ParseFuncDecl());

        Expect(TokenType.RBrace, "Esperado '}' para fechar classe");
        return funcs;
    }

    private bool IsFuncDecl()
    {
        int offset = 0;
        while (ModifierTokens.Contains(Peek(offset).Type))
            offset++;

        if (!TypeTokens.Contains(Peek(offset).Type))
            return false;
        offset++;

        if (Peek(offset).Type != TokenType.Ident)
            return false;

        return Peek(offset + 1).Type == TokenType.LParen;
    }

    private FuncDeclNode ParseFuncDecl()
    {
        while (ModifierTokens.Contains(Current.Type))
            Advance();

        if (!TypeTokens.Contains(Current.Type))
            throw new SyntaxException(
                $"Esperado tipo de retorno na linha {Current.Line}, coluna {Current.Column}"
            );

        string retType = Advance().Value;
        string name = Expect(TokenType.Ident, "Esperado nome da função").Value;
        Expect(TokenType.LParen, "Esperado '(' após nome da função");

        var parameters = new List<ParamNode>();
        if (!Check(TokenType.RParen))
        {
            while (true)
            {
                if (!TypeTokens.Contains(Current.Type))
                    throw new SyntaxException(
                        $"Esperado tipo do parâmetro na linha {Current.Line}, coluna {Current.Column}"
                    );

                string pType = Advance().Value;
                bool isArray = false;
                if (Match(TokenType.LBracket) is not null)
                {
                    Expect(TokenType.RBracket, "Esperado ']' no tipo array");
                    isArray = true;
                }

                string pName = Expect(TokenType.Ident, "Esperado nome do parâmetro").Value;
                parameters.Add(new ParamNode(pType, pName, isArray));

                if (Match(TokenType.Comma) is null)
                    break;
            }
        }

        Expect(TokenType.RParen, "Esperado ')' após parâmetros");
        var body = ParseBlock();
        return new FuncDeclNode(retType, name, parameters, body);
    }

    private BlockNode ParseBlock()
    {
        Expect(TokenType.LBrace, "Esperado '{'");
        var stmts = new List<AstNode>();
        while (!Check(TokenType.RBrace) && !Check(TokenType.Eof))
            stmts.Add(ParseStatement());
        Expect(TokenType.RBrace, "Esperado '}'");
        return new BlockNode(stmts);
    }

    private AstNode ParseStatement()
    {
        if (Check(TokenType.LBrace)) return ParseBlock();
        if (Check(TokenType.If)) return ParseIf();
        if (Check(TokenType.While)) return ParseWhile();
        if (Check(TokenType.For)) return ParseFor();
        if (Check(TokenType.Return)) return ParseReturn();

        if ((TypeTokens.Contains(Current.Type) || Check(TokenType.Var)) && Peek(1).Type == TokenType.Ident)
            return ParseVarDecl(expectSemicolon: true);

        if (Check(TokenType.Ident) && Peek(1).Type is TokenType.Assign or TokenType.Inc or TokenType.Dec)
            return ParseAssignOrIncDec(expectSemicolon: true);

        var expr = ParseExpr();
        Expect(TokenType.Semi, "Esperado ';' após expressão");
        return new ExprStmtNode(expr);
    }

    private VarDeclNode ParseVarDecl(bool expectSemicolon)
    {
        string varType = Advance().Value;
        string name = Expect(TokenType.Ident, "Esperado nome da variável").Value;
        AstNode? initExpr = null;

        if (Match(TokenType.Assign) is not null)
            initExpr = ParseExpr();

        if (expectSemicolon)
            Expect(TokenType.Semi, "Esperado ';' após declaração de variável");

        return new VarDeclNode(varType, name, initExpr);
    }

    private AstNode ParseAssignOrIncDec(bool expectSemicolon)
    {
        string name = Expect(TokenType.Ident, "Esperado identificador").Value;

        if (Match(TokenType.Assign) is not null)
        {
            var expr = ParseExpr();
            if (expectSemicolon)
                Expect(TokenType.Semi, "Esperado ';' após atribuição");
            return new AssignStmtNode(name, expr);
        }

        var opTok = Match(TokenType.Inc, TokenType.Dec);
        if (opTok is not null)
        {
            if (expectSemicolon)
                Expect(TokenType.Semi, "Esperado ';' após incremento/decremento");
            return new IncDecStmtNode(name, opTok.Value);
        }

        throw new SyntaxException(
            $"Esperado '=', '++' ou '--' na linha {Current.Line}, coluna {Current.Column}"
        );
    }

    private IfStmtNode ParseIf()
    {
        Expect(TokenType.If);
        Expect(TokenType.LParen, "Esperado '(' após 'if'");
        var cond = ParseExpr();
        Expect(TokenType.RParen, "Esperado ')' após condição do 'if'");

        var thenBranch = ParseStatement();
        AstNode? elseBranch = null;
        if (Match(TokenType.Else) is not null)
            elseBranch = ParseStatement();

        return new IfStmtNode(cond, thenBranch, elseBranch);
    }

    private WhileStmtNode ParseWhile()
    {
        Expect(TokenType.While);
        Expect(TokenType.LParen, "Esperado '(' após 'while'");
        var cond = ParseExpr();
        Expect(TokenType.RParen, "Esperado ')' após condição do 'while'");

        var body = ParseStatement();
        return new WhileStmtNode(cond, body);
    }

    private ForStmtNode ParseFor()
    {
        Expect(TokenType.For);
        Expect(TokenType.LParen, "Esperado '(' após 'for'");

        AstNode? init = null;
        if (!Check(TokenType.Semi))
        {
            if ((TypeTokens.Contains(Current.Type) || Check(TokenType.Var)) && Peek(1).Type == TokenType.Ident)
                init = ParseVarDecl(expectSemicolon: false);
            else
                init = ParseAssignOrIncDec(expectSemicolon: false);
        }
        Expect(TokenType.Semi, "Esperado ';' após inicialização do 'for'");

        AstNode? cond = null;
        if (!Check(TokenType.Semi))
            cond = ParseExpr();
        Expect(TokenType.Semi, "Esperado ';' após condição do 'for'");

        AstNode? step = null;
        if (!Check(TokenType.RParen))
            step = ParseAssignOrIncDec(expectSemicolon: false);
        Expect(TokenType.RParen, "Esperado ')' após cabeçalho do 'for'");

        var body = ParseStatement();
        return new ForStmtNode(init, cond, step, body);
    }

    private ReturnStmtNode ParseReturn()
    {
        Expect(TokenType.Return);
        AstNode? expr = null;
        if (!Check(TokenType.Semi))
            expr = ParseExpr();
        Expect(TokenType.Semi, "Esperado ';' após 'return'");
        return new ReturnStmtNode(expr);
    }

    // Expressões com precedência
    private AstNode ParseExpr() => ParseLogicalOr();

    private AstNode ParseLogicalOr()
    {
        var node = ParseLogicalAnd();
        while (Match(TokenType.Or) is not null)
            node = new BinaryOpNode(node, "||", ParseLogicalAnd());
        return node;
    }

    private AstNode ParseLogicalAnd()
    {
        var node = ParseEquality();
        while (Match(TokenType.And) is not null)
            node = new BinaryOpNode(node, "&&", ParseEquality());
        return node;
    }

    private AstNode ParseEquality()
    {
        var node = ParseComparison();
        while (Match(TokenType.Eq, TokenType.Neq) is { } op)
            node = new BinaryOpNode(node, op.Value, ParseComparison());
        return node;
    }

    private AstNode ParseComparison()
    {
        var node = ParseTerm();
        while (Match(TokenType.Lt, TokenType.Lte, TokenType.Gt, TokenType.Gte) is { } op)
            node = new BinaryOpNode(node, op.Value, ParseTerm());
        return node;
    }

    private AstNode ParseTerm()
    {
        var node = ParseFactor();
        while (Match(TokenType.Plus, TokenType.Minus) is { } op)
            node = new BinaryOpNode(node, op.Value, ParseFactor());
        return node;
    }

    private AstNode ParseFactor()
    {
        var node = ParseUnary();
        while (Match(TokenType.Star, TokenType.Slash, TokenType.Percent) is { } op)
            node = new BinaryOpNode(node, op.Value, ParseUnary());
        return node;
    }

    private AstNode ParseUnary()
    {
        if (Match(TokenType.Not, TokenType.Minus) is { } op)
            return new UnaryOpNode(op.Value, ParseUnary());
        return ParsePrimary();
    }

    private AstNode ParsePrimary()
    {
        var tok = Current;

        if (Match(TokenType.IntLit) is not null) return new LiteralNode(tok.Value, "int");
        if (Match(TokenType.FloatLit) is not null)
        {
            string type = tok.Value.EndsWith('f') || tok.Value.EndsWith('F') ? "float" : "double";
            return new LiteralNode(tok.Value.TrimEnd('f', 'F', 'd', 'D'), type);
        }
        if (Match(TokenType.StringLit) is not null) return new LiteralNode(tok.Value, "string");
        if (Match(TokenType.True, TokenType.False) is not null) return new LiteralNode(tok.Value, "bool");

        if (Match(TokenType.LParen) is not null)
        {
            var expr = ParseExpr();
            Expect(TokenType.RParen, "Esperado ')'");
            return expr;
        }

        if (Check(TokenType.Ident) || (TypeTokens.Contains(tok.Type) && Peek(1).Type == TokenType.Dot))
        {
            string name = Advance().Value;
            while (Match(TokenType.Dot) is not null)
            {
                string member = Expect(TokenType.Ident, "Esperado identificador após '.'").Value;
                name += "." + member;
            }

            if (Match(TokenType.LParen) is not null)
                return new FuncCallNode(name, ParseCallArgs());

            return new IdentifierNode(name);
        }

        throw new SyntaxException(
            $"Expressão inesperada '{tok.Value}' ({tok.Type}) na linha {tok.Line}, coluna {tok.Column}"
        );
    }

    private List<CallArgNode> ParseCallArgs()
    {
        var args = new List<CallArgNode>();
        if (!Check(TokenType.RParen))
        {
            while (true)
            {
                if (Check(TokenType.Ident) && Peek(1).Type == TokenType.Colon)
                {
                    string argName = Advance().Value;
                    Advance(); // consome ':'
                    args.Add(new CallArgNode(argName, ParseExpr()));
                }
                else
                {
                    args.Add(new CallArgNode(null, ParseExpr()));
                }

                if (Match(TokenType.Comma) is null)
                    break;
            }
        }
        Expect(TokenType.RParen, "Esperado ')' após argumentos da chamada");
        return args;
    }
}
