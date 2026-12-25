// Arrays are reference-counted like lists: a new array belongs to the frame, whatever
// keeps it (field, record, struct, closure, interface property, other array, static)
// holds a reference, and an array gives up its elements (objects, strings) when it dies.
// Strings written into an array are the array's own copies.
using System;
using System.Collections.Generic;
using System.Linq;

public class Item { public string Name; public Item(string n) { Name = n; } }
public record Rec(int[] Data, string[] Names);
public struct Bag { public int[] Vals; public string Tag; }
public interface IHas { int[] Data { get; set; } }
public class Has : IHas { public int[] Data { get; set; } = new int[0]; }
public class Node { public Node[] Kids = new Node[2]; public int V; }

public class ArrayMemoryApp : SwitchApp
{
    Item[] _items = new Item[] { new Item("a"), new Item("b") };
    string[] _names = new string[3];
    int[][] _jag = new int[2][];
    static int[] s_arr = new int[4];

    Func<int> _f;
    Rec _rec;
    Bag _bag;
    IHas _has = new Has();
    string[] _parts;
    Item[] _copy = new Item[2];
    int[] _grow = new int[1];
    static int n = 3;
    int _frame;
    long _a, _b;

    static int[] Make(int k) { var a = new int[k]; a[0] = k; return a; }
    static int Sum(params int[] xs) { int s = 0; foreach (var x in xs) s += x; return s; }
    static string[] Keep;
    static void Store(params string[] xs) { Keep = xs; }

    public override void OnInit()
    {
        var x = new Item("x");
        _items = new[] { x, new Item("y") };
        _names[0] = "lit"; _names[1] = "a" + n; _names[2] = string.Concat("b", n.ToString());
        _jag[0] = new int[n];
        _jag[1] = Make(2);
        s_arr = Make(n);

        var loc = Make(7);
        _f = () => loc.Length;
        _rec = new Rec(Make(4), new[] { "q", "r" + n });
        _bag.Vals = Make(6); _bag.Tag = "t";
        _has.Data = Make(8);
        _parts = "a,b,c".Split(',');
        Array.Copy(_items, _copy, 2);
        Array.Resize(ref _grow, 9);
        Array.Resize(ref s_arr, 10);
        Store("p" + n, "q");
        var ring = new Node(); ring.Kids[0] = new Node(); ring.Kids[0].Kids[0] = ring;
    }

    void Op(int ph)
    {
        switch (ph)
        {
            case 0: { var a = new int[n]; sink += a.Length; break; }
            case 1: { var a = Make(n); sink += a.Length; break; }
            case 2: { _jag[0] = new int[n]; sink += _jag[0].Length; break; }
            case 3: { var s = new string[n]; s[0] = "x" + n; sink += s[0].Length; break; }
            case 4: { var parts = "a,b,c".Split(','); sink += parts.Length; break; }
            case 5: { var c = "abc".ToCharArray(); sink += c.Length; break; }
            case 6: { var l = new List<string> { "a", "b" }; var a = l.ToArray(); sink += a.Length; break; }
            case 7: { var a = new[] { new Item("i"), new Item("j") }; sink += a.Length; break; }
            case 8: { _items = new[] { new Item("z"), _items[0] }; sink += _items.Length; break; }
            case 9: { sink += "abc".Reverse().Count(); break; }
            case 10: { var a = new int[] { 3, 1, 2 }.Where(v => v > 1).ToArray(); sink += a.Length; break; }
            case 11: { sink += Sum(1, 2, 3); break; }
            case 12: { var a = new Item[3]; Array.Fill(a, new Item("f")); Array.Clear(a, 0, 1); sink += a.Length; break; }
            case 13: { _parts = "x,y".Split(','); sink += _parts.Length; break; }
            case 14: { var r = new Node(); r.Kids[0] = new Node(); r.Kids[0].Kids[1] = r; sink += 1; break; }
        }
    }
    static int sink;

    public override void OnFrame()
    {
        _frame++;
        if (_frame == 3)
        {
            Console.WriteLine(_items.Length + " " + _items[0].Name + _items[1].Name + " " + string.Join("|", _names) + " " + _jag[1][0]
                + " " + s_arr.Length + " " + s_arr[0] + " " + _f() + " " + _rec.Data[0] + _rec.Names[1]
                + " " + _bag.Vals[0] + _bag.Tag + " " + _has.Data[0] + " " + string.Join("", _parts) + " " + _copy[1].Name
                + " " + _grow.Length + " " + string.Join("", Keep));
        }
        int ph = (_frame - 10) / 40, off = (_frame - 10) % 40;
        if (_frame < 10) return;
        if (ph > 14) { if (_frame == 10 + 15 * 40) Console.WriteLine("done " + (sink != 0) + " " + _items[1].Name + " " + string.Join("", _parts)); return; }
        for (int j = 0; j < 20; j++) Op(ph);
        if (off == 5) _a = GC.GetTotalMemory(false);
        if (off == 22) _b = GC.GetTotalMemory(false);
        if (off == 39)
        {
            // Bytes per call in two windows: a leak grows in both.
            long x = (_b - _a) / 340, y = (GC.GetTotalMemory(false) - _b) / 340;
            Console.WriteLine((x >= 4 && y >= 4 ? "leak " : "stable ") + ph);
        }
    }
}
