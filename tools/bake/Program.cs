using System;
using System.Linq;

static class Program
{
    static int Main(string[] a)
    {
        if (a.Length < 2) { Console.WriteLine("use tools/peek.sh or tools/bake.sh"); return 2; }
        var rest = a.Skip(2).ToArray();
        return a[1] switch { "peek" => Peek.Run(a[0], rest), "bake" => Bake.Run(a[0], rest), _ => 2 };
    }
}
