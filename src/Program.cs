using System.Text;

namespace TranspiladorCsGo;

public static class Program
{
    public static int Main(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        bool showTokens = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-o" or "--output" when i + 1 < args.Length:
                    outputPath = args[++i];
                    break;
                case "--tokens":
                    showTokens = true;
                    break;
                default:
                    if (!args[i].StartsWith('-'))
                        inputPath = args[i];
                    break;
            }
        }

        if (string.IsNullOrEmpty(inputPath))
        {
            Console.Error.WriteLine("Uso: dotnet run -- <arquivo.cs> [-o <saida.go>] [--tokens]");
            return 1;
        }

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"Erro: arquivo '{inputPath}' não encontrado.");
            return 1;
        }

        string sourceCode = File.ReadAllText(inputPath, Encoding.UTF8);

        try
        {
            var lexer = new Lexer(sourceCode);
            var tokens = lexer.Tokenize();

            if (showTokens)
            {
                Console.WriteLine("=== TOKENS ===");
                foreach (var tok in tokens)
                    Console.WriteLine($"L{tok.Line}:C{tok.Column} {tok.Type} -> \"{tok.Value}\"");
                Console.WriteLine("==============\n");
            }

            var parser = new Parser(tokens);
            var ast = parser.Parse();

            var generator = new GoCodeGenerator();
            string goCode = generator.Generate(ast);

            if (!string.IsNullOrEmpty(outputPath))
            {
                File.WriteAllText(outputPath, goCode, Encoding.UTF8);
                Console.WriteLine($"Transpilação concluída com sucesso: {outputPath}");
            }
            else
            {
                Console.WriteLine(goCode);
            }

            return 0;
        }
        catch (Exception ex) when (ex is LexicalException or SyntaxException or CodeGenException)
        {
            Console.Error.WriteLine($"Erro de transpilação: {ex.Message}");
            return 1;
        }
    }
}
