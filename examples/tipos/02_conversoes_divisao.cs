using System;
namespace Testes;
public static class Programa
{
    public static void Main()
    {
        int a = 7;
        int b = 2;
        double c = a + 0.5;
        float f = b;
        double d = f;
        Console.WriteLine(a / b);
        Console.WriteLine(7 / 2);
        Console.WriteLine(7 / 2.0);
        double inteira = 7 / 2;
        Console.WriteLine(inteira);
        Console.WriteLine(c);
        Console.WriteLine(d);
        c = a;
        Console.WriteLine(c);
        Console.WriteLine(a < c + 1.0);
    }
}
