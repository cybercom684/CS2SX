// ============================================================================
// CS2SX — Transpiler/Writers/CollectionModel.cs
//
// Walking any enumerable value in C, in .NET's enumeration order:
//
//   T[]                       CS2SX_ArrLen(a)          a[i]
//   List/HashSet/IEnumerable  a->count                 a->data[i]   (LINQ results are lists)
//   Queue<T>                  a->count                 a->data[(a->head + i) % a->capacity]
//   Stack<T>                  a->count                 a->data[a->count - 1 - i]   (top first)
//   string                    CS2SX_Str16Len(s)        CS2SX_Str16At(s, i)          (chars)
//
// Used where a collection is passed to something that takes "any IEnumerable<T>":
// new Queue<int>(array), set.UnionWith(list), string.Join(",", stack), a List
// parameter given an array.
// ============================================================================

using CS2SX.Core;
using Microsoft.CodeAnalysis;

namespace CS2SX.Transpiler.Writers;

public static class CollectionModel
{
    /// Count and i-th element of `src` (a plain C expression: evaluated more than
    /// once), with the element type; null when the type is not a supported enumerable.
    public static (string Count, Func<string, string> Item, ITypeSymbol Elem)? Iterate(ITypeSymbol? type, string src)
    {
        switch (type)
        {
            case IArrayTypeSymbol { Rank: 1 } a:
                return ($"CS2SX_ArrLen({src})", i => $"{src}[{i}]", a.ElementType);
            case INamedTypeSymbol { SpecialType: SpecialType.System_String } s:
                return ($"CS2SX_Str16Len({src})", i => $"CS2SX_Str16At({src}, {i})",
                        s.GetMembers("get_Chars").OfType<IMethodSymbol>().First().ReturnType);
            case INamedTypeSymbol { TypeArguments.Length: 1 } n when IsGenericCollectionNamespace(n):
                var elem = n.TypeArguments[0];
                var count = $"({src} ? {src}->count : 0)";
                return n.Name switch
                {
                    "Queue" => (count, i => $"{src}->data[({src}->head + ({i})) % {src}->capacity]", elem),
                    "Stack" => (count, i => $"{src}->data[{src}->count - 1 - ({i})]", elem),
                    "List" or "HashSet" or "IEnumerable" or "IList" or "IReadOnlyList" or "ICollection"
                        or "IReadOnlyCollection" or "IOrderedEnumerable" => (count, i => $"{src}->data[{i}]", elem),
                    _ => null,
                };
        }
        return null;
    }

    private static bool IsGenericCollectionNamespace(INamedTypeSymbol n) =>
        n.ContainingNamespace?.ToDisplayString() is "System.Collections.Generic" or "System.Linq";

    /// A new collection of the C type `prefix` (List_int, Queue_str, …) filled from
    /// `src` with `prefix_<add>`: ({ Queue_int* _cf = Queue_int_New(); … _cf; }).
    public static string? FillFrom(ITypeSymbol? srcType, string srcCode, string prefix, string add, TranspilerContext ctx)
    {
        var src = ctx.NextTmp("cfs");
        if (Iterate(srcType, src) is not { } it) return null;
        var dst = ctx.NextTmp("cf");
        var i = ctx.NextTmp("cfi");
        return $"({{ __auto_type {src} = ({srcCode}); {prefix}* {dst} = {prefix}_New(); "
             + $"for (int {i} = 0; {i} < {it.Count}; {i}++) {prefix}_{add}({dst}, {it.Item(i)}); {dst}; }})";
    }

    /// True for the generic collection interfaces a List stands for in C.
    public static bool IsEnumerableInterface(ITypeSymbol? t) =>
        t is INamedTypeSymbol { TypeKind: TypeKind.Interface, TypeArguments.Length: 1 } n
        && n.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic"
        && n.Name is "IEnumerable" or "IList" or "IReadOnlyList" or "ICollection" or "IReadOnlyCollection";

    /// True when the value is a List in C already (no conversion needed).
    public static bool IsListInC(ITypeSymbol? t) =>
        t is INamedTypeSymbol { TypeArguments.Length: 1 } n && IsGenericCollectionNamespace(n)
        && n.Name is "List" or "IEnumerable" or "IList" or "IReadOnlyList" or "ICollection" or "IReadOnlyCollection" or "IOrderedEnumerable";
}
