using System;
namespace ExemplosOrigem;
public static class Exemplo
{
    private static int Soma(int a, int b)
    {
        return a + b;
    }
    public static void Executar()
    {
        Console.WriteLine(Soma(10, 20));
    }
}
