namespace TranspiladorCsGo;

public abstract record AstNode;

public record ProgramNode(List<FuncDeclNode> Functions, List<AstNode> Statements) : AstNode;

public record ParamNode(string ParamType, string Name, bool IsArray = false) : AstNode;

public record BlockNode(List<AstNode> Statements) : AstNode;

public record FuncDeclNode(
    string ReturnType,
    string Name,
    List<ParamNode> Params,
    BlockNode Body
) : AstNode;

public record VarDeclNode(string VarType, string Name, AstNode? InitExpr) : AstNode;

public record AssignStmtNode(string Name, AstNode Expr) : AstNode;

public record IncDecStmtNode(string Name, string Op) : AstNode;

public record IfStmtNode(AstNode Condition, AstNode ThenBranch, AstNode? ElseBranch) : AstNode;

public record WhileStmtNode(AstNode Condition, AstNode Body) : AstNode;

public record ForStmtNode(AstNode? Init, AstNode? Condition, AstNode? Step, AstNode Body) : AstNode;

public record ReturnStmtNode(AstNode? Expr) : AstNode;

public record ExprStmtNode(AstNode Expr) : AstNode;

public record BinaryOpNode(AstNode Left, string Op, AstNode Right) : AstNode;

public record UnaryOpNode(string Op, AstNode Operand) : AstNode;

public record LiteralNode(string Value, string LitType) : AstNode;

public record IdentifierNode(string Name) : AstNode;

public record CallArgNode(string? Name, AstNode Expr) : AstNode;

public record FuncCallNode(string Callee, List<CallArgNode> Args) : AstNode;
