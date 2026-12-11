using System;
namespace Testes;
public static class Programa
{
    static double Soma(double a, float b)
    {
        return a + b;
    }
    static double Ampliar(int n)
    {
        return n;
    }
    static void Main()
    {
        int n = 3;
        float f = 2.5f;
        Console.WriteLine(Soma(n, f));
        Console.WriteLine(Soma(b: n, a: f));
        Console.WriteLine(Ampliar(n));
    }
}
