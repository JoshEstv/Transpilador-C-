namespace TranspiladorCsGo;

public class GoCodeGenerator
{
    private static readonly Dictionary<string, string> TypeMap = new()
    {
        ["int"] = "int",
        ["double"] = "float64",
        ["float"] = "float32",
        ["string"] = "string",
        ["bool"] = "bool",
        ["void"] = "",
    };

    private readonly Dictionary<string, List<string>> _funcParams = new();
    private readonly Dictionary<string, string> _funcReturnTypes = new();
    private readonly Dictionary<string, List<string>> _funcParamTypes = new();
    private string _currentReturnType = "void";
    private readonly List<Dictionary<string, string>> _scopes = [new()];

    private bool _needsFmt;
    private bool _needsReadLine;
    private bool _needsParseInt;
    private bool _needsParseFloat;
    private bool _needsParseDouble;
    private bool _needsBoolString;
    private bool _needsMath;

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
                "double.Parse" => "double",
                "float.Parse" => "float",
                "Console.Write" or "Console.WriteLine" => "void",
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
        return IsNumeric(lt) && IsNumeric(rt) ? PromoteNumeric(lt, rt) : "unknown";
    }

    private static bool IsNumeric(string type) => type is "int" or "float" or "double";

    private static string PromoteNumeric(string left, string right)
    {
        if (left == "double" || right == "double") return "double";
        if (left == "float" || right == "float") return "float";
        return "int";
    }

    private static string ConvertNumeric(string code, string source, string target)
    {
        if (source == target || !IsNumeric(source) || !IsNumeric(target)) return code;
        if (PromoteNumeric(source, target) != target)
            throw new CodeGenException($"Conversão implícita inválida de '{source}' para '{target}'.");
        return $"{TypeMap[target]}({code})";
    }

    private string GenAs(AstNode expr, string target)
        => ConvertNumeric(GenExpr(expr, true), InferType(expr), target);

    private string GenAssignment(AssignStmtNode assign)
        => $"{assign.Name} = {GenAs(assign.Expr, LookupVar(assign.Name) ?? "unknown")}";

    private string GenTextValue(AstNode expr)
    {
        string code = GenExpr(expr, true);
        if (InferType(expr) != "bool") return code;
        _needsBoolString = true;
        return $"_csBoolString({code})";
    }

    public string Generate(ProgramNode program, string? entryPoint = null)
    {
        foreach (var fn in program.Functions)
        {
            if (!_funcParams.TryAdd(fn.Name, fn.Params.Select(p => p.Name).ToList()))
                throw new CodeGenException($"Função duplicada ou sobrecarga não suportada: '{fn.Name}'.");
            _funcReturnTypes[fn.Name] = fn.ReturnType;
            _funcParamTypes[fn.Name] = fn.Params.Select(p => p.ParamType + (p.IsArray ? "[]" : "")).ToList();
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
        if (_needsParseInt || _needsParseFloat || _needsParseDouble) imports.Add("strconv");
        if (_needsMath) imports.Add("math");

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
                "func _parseFloat(s string) float32 {\n" +
                "\tv, _ := strconv.ParseFloat(s, 32)\n" +
                "\treturn float32(v)\n" +
                "}"
            );
        }

        if (_needsParseDouble)
        {
            parts.Add(
                "func _parseDouble(s string) float64 {\n" +
                "\tv, _ := strconv.ParseFloat(s, 64)\n" +
                "\treturn v\n" +
                "}"
            );
        }

        if (_needsBoolString)
        {
            parts.Add(
                "func _csBoolString(v bool) string {\n" +
                "\tif v { return \"True\" }\n" +
                "\treturn \"False\"\n" +
                "}"
            );
        }

        return string.Join("\n\n", parts);
    }

    private string GenFunc(FuncDeclNode fn)
    {
        PushScope();
        _currentReturnType = fn.ReturnType;
        var paramsStr = new List<string>();
        foreach (var p in fn.Params)
        {
            string goType = TypeMap.GetValueOrDefault(p.ParamType, p.ParamType);
            if (p.IsArray) goType = "[]" + goType;
            paramsStr.Add($"{p.Name} {goType}");
            DeclareVar(p.Name, p.ParamType + (p.IsArray ? "[]" : ""));
        }

        string retGo = TypeMap.GetValueOrDefault(fn.ReturnType, fn.ReturnType);
        string retSuffix = string.IsNullOrEmpty(retGo) ? "" : $" {retGo}";
        string header = $"func {fn.Name}({string.Join(", ", paramsStr)}){retSuffix} {{";

        var lines = new List<string> { header };
        foreach (var stmt in fn.Body.Statements)
            lines.Add(GenStmt(stmt, indent: 1));
        lines.Add("}");

        PopScope();
        _currentReturnType = "void";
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
                return pad + GenVarDecl(decl, shortDecl: false) + $"\n{pad}_ = {decl.Name}";

            case AssignStmtNode assign:
                return pad + GenAssignment(assign);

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
                    AssignStmtNode a => GenAssignment(a),
                    IncDecStmtNode i => $"{i.Name}{i.Op}",
                    _ => ""
                };

                string condStr = forStmt.Condition is not null
                    ? GenExpr(forStmt.Condition, topLevel: true)
                    : "";

                string stepStr = forStmt.Step switch
                {
                    AssignStmtNode a => GenAssignment(a),
                    IncDecStmtNode i => $"{i.Name}{i.Op}",
                    _ => ""
                };

                string bodyLines = GenBodyLines(forStmt.Body, indent + 1);
                if (forStmt.Init is VarDeclNode loopVar)
                    bodyLines = $"{pad}\t_ = {loopVar.Name}\n{bodyLines}";
                PopScope();
                return $"{pad}for {initStr}; {condStr}; {stepStr} {{\n{bodyLines}\n{pad}}}";
            }

            case ReturnStmtNode ret:
                return ret.Expr is null
                    ? $"{pad}return"
                    : $"{pad}return {GenAs(ret.Expr, _currentReturnType)}";

            case ExprStmtNode exprStmt:
                return $"{pad}{GenExpr(exprStmt.Expr, topLevel: true)}";

            default:
                throw new CodeGenException($"Comando não suportado: {stmt.GetType().Name}");
        }
    }

    private string GenVarDecl(VarDeclNode decl, bool shortDecl)
    {
        string type = decl.VarType == "var" ? InferType(decl.InitExpr) : decl.VarType;
        if (decl.VarType == "var" && (decl.InitExpr is null || type is "unknown" or "void"))
            throw new CodeGenException($"Não foi possível inferir o tipo de '{decl.Name}'.");

        string goType = TypeMap.GetValueOrDefault(type, type);
        string? initCode = decl.InitExpr is not null ? GenAs(decl.InitExpr, type) : null;
        DeclareVar(decl.Name, type);

        if (shortDecl || decl.VarType == "var")
        {
            if (initCode is null)
            {
                string zero = type switch { "string" => "\"\"", "bool" => "false", _ => "0" };
                initCode = $"{goType}({zero})";
            }
            return $"{decl.Name} := {initCode}";
        }
        return initCode is null ? $"var {decl.Name} {goType}" : $"var {decl.Name} {goType} = {initCode}";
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
                if (lit.LitType == "string") return $"\"{lit.Value}\"";
                if (lit.LitType == "int")
                {
                    string digits = lit.Value.TrimStart('0');
                    return $"int({(digits.Length == 0 ? "0" : digits)})";
                }
                if (lit.LitType is "float" or "double")
                {
                    string value = lit.Value.TrimStart('0');
                    if (value.Length == 0 || value[0] is '.' or 'e' or 'E') value = "0" + value;
                    return $"{TypeMap[lit.LitType]}({value})";
                }
                return lit.Value;

            case IdentifierNode id:
                return id.Name;

            case UnaryOpNode un:
                return $"({un.Op}({GenExpr(un.Operand, topLevel: true)}))";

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
                        leftCode = $"fmt.Sprint({GenTextValue(bin.Left)})";
                    }
                    if (rt != "string")
                    {
                        _needsFmt = true;
                        rightCode = $"fmt.Sprint({GenTextValue(bin.Right)})";
                    }
                }
                else if (IsNumeric(lt) && IsNumeric(rt))
                {
                    string target = PromoteNumeric(lt, rt);
                    leftCode = ConvertNumeric(leftCode, lt, target);
                    rightCode = ConvertNumeric(rightCode, rt, target);
                    if (bin.Op == "%" && target != "int")
                    {
                        _needsMath = true;
                        string mod = $"math.Mod(float64({leftCode}), float64({rightCode}))";
                        return target == "float" ? $"float32({mod})" : mod;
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
                return $"fmt.Println({string.Join(", ", call.Args.Select(a => GenTextValue(a.Expr)))})";

            case "Console.Write":
                _needsFmt = true;
                return $"fmt.Print({string.Join(", ", call.Args.Select(a => GenTextValue(a.Expr)))})";

            case "Console.ReadLine":
                _needsReadLine = true;
                return "_readLine()";

            case "int.Parse":
                _needsParseInt = true;
                return $"_parseInt({GenExpr(call.Args[0].Expr, true)})";

            case "float.Parse":
                _needsParseFloat = true;
                return $"_parseFloat({GenExpr(call.Args[0].Expr, true)})";

            case "double.Parse":
                _needsParseDouble = true;
                return $"_parseDouble({GenExpr(call.Args[0].Expr, true)})";
        }

        var orderedExprs = ResolveArguments(call);
        _funcParamTypes.TryGetValue(call.Callee, out var paramTypes);
        string argsStr = string.Join(", ", orderedExprs.Select((e, i) =>
            paramTypes is not null && i < paramTypes.Count ? GenAs(e, paramTypes[i]) : GenExpr(e, true)));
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
