using System;
namespace Testes;
public static class Programa
{
    public static void Main()
    {
        int semUso = 99;
        var texto = "nao utilizado";
        int acumulador = 0;
        for (int i = 0; i < 3; i++)
        {
            acumulador = acumulador + i;
        }
        for (double d = 1; d < 3; d++)
        {
            Console.WriteLine(d + 0.5);
        }
        for (int naoUsado = 0; false; )
        {
        }
        Console.WriteLine(acumulador);
    }
}
