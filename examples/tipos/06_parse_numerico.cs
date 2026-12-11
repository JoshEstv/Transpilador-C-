using System;
namespace Testes;
public static class Programa
{
    public static void Main()
    {
        float f = float.Parse("2");
        double d = double.Parse("3");
        int i = int.Parse("4");
        var inferido = float.Parse("5");
        Console.WriteLine(f + 0.5f);
        Console.WriteLine(d + i);
        Console.WriteLine(inferido + 0.5f);
    }
}
