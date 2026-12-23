// Library and collections (probe B of the 0.10.1 analysis). Expected output in comments.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public class Player { public string Name = ""; public int Score; public Player(string n, int s) { Name = n; Score = s; } }

public class ProbeApp : SwitchApp
{
    public override void OnInit()
    {
        var p = new List<Player> { new Player("Ann", 30), new Player("Bob", 10), new Player("Cid", 20), new Player("Dan", 10) };
        Console.WriteLine("1 " + string.Join(",", p.OrderByDescending(x => x.Score).Take(2).Select(x => x.Name)) + " " + string.Join(",", p.Skip(1).Select(x => x.Name))
            + " " + p.Average(x => x.Score) + " " + p.First(x => x.Score == 10).Name + " " + (p.FirstOrDefault(x => x.Score > 99)?.Name ?? "none")); // 1 Ann,Cid Bob,Cid,Dan 17.5 Bob none
        Console.WriteLine("2 " + p.Count(x => x.Score == 10) + " " + p.Any(x => x.Name.StartsWith("C")) + " " + p.All(x => x.Score > 0) + " " + p.Sum(x => x.Score)
            + " " + string.Join(",", p.Select(x => x.Score).Distinct().OrderBy(x => x)) + " " + p.Max(x => x.Name.Length)); // 2 2 True True 70 10,20,30 3
        var byScore = p.ToDictionary(x => x.Name, x => x.Score);
        Console.WriteLine("3 " + byScore["Cid"] + " " + byScore.Count + " " + string.Join(",", p.Where((x, i) => i % 2 == 0).Select(x => x.Name)) + " " + p.Last().Name
            + " " + string.Join(",", p.Select((x, i) => i + x.Name)) + " " + p.Min(x => x.Score)); // 3 20 4 Ann,Cid Dan 0Ann,1Bob,2Cid,3Dan 10
        Console.WriteLine("4 " + string.Format("{0,5}|{1,-4}|{2:F1}", 42, "ab", 3.14159) + " " + "  x  ".Trim() + "|" + "x".PadLeft(3, '.') + " " + "a,b,,c".Split(',', StringSplitOptions.RemoveEmptyEntries).Length
            + " " + "Hello".Replace("l", "L") + " " + "hello world".ToUpper() + " " + string.Concat("a", "b", "c")); // 4    42|ab  |3.1 x|..x 3 HeLLo HELLO WORLD abc
        Console.WriteLine("5 " + "abc".Contains('b') + " " + "abc".EndsWith("bc") + " " + "a-b-c".LastIndexOf('-') + " " + "Hello".Substring(1, 3) + " " + "x".CompareTo("y") + " " + string.IsNullOrWhiteSpace(" ")
            + " " + "AbC".ToLowerInvariant() + " " + new string('*', 3) + " " + "abc".Reverse().Count() + " " + string.Join("", "abc".Reverse())); // 5 True True 3 ell -1 True abc *** 3 cba
        Console.WriteLine("6 " + Math.Clamp(15, 0, 10) + " " + Math.Pow(2, 10) + " " + Math.Sqrt(2).ToString("F3") + " " + Math.Abs(-5L) + " " + Math.Max(3.5, 2) + " " + Math.Floor(-2.5) + " " + Math.Ceiling(2.1)
            + " " + (int)Math.Round(2.6) + " " + Math.Sign(-3) + " " + (7 / 2) + " " + (7 % 3) + " " + (-7 / 2) + " " + (7.0 / 2)); // 6 10 1024 1.414 5 3.5 -3 3 3 -1 3 1 -3 3.5
        Console.WriteLine("7 " + int.Parse("42") + " " + double.Parse("2.5") + " " + int.TryParse("x", out var bad) + " " + bad + " " + long.MaxValue + " " + (byte)300 + " " + (int)3.99 + " " + (char)('a' + 1)
            + " " + 1.0 / 3 + " " + 0.1f + " " + 100000000.0 + " " + 1e-7); // 7 42 2.5 False 0 9223372036854775807 44 3 b 0.3333333333333333 0.1 100000000 1E-07
        var sb = new StringBuilder();
        for (int i = 0; i < 3; i++) sb.Append(i).Append(';');
        sb.AppendLine("end").AppendFormat("{0}-{1}", 1, 2);
        Console.WriteLine("8 " + sb.ToString().Replace("\n", "/") + " " + sb.Length); // 8 0;1;2;end/1-2 13
        var q = new Queue<int>(new[] { 1, 2, 3 });
        var st = new Stack<int>(new List<int> { 1, 2, 3 });
        var hs = new HashSet<int> { 1, 2, 3 };
        hs.IntersectWith(new[] { 2, 3, 4 });
        Console.WriteLine("9 " + q.Peek() + " " + st.Peek() + " " + q.Count + " " + string.Join(",", hs) + " " + hs.Contains(1) + " " + string.Join(",", q) + " " + string.Join(",", st)); // 9 1 3 3 2,3 False 1,2,3 3,2,1
        var d = new Dictionary<string, int>();
        d["x"] = 1; d["x"]++; d.TryAdd("y", 5); d.Remove("y");
        Console.WriteLine("10 " + d["x"] + " " + d.ContainsKey("y") + " " + d.Count + " " + d.Keys.First() + " " + d.Values.Sum()); // 10 2 False 1 x 2
        var arr = new[] { 5, 3, 8, 1 };
        Array.Sort(arr);
        Array.Reverse(arr);
        Console.WriteLine("11 " + string.Join(",", arr) + " " + Array.IndexOf(arr, 3) + " " + arr.Contains(8) + " " + arr.Sum() + " " + string.Join(",", arr.Take(2)) + " " + arr.Length); // 11 8,5,3,1 2 True 17 8,5 4
        var rnd = new Random(1);
        int r = rnd.Next(10, 20);
        Console.WriteLine("12 " + (r >= 10 && r < 20) + " " + (rnd.NextDouble() < 1.0)); // 12 True True
        var nested = new List<List<int>> { new List<int> { 1, 2 }, new List<int> { 3 } };
        Console.WriteLine("13 " + nested.Count + " " + nested[0][1] + " " + nested.Sum(l => l.Count) + " " + string.Join(",", nested.SelectMany(l => l))); // 13 2 2 3 1,2,3
        var tup = new List<(string, int)> { ("a", 2), ("b", 1) };
        tup.Sort((x, y) => x.Item2.CompareTo(y.Item2));
        Console.WriteLine("14 " + tup[0].Item1 + " " + tup.Count + " " + $"{tup[1].Item1}{tup[1].Item2}"); // 14 b 2 a2
        Console.WriteLine("15 " + $"{3.5:F2} {255:X} {0.25:P0} {1234567:N0} {DateTime.MinValue:yyyy}"); // 15 3.50 FF 25 % 1,234,567 0001
        Console.WriteLine("done");
    }
}
