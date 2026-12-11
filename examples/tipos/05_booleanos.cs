using System;
namespace Testes;
public static class Programa
{
    public static void Main()
    {
        bool ativo = true;
        Console.WriteLine(ativo);
        Console.WriteLine(!ativo);
        Console.WriteLine("Ativo: " + ativo);
        Console.WriteLine("Resultado: " + (2 < 3));
        Console.Write(ativo);
        Console.WriteLine();
    }
}
