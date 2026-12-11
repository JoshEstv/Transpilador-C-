using System;
namespace Testes;
public static class Programa
{
    public static void Main()
    {
        float f = 5.5f;
        double d = 5.5;
        int n = 7;
        Console.WriteLine(f % 2);
        Console.WriteLine(d % 2);
        Console.WriteLine(-n % 3);
        Console.WriteLine(-(-n));
        var a = 2.5f;
        var b = a + 1;
        Console.WriteLine(b);
    }
}
