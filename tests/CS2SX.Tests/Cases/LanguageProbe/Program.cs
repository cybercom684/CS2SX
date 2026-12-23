// Everyday language features (probe A of the 0.10.1 analysis). Expected output in comments.
using System;
using System.Collections.Generic;
using System.Linq;

public enum Shape { Circle, Square, Triangle }
[Flags] public enum Access { None = 0, Read = 1, Write = 2, Exec = 4 }

public abstract record Animal(string Name) { public abstract string Sound(); }
public record Dog(string Name, int Age) : Animal(Name) { public override string Sound() => "Wuff"; }

public class GameOverException : Exception
{
    public int Score { get; }
    public GameOverException(int score) : base("Game over at " + score) { Score = score; }
}

public class Counter
{
    public event Action<int>? Changed;
    private int _v;
    public int Value { get => _v; private set { _v = value; Changed?.Invoke(_v); } }
    public void Inc() => Value++;
    public static Counter operator +(Counter c, int n) { for (int i = 0; i < n; i++) c.Inc(); return c; }
}

public struct Money : IComparable<Money>
{
    public long Cents;
    public Money(long c) { Cents = c; }
    public static Money operator +(Money a, Money b) => new Money(a.Cents + b.Cents);
    public static bool operator >(Money a, Money b) => a.Cents > b.Cents;
    public static bool operator <(Money a, Money b) => a.Cents < b.Cents;
    public int CompareTo(Money o) => Cents.CompareTo(o.Cents);
    public override string ToString() => (Cents / 100) + "." + (Cents % 100).ToString("D2");
}

public static class Ext
{
    public static string Twice(this string s) => s + s;
    public static int SumAll(this IEnumerable<int> xs) { int s = 0; foreach (var x in xs) s += x; return s; }
}

public class Res : IDisposable
{
    public static int Open;
    public Res() { Open++; }
    public void Dispose() { Open--; }
}

public class ProbeApp : SwitchApp
{
    static string Describe(object? o) => o switch
    {
        int i when i > 10 => "big " + i,
        int i => "int " + i,
        string s => "str " + s.Length,
        null => "null",
        _ => "other",
    };

    static (int min, int max) MinMax(int[] a) => (a.Min(), a.Max());

    static int Fib(int n) { int Go(int k) => k < 2 ? k : Go(k - 1) + Go(k - 2); return Go(n); }

    public override void OnInit()
    {
        Console.WriteLine("1 " + Describe(42) + "|" + Describe(3) + "|" + Describe("abc") + "|" + Describe(null) + "|" + Describe(2.5)); // 1 big 42|int 3|str 3|null|other
        var sh = Shape.Square;
        string label = sh switch { Shape.Circle => "rund", Shape.Square => "eckig", _ => "?" };
        Console.WriteLine("2 " + label + " " + (int)Shape.Triangle + " " + Enum.GetValues<Shape>().Length); // 2 eckig 2 3
        var acc = Access.Read | Access.Write;
        Console.WriteLine("3 " + acc + " " + acc.HasFlag(Access.Write) + " " + ((acc & Access.Exec) == 0)); // 3 Read, Write True True
        Animal a = new Dog("Bello", 3);
        var dg = (Dog)a;
        var d2 = dg with { Age = 4 };
        Console.WriteLine("4 " + a.Sound() + " " + d2.Age + " " + (d2 == new Dog("Bello", 4)) + " " + d2); // 4 Wuff 4 True Dog { Name = Bello, Age = 4 }
        try { throw new GameOverException(99); }
        catch (GameOverException e) when (e.Score > 50) { Console.WriteLine("5 " + e.Message + " " + e.Score); } // 5 Game over at 99 99
        int fin = 0;
        try { try { throw new InvalidOperationException("x"); } finally { fin++; } }
        catch (InvalidOperationException) { fin += 10; }
        Console.WriteLine("6 " + fin); // 6 11
        var c = new Counter(); int seen = 0;
        c.Changed += v => seen += v;
        c += 3;
        Console.WriteLine("7 " + c.Value + " " + seen); // 7 3 6
        var m = new Money(150) + new Money(275);
        var list = new List<Money> { new Money(5), m, new Money(100) };
        list.Sort();
        Console.WriteLine("8 " + m + " " + (m > new Money(400)) + " " + list[0] + " " + list[2]); // 8 4.25 True 0.05 4.25
        var (lo, hi) = MinMax(new[] { 4, 9, 1 });
        Console.WriteLine("9 " + lo + " " + hi + " " + Fib(10) + " " + "ab".Twice() + " " + new[] { 1, 2, 3 }.SumAll()); // 9 1 9 55 abab 6
        using (var r = new Res()) { Console.Write("10 " + Res.Open); }
        Console.WriteLine(" " + Res.Open); // 10 1 0
        string? maybe = null;
        Console.WriteLine("11 " + (maybe?.Length ?? -1) + " " + (maybe is null) + " " + (maybe is not null)); // 11 -1 True False
        var dict = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
        foreach (var (k, v) in dict) Console.Write(k + v);
        Console.WriteLine(" 12"); // a1b2 12
        string cmd = "stop";
        switch (cmd) { case "go": Console.WriteLine("13 go"); break; case "stop": case "halt": Console.WriteLine("13 stop"); break; default: Console.WriteLine("13 ?"); break; } // 13 stop
        int[,] grid = new int[2, 3];
        grid[1, 2] = 7;
        Console.WriteLine("14 " + grid[1, 2] + " " + grid.GetLength(0) + " " + grid.GetLength(1) + " " + grid.Length); // 14 7 2 3 6
        Func<int, Func<int, int>> adder = x => y => x + y;
        Console.WriteLine("15 " + adder(3)(4)); // 15 7
        Console.WriteLine("done");
    }
}
