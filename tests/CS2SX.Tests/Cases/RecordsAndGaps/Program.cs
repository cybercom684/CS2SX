using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Records with inheritance / in object / with on expressions, class operators and
// property ++, nested lists, collection constructors, generic interfaces implemented by
// generic classes, computed static readonly, List<DateTime>, DateTime?, directory
// listings with more than 64 entries and patterns. Expected output in comments.
public abstract record Animal(string Name) { public abstract string Sound(); }
public record Dog(string Name, int Age) : Animal(Name) { public override string Sound() => "Wuff"; }
public record Cat(string Name) : Animal(Name) { public override string Sound() => "Miau"; }
public record Point(int X, int Y);
public record Tag(string Label);

public class Counter
{
    public int Value { get; private set; }
    public void Hit() { Value++; ++Value; }
    public static Counter operator +(Counter c, int n) { var r = new Counter(); r.Value = c.Value + n; return r; }
}

public interface IRepo<T> { void Put(T item); T Get(int i); int Count { get; } }
public class Repo<T> : IRepo<T> { private List<T> _l = new List<T>(); public void Put(T x) => _l.Add(x); public T Get(int i) => _l[i]; public int Count => _l.Count; }

public static class Cfg
{
    static int calls;
    static int Compute() { calls++; return 40 + calls; }
    public static readonly int Max = Compute();
    public static readonly string Name = "N" + Compute();
    public static int Calls => calls;
}

public class RecordsAndGapsApp : SwitchApp
{
    static Point Make() => new Point(1, 2);
    static string Describe(object o) => o switch
    {
        Dog { Age: > 5 } d => "old dog " + d.Name,
        Dog d => "dog " + d.Name,
        Tag t => "tag " + t.Label,
        _ => "other",
    };
    static int Total(IRepo<int> r) { int s = 0; for (int i = 0; i < r.Count; i++) s += r.Get(i); return s; }

    public override void OnInit()
    {
        Animal a = new Dog("Bello", 4);
        var d2 = (Dog)a with { Age = 3 };
        Console.WriteLine("1 " + a.Sound() + " " + ((Dog)a).Age + " " + (a == new Dog("Bello", 4)) + " " + a + " " + d2); // 1 Wuff 4 True Dog { Name = Bello, Age = 4 } Dog { Name = Bello, Age = 3 }
        Animal c = new Cat("Tom");
        Console.WriteLine("2 " + c.Sound() + " " + (c is Cat) + " " + (c is Dog) + " " + (c == new Cat("Tom"))); // 2 Miau True False True
        Console.WriteLine("3 " + Describe(new Dog("Rex", 9)) + "|" + Describe(new Dog("Fipps", 2)) + "|" + Describe(new Tag("x")) + "|" + Describe(5)); // 3 old dog Rex|dog Fipps|tag x|other
        var p = Make() with { Y = 9 };
        var (px, py) = p;
        Console.WriteLine("4 " + p + " " + px + py + " " + (p == new Point(1, 9))); // 4 Point { X = 1, Y = 9 } 19 True
        object o = new Tag("b");
        var objs = new List<object> { new Dog("L", 1), new Point(3, 4) };
        Console.WriteLine("5 " + o + " " + (o is Tag) + " " + objs[0] + " " + objs[1]); // 5 Tag { Label = b } True Dog { Name = L, Age = 1 } Point { X = 3, Y = 4 }
        var cnt = new Counter(); cnt.Hit(); cnt += 2;
        Console.WriteLine("6 " + cnt.Value); // 6 4

        var grid = new List<List<int>> { new List<int> { 1, 2 }, new List<int> { 3 } };
        grid[1].Add(4);
        var hits = new Dictionary<string, int> { ["x"] = 1 };
        hits["x"]++; hits["x"] += 5;
        var q = new Queue<int>(new[] { 1, 2, 3 });
        var st = new Stack<int>(new List<int> { 1, 2 });
        var hs = new HashSet<int>(new[] { 3, 1, 3 });
        hs.UnionWith(new List<int> { 5 });
        Console.WriteLine("7 " + grid.Count + grid[1].Count + grid[1][1] + " " + hits["x"] + " " + string.Join(",", q) + " " + string.Join(",", st) + " " + hs.Count + " " + string.Join(",", hs.OrderBy(x => x))); // 7 224 7 1,2,3 2,1 3 1,3,5

        IRepo<int> r = new Repo<int>(); r.Put(4); r.Put(5);
        var sr = new Repo<string>(); sr.Put("x");
        IRepo<string> si = sr;
        Console.WriteLine("8 " + r.Count + " " + Total(r) + " " + si.Get(0) + " " + sr.Count); // 8 2 9 x 1
        Console.WriteLine("9 " + Cfg.Max + " " + Cfg.Max + " " + Cfg.Name + " " + Cfg.Calls); // 9 41 41 N42 2

        var days = new List<DateTime> { new DateTime(2024, 1, 3), new DateTime(2024, 1, 1) };
        days.Add(new DateTime(2024, 1, 2));
        DateTime? none = null;
        DateTime? some = new DateTime(2024, 5, 6);
        var spans = new List<TimeSpan> { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(1) };
        Console.WriteLine("10 " + days.Count + " " + days.Min().Day + " " + days.Contains(new DateTime(2024, 1, 1)) + " " + none.HasValue + " " + some.Value.Month + " " + (none ?? new DateTime(2000, 1, 1)).Year
            + " " + spans.Contains(TimeSpan.FromSeconds(1)) + " " + string.Join(",", days.OrderBy(x => x).Select(x => x.Day))); // 10 3 1 True False 5 2000 True 1,2,3

        Directory.CreateDirectory("sdmc:/cs2sx_dirtest");
        for (int i = 0; i < 70; i++) File.WriteAllText("sdmc:/cs2sx_dirtest/f" + i + (i % 2 == 0 ? ".nro" : ".txt"), "x");
        Console.WriteLine("11 " + Directory.GetFiles("sdmc:/cs2sx_dirtest").Length + " " + Directory.GetFiles("sdmc:/cs2sx_dirtest", "*.NRO").Length + " " + Directory.GetFiles("sdmc:/cs2sx_dirtest", "f1?.txt").Length); // 11 70 35 5
        foreach (var f in Directory.GetFiles("sdmc:/cs2sx_dirtest")) File.Delete(f);
        Directory.Delete("sdmc:/cs2sx_dirtest");
        Console.WriteLine("done");
    }
}
