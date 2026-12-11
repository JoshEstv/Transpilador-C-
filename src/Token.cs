namespace TranspiladorCsGo;

public enum TokenType
{
    // Palavras reservadas
    Using, Namespace, Class, Public, Private, Static,
    Void, Int, Double, Float, String, Bool, Var,
    True, False, If, Else, While, For, Return,

    // Literais e Identificadores
    Ident, IntLit, FloatLit, StringLit,

    // Operadores aritméticos
    Plus, Minus, Star, Slash, Percent,

    // Operadores lógicos e relacionais
    And, Or, Not, Eq, Neq, Lt, Lte, Gt, Gte,

    // Atribuição e incremento
    Assign, Inc, Dec,

    // Delimitadores
    LParen, RParen, LBrace, RBrace, LBracket, RBracket,
    Semi, Comma, Dot, Colon,

    Eof
}

public record Token(TokenType Type, string Value, int Line, int Column);

public class LexicalException(string message) : Exception(message);
public class SyntaxException(string message) : Exception(message);
public class CodeGenException(string message) : Exception(message);
