namespace TranspiladorCsGo;

public class GoCodeGenerator
{
    private static readonly Dictionary<string, string> TypeMap = new()
    {
        ["int"] = "int",
        ["double"] = "float64",
        ["float"] = "float64",
        ["string"] = "string",
        ["bool"] = "bool",
        ["void"] = "",
    };

    private readonly Dictionary<string, List<string>> _funcParams = new();
    private readonly Dictionary<string, string> _funcReturnTypes = new();
    private readonly List<Dictionary<string, string>> _scopes = [new()];

    private bool _needsFmt;
    private bool _needsReadLine;
    private bool _needsParseInt;
    private bool _needsParseFloat;

    private void PushScope() => _scopes.Add(new Dictionary<string, string>());
    private void PopScope() => _scopes.RemoveAt(_scopes.Count - 1);
    private void DeclareVar(string name, string varType) => _scopes[^1][name] = varType;

    private string? LookupVar(string name)
    {
        for (int i = _scopes.Count - 1; i >= 0; i--)
        {
            if (_scopes[i].TryGetValue(name, out var t))
                return t;
        }
        return null;
    }

    private string InferType(AstNode? expr)
    {
        return expr switch
        {
            LiteralNode lit => lit.LitType,
            IdentifierNode id => LookupVar(id.Name) ?? "unknown",
            FuncCallNode call => call.Callee switch
            {
                "Console.ReadLine" => "string",
                "int.Parse" => "int",
                "double.Parse" or "float.Parse" => "float",
                _ => _funcReturnTypes.GetValueOrDefault(call.Callee, "unknown")
            },
            UnaryOpNode un => un.Op == "!" ? "bool" : InferType(un.Operand),
            BinaryOpNode bin => InferBinaryType(bin),
            _ => "unknown"
        };
    }

    private string InferBinaryType(BinaryOpNode bin)
    {
        if (bin.Op is "==" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||")
            return "bool";

        string lt = InferType(bin.Left);
        string rt = InferType(bin.Right);

        if (bin.Op == "+" && (lt == "string" || rt == "string"))
            return "string";
        if (lt is "float" or "double" || rt is "float" or "double")
            return "float";
        return "int";
    }

    public string Generate(ProgramNode program, string? entryPoint = null)
    {
        foreach (var fn in program.Functions)
        {
            if (!_funcParams.TryAdd(fn.Name, fn.Params.Select(p => p.Name).ToList()))
                throw new CodeGenException($"Função duplicada ou sobrecarga não suportada: '{fn.Name}'.");
            _funcReturnTypes[fn.Name] = fn.ReturnType;
            if (fn.Name is "main" or "init")
                throw new CodeGenException($"Nome de função reservado na geração Go: '{fn.Name}'.");
        }

        FuncDeclNode? entry = null;
        bool entryTakesArgs = false;
        bool entryReturnsInt = false;

        if (program.Statements.Count > 0)
        {
            if (entryPoint is not null || _funcParams.ContainsKey("Main"))
                throw new CodeGenException("Não combine comandos de nível superior com um método de entrada explícito.");
        }
        else
        {
            string entryName = entryPoint ?? "Main";
            entry = program.Functions.FirstOrDefault(fn => fn.Name == entryName);
            if (entry is null)
                throw new CodeGenException($"Método de entrada '{entryName}' não encontrado. Use --entry NOME para selecioná-lo.");

            entryTakesArgs = entry.Name == "Main" && entry.Params.Count == 1 &&
                entry.Params[0].ParamType == "string" && entry.Params[0].IsArray;
            entryReturnsInt = entry.Name == "Main" && entry.ReturnType == "int";

            if ((entry.Params.Count != 0 && !entryTakesArgs) ||
                (entry.ReturnType != "void" && !entryReturnsInt))
                throw new CodeGenException($"Assinatura de entrada não suportada: '{entryName}'.");
        }

        var bodyChunks = new List<string>();
        foreach (var fn in program.Functions)
            bodyChunks.Add(GenFunc(fn));

        if (program.Statements.Count > 0)
        {
            PushScope();
            var mainLines = new List<string> { "func main() {" };
            foreach (var stmt in program.Statements)
                mainLines.Add(GenStmt(stmt, indent: 1));
            mainLines.Add("}");
            PopScope();
            bodyChunks.Add(string.Join("\n", mainLines));
        }
        else if (entry is not null)
        {
            string args = entryTakesArgs ? "os.Args[1:]" : "";
            string call = $"{entry.Name}({args})";
            if (entryReturnsInt)
                call = $"os.Exit({call})";
            bodyChunks.Add($"func main() {{\n\t{call}\n}}");
        }

        var imports = new SortedSet<string>();
        if (_needsFmt) imports.Add("fmt");
        if (entryTakesArgs || entryReturnsInt) imports.Add("os");
        if (_needsReadLine)
        {
            imports.Add("bufio");
            imports.Add("os");
            imports.Add("strings");
        }
        if (_needsParseInt || _needsParseFloat) imports.Add("strconv");

        var output = new List<string> { "package main", "" };
        if (imports.Count > 0)
        {
            output.Add("import (");
            foreach (var imp in imports)
                output.Add($"\t\"{imp}\"");
            output.Add(")");
            output.Add("");
        }

        output.Add(string.Join("\n\n", bodyChunks));

        string helpers = BuildHelpers();
        if (!string.IsNullOrEmpty(helpers))
        {
            output.Add("");
            output.Add(helpers);
        }

        return string.Join("\n", output) + "\n";
    }

    private string BuildHelpers()
    {
        var parts = new List<string>();

        if (_needsReadLine)
        {
            parts.Add(
                "var _stdinReader = bufio.NewReader(os.Stdin)\n\n" +
                "func _readLine() string {\n" +
                "\ttext, _ := _stdinReader.ReadString('\\n')\n" +
                "\treturn strings.TrimSpace(text)\n" +
                "}"
            );
        }

        if (_needsParseInt)
        {
            parts.Add(
                "func _parseInt(s string) int {\n" +
                "\tv, _ := strconv.Atoi(s)\n" +
                "\treturn v\n" +
                "}"
            );
        }

        if (_needsParseFloat)
        {
            parts.Add(
                "func _parseFloat(s string) float64 {\n" +
                "\tv, _ := strconv.ParseFloat(s, 64)\n" +
                "\treturn v\n" +
                "}"
            );
        }

        return string.Join("\n\n", parts);
    }

    private string GenFunc(FuncDeclNode fn)
    {
        PushScope();
        var paramsStr = new List<string>();
        foreach (var p in fn.Params)
        {
            string goType = TypeMap.GetValueOrDefault(p.ParamType, p.ParamType);
            if (p.IsArray) goType = "[]" + goType;
            paramsStr.Add($"{p.Name} {goType}");
            DeclareVar(p.Name, p.ParamType);
        }

        string retGo = TypeMap.GetValueOrDefault(fn.ReturnType, fn.ReturnType);
        string retSuffix = string.IsNullOrEmpty(retGo) ? "" : $" {retGo}";
        string header = $"func {fn.Name}({string.Join(", ", paramsStr)}){retSuffix} {{";

        var lines = new List<string> { header };
        foreach (var stmt in fn.Body.Statements)
            lines.Add(GenStmt(stmt, indent: 1));
        lines.Add("}");

        PopScope();
        return string.Join("\n", lines);
    }

    private string GenStmt(AstNode stmt, int indent)
    {
        string pad = new('\t', indent);

        switch (stmt)
        {
            case BlockNode block:
            {
                PushScope();
                var lines = new List<string> { $"{pad}{{" };
                foreach (var s in block.Statements)
                    lines.Add(GenStmt(s, indent + 1));
                lines.Add($"{pad}}}");
                PopScope();
                return string.Join("\n", lines);
            }

            case VarDeclNode decl:
                return pad + GenVarDecl(decl, shortDecl: false);

            case AssignStmtNode assign:
                return $"{pad}{assign.Name} = {GenExpr(assign.Expr, topLevel: true)}";

            case IncDecStmtNode incDec:
                return $"{pad}{incDec.Name}{incDec.Op}";

            case IfStmtNode ifStmt:
                return GenIf(ifStmt, indent, isElseIf: false);

            case WhileStmtNode whileStmt:
            {
                string cond = GenExpr(whileStmt.Condition, topLevel: true);
                string bodyLines = GenBodyLines(whileStmt.Body, indent + 1);
                return $"{pad}for {cond} {{\n{bodyLines}\n{pad}}}";
            }

            case ForStmtNode forStmt:
            {
                PushScope();
                string initStr = forStmt.Init switch
                {
                    VarDeclNode d => GenVarDecl(d, shortDecl: true),
                    AssignStmtNode a => $"{a.Name} = {GenExpr(a.Expr, topLevel: true)}",
                    IncDecStmtNode i => $"{i.Name}{i.Op}",
                    _ => ""
                };

                string condStr = forStmt.Condition is not null
                    ? GenExpr(forStmt.Condition, topLevel: true)
                    : "";

                string stepStr = forStmt.Step switch
                {
                    AssignStmtNode a => $"{a.Name} = {GenExpr(a.Expr, topLevel: true)}",
                    IncDecStmtNode i => $"{i.Name}{i.Op}",
                    _ => ""
                };

                string bodyLines = GenBodyLines(forStmt.Body, indent + 1);
                PopScope();
                return $"{pad}for {initStr}; {condStr}; {stepStr} {{\n{bodyLines}\n{pad}}}";
            }

            case ReturnStmtNode ret:
                return ret.Expr is null
                    ? $"{pad}return"
                    : $"{pad}return {GenExpr(ret.Expr, topLevel: true)}";

            case ExprStmtNode exprStmt:
                return $"{pad}{GenExpr(exprStmt.Expr, topLevel: true)}";

            default:
                throw new CodeGenException($"Comando não suportado: {stmt.GetType().Name}");
        }
    }

    private string GenVarDecl(VarDeclNode decl, bool shortDecl)
    {
        if (decl.VarType == "var" || shortDecl)
        {
            string inferred = decl.InitExpr is not null ? InferType(decl.InitExpr) : decl.VarType;
            DeclareVar(decl.Name, decl.VarType == "var" ? inferred : decl.VarType);
            string initCode = decl.InitExpr is not null ? GenExpr(decl.InitExpr, topLevel: true) : "0";
            return $"{decl.Name} := {initCode}";
        }

        DeclareVar(decl.Name, decl.VarType);
        string goType = TypeMap.GetValueOrDefault(decl.VarType, decl.VarType);
        if (decl.InitExpr is not null)
        {
            string initCode = GenExpr(decl.InitExpr, topLevel: true);
            return $"var {decl.Name} {goType} = {initCode}";
        }
        return $"var {decl.Name} {goType}";
    }

    private string GenBodyLines(AstNode node, int indent)
    {
        PushScope();
        var stmts = node is BlockNode block ? block.Statements : [node];
        string rendered = string.Join("\n", stmts.Select(s => GenStmt(s, indent)));
        PopScope();
        return rendered;
    }

    private string GenIf(IfStmtNode stmt, int indent, bool isElseIf)
    {
        string pad = new('\t', indent);
        string prefix = isElseIf ? "" : pad;
        string cond = GenExpr(stmt.Condition, topLevel: true);
        string thenLines = GenBodyLines(stmt.ThenBranch, indent + 1);
        string code = $"{prefix}if {cond} {{\n{thenLines}\n{pad}}}";

        if (stmt.ElseBranch is IfStmtNode elseIf)
        {
            code += " else " + GenIf(elseIf, indent, isElseIf: true);
        }
        else if (stmt.ElseBranch is not null)
        {
            string elseLines = GenBodyLines(stmt.ElseBranch, indent + 1);
            code += $" else {{\n{elseLines}\n{pad}}}";
        }

        return code;
    }

    private string GenExpr(AstNode expr, bool topLevel = false)
    {
        switch (expr)
        {
            case LiteralNode lit:
                return lit.LitType == "string" ? $"\"{lit.Value}\"" : lit.Value;

            case IdentifierNode id:
                return id.Name;

            case UnaryOpNode un:
                return $"{un.Op}{GenExpr(un.Operand, topLevel: false)}";

            case BinaryOpNode bin:
            {
                string lt = InferType(bin.Left);
                string rt = InferType(bin.Right);
                string leftCode = GenExpr(bin.Left, topLevel: false);
                string rightCode = GenExpr(bin.Right, topLevel: false);

                if (bin.Op == "+" && (lt == "string" || rt == "string"))
                {
                    if (lt != "string")
                    {
                        _needsFmt = true;
                        leftCode = $"fmt.Sprint({leftCode})";
                    }
                    if (rt != "string")
                    {
                        _needsFmt = true;
                        rightCode = $"fmt.Sprint({rightCode})";
                    }
                }

                string res = $"{leftCode} {bin.Op} {rightCode}";
                return topLevel ? res : $"({res})";
            }

            case FuncCallNode call:
                return GenCall(call);

            default:
                throw new CodeGenException($"Expressão não suportada: {expr.GetType().Name}");
        }
    }

    private string GenCall(FuncCallNode call)
    {
        switch (call.Callee)
        {
            case "Console.WriteLine":
                _needsFmt = true;
                return $"fmt.Println({string.Join(", ", call.Args.Select(a => GenExpr(a.Expr, true)))})";

            case "Console.Write":
                _needsFmt = true;
                return $"fmt.Print({string.Join(", ", call.Args.Select(a => GenExpr(a.Expr, true)))})";

            case "Console.ReadLine":
                _needsReadLine = true;
                return "_readLine()";

            case "int.Parse":
                _needsParseInt = true;
                return $"_parseInt({GenExpr(call.Args[0].Expr, true)})";

            case "double.Parse" or "float.Parse":
                _needsParseFloat = true;
                return $"_parseFloat({GenExpr(call.Args[0].Expr, true)})";
        }

        var orderedExprs = ResolveArguments(call);
        string argsStr = string.Join(", ", orderedExprs.Select(e => GenExpr(e, true)));
        return $"{call.Callee}({argsStr})";
    }

    private List<AstNode> ResolveArguments(FuncCallNode call)
    {
        bool hasNamed = call.Args.Any(a => a.Name is not null);
        if (!hasNamed)
            return call.Args.Select(a => a.Expr).ToList();

        if (!_funcParams.TryGetValue(call.Callee, out var paramNames))
            throw new CodeGenException(
                $"Função '{call.Callee}' não declarada para resolução de parâmetros nomeados."
            );

        var resolved = new AstNode?[paramNames.Count];
        int positionalIdx = 0;

        foreach (var arg in call.Args)
        {
            if (arg.Name is null)
            {
                if (positionalIdx >= paramNames.Count)
                    throw new CodeGenException($"Argumentos em excesso na chamada de '{call.Callee}'.");
                resolved[positionalIdx++] = arg.Expr;
            }
            else
            {
                int idx = paramNames.IndexOf(arg.Name);
                if (idx < 0)
                    throw new CodeGenException(
                        $"Parâmetro nomeado '{arg.Name}' não existe na função '{call.Callee}'."
                    );
                if (resolved[idx] is not null)
                    throw new CodeGenException(
                        $"Parâmetro '{arg.Name}' informado mais de uma vez em '{call.Callee}'."
                    );
                resolved[idx] = arg.Expr;
            }
        }

        if (resolved.Any(r => r is null))
            throw new CodeGenException($"Faltam argumentos obrigatórios na chamada de '{call.Callee}'.");

        return resolved.Select(r => r!).ToList();
    }
}
