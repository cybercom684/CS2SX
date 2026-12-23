using CS2SX.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using CS2SX.Transpiler.Writers;

namespace CS2SX.Transpiler.Handlers;

/// <summary>
/// Handles Stack&lt;T&gt;, Queue&lt;T&gt;, and HashSet&lt;T&gt; method calls.
///
/// Stack:
///   Push(x)       → Stack_T_Push(s, x)
///   Pop()         → Stack_T_Pop(s)
///   Peek()        → Stack_T_Peek(s)
///   Clear()       → Stack_T_Clear(s)
///   Count         → (property) s->count
///
/// Queue:
///   Enqueue(x)    → Queue_T_Enqueue(q, x)
///   Dequeue()     → Queue_T_Dequeue(q)
///   Peek()        → Queue_T_Peek(q)
///   Clear()       → Queue_T_Clear(q)
///   Count         → (property) q->count
///
/// HashSet:
///   Add(x)        → HashSet_T_Add(h, x)
///   Contains(x)   → HashSet_T_Contains(h, x)
///   Remove(x)     → HashSet_T_Remove(h, x)
///   Clear()       → HashSet_T_Clear(h)
///   Count         → (property) h->count
/// </summary>
public sealed class StackQueueHandler : InvocationHandlerBase
{
    private static readonly HashSet<string> s_stackMethods = new(StringComparer.Ordinal)
        { "Push", "Pop", "Peek", "Clear", "TryPop", "TryPeek" };

    private static readonly HashSet<string> s_queueMethods = new(StringComparer.Ordinal)
        { "Enqueue", "Dequeue", "Peek", "Clear", "TryDequeue", "TryPeek" };

    private static readonly HashSet<string> s_hashSetMethods = new(StringComparer.Ordinal)
        { "Add", "Contains", "Remove", "Clear", "UnionWith", "IntersectWith", "ExceptWith" };

    public override bool TryHandle(InvocationExpressionSyntax inv, string calleeStr,
        List<string> args, TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr, out string result)
    {
        if (inv.Expression is not MemberAccessExpressionSyntax mem)
            return NotHandled(out result);

        var method = mem.Name.Identifier.Text;
        var rawReceiver = mem.Expression.ToString();
        var receiverKey = rawReceiver.TrimStart('_');

        string? collType = null;
        ctx.LocalTypes.TryGetValue(rawReceiver, out collType);
        if (collType == null) ctx.FieldTypes.TryGetValue(receiverKey, out collType);
        if (collType == null) collType = ctx.GetSemanticType(mem.Expression);

        if (collType == null) return NotHandled(out result);

        // TryPop(out _) / TryDequeue(out _): no target to store the item into.
        if (method.StartsWith("Try", StringComparison.Ordinal) && inv.ArgumentList.Arguments.Count == 1
            && inv.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax { Identifier.Text: "_" }
                or DeclarationExpressionSyntax { Designation: DiscardDesignationSyntax })
            args = new List<string>();

        // NOTE: writeExpr(mem.Expression) is intentionally deferred into each branch below.
        // Evaluating it here unconditionally would cause side effects (e.g. Stack.Pop() called
        // multiple times) when the handler is tried for non-matching types like IScreen.

        // ── Stack<T> ──────────────────────────────────────────────────────────
        if (TypeRegistry.IsStack(collType) && s_stackMethods.Contains(method))
        {
            var objStr = writeExpr(mem.Expression);
            var inner = TypeRegistry.GetStackInnerType(collType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            var prefix = "Stack_" + cInner;
            // Pop/Peek on an empty stack throw InvalidOperationException in the runtime.
            result = method switch
            {
                "Push"  => prefix + "_Push(" + objStr + ", " + JoinArgs(args) + ")",
                "Pop"   => prefix + "_Pop(" + objStr + ")",
                "Peek"  => prefix + "_Peek(" + objStr + ")",
                "Clear" => prefix + "_Clear(" + objStr + ")",
                "TryPop" => TryTake(prefix + "_Pop", objStr, args),
                "TryPeek" => TryTake(prefix + "_Peek", objStr, args),
                _       => objStr + "->" + method + "()"
            };
            return true;
        }

        // ── Queue<T> ──────────────────────────────────────────────────────────
        if (TypeRegistry.IsQueue(collType) && s_queueMethods.Contains(method))
        {
            var objStr = writeExpr(mem.Expression);
            var inner = TypeRegistry.GetQueueInnerType(collType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            var prefix = "Queue_" + cInner;
            // Dequeue/Peek on an empty queue throw InvalidOperationException in the runtime.
            result = method switch
            {
                "Enqueue" => prefix + "_Enqueue(" + objStr + ", " + JoinArgs(args) + ")",
                "Dequeue" => prefix + "_Dequeue(" + objStr + ")",
                "Peek"    => prefix + "_Peek("    + objStr + ")",
                "Clear"   => prefix + "_Clear("   + objStr + ")",
                "TryDequeue" => TryTake(prefix + "_Dequeue", objStr, args),
                "TryPeek" => TryTake(prefix + "_Peek", objStr, args),
                _         => objStr + "->" + method + "()"
            };
            return true;
        }

        // ── HashSet<T> ────────────────────────────────────────────────────────
        if (TypeRegistry.IsHashSet(collType) && s_hashSetMethods.Contains(method))
        {
            var objStr = writeExpr(mem.Expression);
            var inner = TypeRegistry.GetHashSetInnerType(collType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            var prefix = "HashSet_" + cInner;
            result = method switch
            {
                "Add"           => prefix + "_Add("          + objStr + ", " + JoinArgs(args) + ")",
                "Contains"      => prefix + "_Contains("     + objStr + ", " + JoinArgs(args) + ")",
                "Remove"        => prefix + "_Remove("       + objStr + ", " + JoinArgs(args) + ")",
                "Clear"         => prefix + "_Clear("        + objStr + ")",
                "UnionWith"     => prefix + "_UnionWith("    + objStr + ", " + SetArg(inv, args, prefix, ctx) + ")",
                "IntersectWith" => prefix + "_IntersectWith("+ objStr + ", " + SetArg(inv, args, prefix, ctx) + ")",
                "ExceptWith"    => prefix + "_ExceptWith("   + objStr + ", " + SetArg(inv, args, prefix, ctx) + ")",
                _               => objStr + "->" + method + "()"
            };
            return true;
        }

        return NotHandled(out result);
    }

    /// The argument of UnionWith/IntersectWith/ExceptWith as a HashSet: an array, list
    /// or other collection is copied into a temporary set first.
    private static string SetArg(InvocationExpressionSyntax inv, List<string> args, string prefix, TranspilerContext ctx)
    {
        var a = JoinArgs(args);
        if (inv.ArgumentList.Arguments.Count != 1) return a;
        var t = ctx.SemanticModel?.GetTypeInfo(inv.ArgumentList.Arguments[0].Expression).Type;
        if (t is INamedTypeSymbol { Name: "HashSet" }) return a;
        return CollectionModel.FillFrom(t, a, prefix, "Add", ctx) ?? a;
    }

    /// TryPop / TryPeek / TryDequeue(out x): false on an empty collection, else x = the item.
    private static string TryTake(string take, string obj, List<string> args) =>
        "({ __auto_type _tc = (" + obj + "); int _tok = _tc && _tc->count > 0; "
        + (args.Count > 0 ? "if (_tok) *(" + args[0] + ") = " + take + "(_tc); " : "if (_tok) (void)" + take + "(_tc); ")
        + "_tok; })";
}
