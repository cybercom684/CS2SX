// ============================================================================
// CS2SX — Transpiler/Handlers/LinqHandler.cs
//
// Transpiles common LINQ method-chain calls to C equivalents using the
// existing List_T / Dict macros and inline loops.
//
// Supported:
//   .Where(pred)        → filtered List_T_New + loop
//   .Select(proj)       → projected List_T_New + loop
//   .First(pred?)       → loop returning first match (or list[0])
//   .FirstOrDefault()   → same but returns 0/NULL on empty
//   .Last()             → last element
//   .Any(pred?)         → loop returning 1/0
//   .All(pred)          → loop returning 1/0
//   .Count(pred?)       → loop counting matches
//   .Sum(proj?)         → loop summing (optional projector lambda)
//   .Min(proj?) / .Max(proj?) → loop finding min/max (optional projector)
//   .Average(proj?)     → loop averaging (optional projector)
//   .Aggregate(seed, func) → loop folding with accumulator
//   .ToList()           → copy
//   .OrderBy(key)       → insertion-sort copy
//   .Contains(val)      → List_T_Contains / string search
//   .Distinct()         → filtered copy removing duplicates
//   .Skip(n) / .Take(n) → sliced copy
//   .Concat(other)      → merged copy
//   .Reverse()          → reversed copy
// ============================================================================

using CS2SX.Core;
using CS2SX.Transpiler.Writers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CS2SX.Transpiler.Handlers;

public sealed class LinqHandler : InvocationHandlerBase
{
    /// Where((x, i) => …) / Select((x, i) => …): ", i" for a lambda that takes the index.
    private static string IndexArg(LambdaExpressionSyntax? lambda, string idxVar) =>
        lambda is ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 2 } ? ", " + idxVar : "";

    private static readonly HashSet<string> s_linqMethods = new(StringComparer.Ordinal)
    {
        "Where", "Select", "First", "FirstOrDefault", "Last", "LastOrDefault",
        "Any", "All", "Count", "Sum", "Min", "Max", "ToList", "ToArray",
        "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending",
        "Contains", "Distinct", "Skip", "Take", "Concat", "Reverse",
        "Single", "SingleOrDefault", "ElementAt", "ElementAtOrDefault",
        "Average", "Aggregate",
        "ToDictionary", "ToHashSet", "GroupBy", "Zip",
        "TakeWhile", "SkipWhile", "SelectMany",
        "Except", "Intersect", "Union",
        "Join", "OfType", "Cast",
        "DefaultIfEmpty",
    };

    public override bool TryHandle(InvocationExpressionSyntax inv, string calleeStr,
        List<string> args, TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr, out string result)
    {
        // ── Statische Enumerable.*-Methoden ──────────────────────────────────────
        if (calleeStr == "Enumerable.Range")
        {
            var start = args.Count > 0 ? args[0] : "0";
            var count = args.Count > 1 ? args[1] : "0";
            var outVar = ctx.NextTmp("range");
            var idxVar = ctx.NextTmp("ri");
            ctx.WriteLine($"List_int* {outVar} = List_int_New();");
            ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {count}; {idxVar}++)");
            ctx.WriteLine($"    List_int_Add({outVar}, ({start}) + {idxVar});");
            ctx.LocalTypes[outVar] = "List<int>";
            result = outVar;
            return true;
        }

        if (calleeStr == "Enumerable.Repeat")
        {
            var elem = args.Count > 0 ? args[0] : "0";
            var count = args.Count > 1 ? args[1] : "0";
            // Infer element type from the first argument syntax node
            string elemCs = "int";
            if (inv.ArgumentList.Arguments.Count > 0)
                elemCs = TypeInferrer.InferCSharpType(inv.ArgumentList.Arguments[0].Expression, ctx);
            var cElemType = elemCs == "string" ? "str" : TypeRegistry.MapType(elemCs);
            var outVar = ctx.NextTmp("rep");
            var idxVar = ctx.NextTmp("repi");
            ctx.WriteLine($"List_{cElemType}* {outVar} = List_{cElemType}_New();");
            ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {count}; {idxVar}++)");
            ctx.WriteLine($"    List_{cElemType}_Add({outVar}, {elem});");
            ctx.LocalTypes[outVar] = "List<" + elemCs + ">";
            result = outVar;
            return true;
        }

        if (calleeStr == "Enumerable.Empty")
        {
            // Enumerable.Empty<T>() — Typ aus dem Generic-Argument ableiten
            string elemCs = "int";
            if (inv.Expression is MemberAccessExpressionSyntax emptyMem
                && emptyMem.Name is GenericNameSyntax emptyGeneric
                && emptyGeneric.TypeArgumentList.Arguments.Count > 0)
            {
                elemCs = emptyGeneric.TypeArgumentList.Arguments[0].ToString().Trim();
                if (elemCs.EndsWith("?")) elemCs = elemCs[..^1];
            }
            var cEmptyType = elemCs == "string" ? "str" : TypeRegistry.MapType(elemCs);
            var outVar = ctx.NextTmp("empty");
            ctx.WriteLine($"List_{cEmptyType}* {outVar} = List_{cEmptyType}_New();");
            ctx.LocalTypes[outVar] = "List<" + elemCs + ">";
            result = outVar;
            return true;
        }

        if (inv.Expression is not MemberAccessExpressionSyntax mem
            || !s_linqMethods.Contains(mem.Name.Identifier.Text))
            return NotHandled(out result);

        var methodName = mem.Name.Identifier.Text;
        var sourceRaw = mem.Expression.ToString();
        var sourceKey = sourceRaw.TrimStart('_');

        // Resolve source type — with SemanticModel fallback
        string? colType = null;
        ctx.LocalTypes.TryGetValue(sourceRaw, out colType);
        if (colType == null) ctx.FieldTypes.TryGetValue(sourceKey, out colType);

        if (colType == null && ctx.SemanticModel != null)
        {
            try
            {
                // The receiver's own type: an extension call converts it to IEnumerable<T>,
                // which would make an array (arr.Where(…), list.ToArray().Where(…)) a list.
                var typeInfo = ctx.SemanticModel.GetTypeInfo(mem.Expression);
                var sym = typeInfo.Type is IArrayTypeSymbol or { SpecialType: SpecialType.System_String }
                    ? typeInfo.Type : typeInfo.ConvertedType ?? typeInfo.Type;
                if (sym != null && sym is not Microsoft.CodeAnalysis.IErrorTypeSymbol)
                    colType = TranspilerContext.FormatTypeSymbol(sym);
            }
            catch { }
        }

        // NOTE: writeExpr(mem.Expression) is deferred to avoid side effects (e.g. Stack.Pop()
        // called prematurely). For chained LINQ (inner temp var lookup) we evaluate lazily below.
        string? sourceExpr = null;

        // Chained LINQ: inner call creates a temp var (e.g. _where_0); look it up by generated name
        // We must evaluate the receiver to get the temp var name, but only when type is still unknown.
        if (colType == null)
        {
            sourceExpr = writeExpr(mem.Expression);
            ctx.LocalTypes.TryGetValue(sourceExpr, out colType);
        }

        // "hello".Count(c => …), "abc".Reverse(): LINQ over a string walks its chars.
        if (colType == "string" && ctx.SemanticModel?.GetSymbolInfo(inv).Symbol is IMethodSymbol { IsExtensionMethod: true } strExt
            && strExt.ContainingType?.ToDisplayString() == "System.Linq.Enumerable")
        {
            var chars = ctx.NextTmp("chars");
            ctx.WriteLine($"uint16_t* {chars} = CS2SX_Str16ToArray({writeExpr(mem.Expression)});");
            sourceExpr = chars;
            colType = "char[]";
        }

        // HashSet / Queue / Stack as a LINQ source: copied into a list once, in .NET's
        // enumeration order (Queue front first, Stack top first).
        if (colType != null && ctx.SemanticModel?.GetTypeInfo(mem.Expression).Type is INamedTypeSymbol
                { Name: "HashSet" or "Queue" or "Stack", TypeArguments.Length: 1 } setType
            && ctx.SemanticModel.GetSymbolInfo(inv).Symbol is IMethodSymbol { IsExtensionMethod: true } setExt
            && setExt.ContainingType?.ToDisplayString() == "System.Linq.Enumerable")
        {
            var elemCs = TranspilerContext.FormatTypeSymbol(setType.TypeArguments[0]);
            var prefix = "List_" + TypeRegistry.ListElementName(elemCs);
            var fill = CollectionModel.FillFrom(setType, sourceExpr ?? writeExpr(mem.Expression), prefix, "Add", ctx);
            if (fill != null)
            {
                var src = ctx.NextTmp("setsrc");
                ctx.WriteLine($"{prefix}* {src} = {fill};");
                colType = "List<" + elemCs + ">";
                ctx.LocalTypes[src] = colType;
                sourceExpr = src;
            }
        }

        if (colType == null || (!TypeRegistry.IsList(colType) && !colType.EndsWith("[]")))
            return NotHandled(out result);

        // Evaluate receiver now that we know this is a valid LINQ source
        sourceExpr ??= writeExpr(mem.Expression);

        var inner = TypeRegistry.IsList(colType)
            ? TypeRegistry.GetListInnerType(colType) ?? "int"
            : colType[..^2].Trim();
        var cInner = TypeRegistry.ListElementName(inner);
        var cInnerType = inner == "string" ? "const char*" : TypeRegistry.MapType(inner);
        var isPrim = TypeRegistry.IsPrimitive(inner) || TypeRegistry.IsUserDefinedEnum(inner)   // enums and structs are values
                  || TypeRegistry.IsUserStruct(inner);
        var isStructElem = TypeRegistry.IsUserStruct(inner);
        var elemPtr = (isPrim || inner == "string" || cInnerType.EndsWith("*")) ? "" : "*";

        // A list a call returns (list.Sum(x => …) on GetItems()): evaluated once, not
        // on every pass of the loop the operators below write.
        // An array expression (new[] { 1, 2 }.Distinct(), GetScores().Where(…)) likewise:
        // the loops below read it many times.
        bool simpleSource = System.Text.RegularExpressions.Regex.IsMatch(sourceExpr, @"^[A-Za-z_][A-Za-z0-9_]*$");
        if (colType.EndsWith("[]") && !simpleSource
            && mem.Expression is InvocationExpressionSyntax or ArrayCreationExpressionSyntax
                or ImplicitArrayCreationExpressionSyntax or CollectionExpressionSyntax)
        {
            var src = ctx.NextTmp("src");
            ctx.WriteLine($"__auto_type {src} = {sourceExpr};");
            ctx.LocalTypes[src] = colType;
            sourceExpr = src;
        }
        else if (TypeRegistry.IsList(colType) && mem.Expression is InvocationExpressionSyntax or ObjectCreationExpressionSyntax
            && !simpleSource
            && (inv.ArgumentList.Arguments.Count > 0 || methodName is "Sum" or "Min" or "Max" or "Average"))
        {
            var src = ctx.NextTmp("src");
            ctx.WriteLine($"__auto_type {src} = {sourceExpr};");
            ctx.LocalTypes[src] = colType;
            sourceExpr = src;
        }

        var listGet = TypeRegistry.IsList(colType)
            ? $"List_{cInner}_Get({sourceExpr}, _idx)"
            : sourceExpr + "[_idx]";

        // Array length: consult ctx.ArrayLengths first, sizeof only for stack arrays
        string listCount;
        if (TypeRegistry.IsList(colType))
        {
            listCount = sourceExpr + "->count";
        }
        else if (ctx.ArrayLengths.TryGetValue(sourceRaw, out var knownLen)
              || ctx.ArrayLengths.TryGetValue(sourceKey, out knownLen))
        {
            listCount = knownLen;
        }
        else
        {
            // Header arrays (heap and CS2SX_ARR_LOCAL) carry their length.
            listCount = $"CS2SX_ArrLen({sourceExpr})";
        }

        // Lambda / predicate arg
        LambdaExpressionSyntax? lambdaArg = null;
        if (inv.ArgumentList.Arguments.Count > 0
            && inv.ArgumentList.Arguments[0].Expression is LambdaExpressionSyntax lam)
            lambdaArg = lam;

        // Shared helper to create a lifted lambda
        LambdaLifter MakeLifter() {
            var lifter = new LambdaLifter(ctx, new ExpressionWriter(ctx));
            lifter.SetStatementWriter(new StatementWriter(ctx, new ExpressionWriter(ctx)));
            return lifter;
        }

        // Infer a lambda body's C# type with the parameter bound to the element
        // type, so member access on the parameter (e.g. p => p.Name) resolves to
        // the real member type instead of the `int` fallback.
        string InferLambdaBody(LambdaExpressionSyntax? lam, string elemCs)
        {
            if (lam == null) return "int";
            string? pName = null;
            SyntaxNode? body = null;
            if (lam is SimpleLambdaExpressionSyntax s)
            { pName = s.Parameter.Identifier.Text; body = s.Body; }
            else if (lam is ParenthesizedLambdaExpressionSyntax p)
            {
                if (p.ParameterList.Parameters.Count == 1)
                    pName = p.ParameterList.Parameters[0].Identifier.Text;
                body = p.Body;
            }
            if (body == null) return "int";

            // The semantic model knows the real member type (e.g. p.Name → string)
            // even when the syntactic inferrer can't resolve the parameter's members.
            if (ctx.SemanticModel != null && body is ExpressionSyntax bex)
            {
                try
                {
                    var ti = ctx.SemanticModel.GetTypeInfo(bex);
                    var sym = ti.Type ?? ti.ConvertedType;
                    if (sym != null && sym is not IErrorTypeSymbol)
                    {
                        var st = TranspilerContext.FormatTypeSymbol(sym);
                        if (!string.IsNullOrEmpty(st) && st != "?" && st != "object" && st != "var")
                            return st;
                    }
                }
                catch { }
            }

            string? prev = null; bool had = false;
            if (pName != null)
            {
                had = ctx.LocalTypes.TryGetValue(pName, out prev);
                ctx.LocalTypes[pName] = elemCs;
            }
            var t = TypeInferrer.InferCSharpType(body, ctx);
            if (pName != null)
            {
                if (had) ctx.LocalTypes[pName] = prev!;
                else ctx.LocalTypes.Remove(pName);
            }
            return t;
        }

        switch (methodName)
        {
            case "Where":
                {
                    if (lambdaArg == null) return NotHandled(out result);
                    var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);

                    var outVar = ctx.NextTmp("where");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if ({predFn}(_e_{outVar}{IndexArg(lambdaArg, idxVar)})) List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Select":
                {
                    if (lambdaArg == null) return NotHandled(out result);
                    string projInner = InferLambdaBody(lambdaArg, inner);
                    var cProjInner = projInner == "string" ? "str" : TypeRegistry.MapType(projInner);
                    var cProjType = projInner == "string" ? "const char*" : TypeRegistry.MapType(projInner);
                    var projElemPtr = TypeRegistry.IsPrimitive(projInner) || projInner == "string" ? "" : "*";

                    // (x, i) => …: the index is the second parameter; the return type then comes from Roslyn.
                    var projFn = MakeLifter().LiftLambda(lambdaArg, hintType: IndexArg(lambdaArg, "i") == "" ? $"Func<{inner},{projInner}>" : null, elementTypeHint: inner);

                    var outVar = ctx.NextTmp("sel");
                    ctx.WriteLine($"List_{cProjInner}* {outVar} = List_{cProjInner}_New();");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"List_{cProjInner}_Add({outVar}, ({cProjType}{projElemPtr}){projFn}(_e_{outVar}{IndexArg(lambdaArg, idxVar)}));");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + projInner + ">";
                    return true;
                }

            case "First":
            case "Single":
                {
                    if (lambdaArg != null)
                    {
                        var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                        var idxVar = ctx.NextTmp("i");
                        var retVar = ctx.NextTmp("first");
                        var foundVar = ctx.NextTmp("found");
                        var fillLine = isPrim || inner == "string"
                            ? $"{cInnerType} {retVar} = {(isStructElem ? "{0}" : "0")};"
                            : $"{cInnerType}* {retVar} = NULL;";
                        ctx.WriteLine(fillLine);
                        ctx.WriteLine($"int {foundVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine("{");
                        ctx.Indent();
                        ctx.WriteLine($"if ({predFn}({listGet.Replace("_idx", idxVar)})) {{ {retVar} = {listGet.Replace("_idx", idxVar)}; {foundVar}++; " + (methodName == "First" ? "break; " : "") + "}");
                        ctx.Dedent();
                        ctx.WriteLine("}");
                        // The throw is part of the value, not of the hoisted loop: a guarded
                        // `c ? xs.First(p) : d` must not throw when the guard is false.
                        result = methodName == "First"
                            ? $"({foundVar} ? {retVar} : (CS2SX_ThrowInvalidOp(\"Sequence contains no matching element\"), {retVar}))"
                            : $"({foundVar} == 1 ? {retVar} : (CS2SX_ThrowInvalidOp({foundVar} ? \"Sequence contains more than one matching element\" : \"Sequence contains no matching element\"), {retVar}))";
                        ctx.LocalTypes[retVar] = inner; // element type, so `var x = ...First()` is typed
                    }
                    else
                    {
                        // Bounds-Check: leere Collection → abort mit Fehlermeldung (wie C# InvalidOperationException)
                        var countExpr0 = listCount.Replace("_idx", "0");
                        var retVar = ctx.NextTmp("first");
                        var fillLine = isPrim || inner == "string"
                            ? $"{cInnerType} {retVar} = {(isStructElem ? "{0}" : "0")};"
                            : $"{cInnerType}* {retVar} = NULL;";
                        ctx.WriteLine(fillLine);
                        ctx.WriteLine($"if ({countExpr0} > 0) {{ {retVar} = {listGet.Replace("_idx", "0")}; }}");
                        result = methodName == "First"
                            ? $"({countExpr0} > 0 ? {retVar} : (CS2SX_ThrowNoElements(), {retVar}))"
                            : $"({countExpr0} == 1 ? {retVar} : ({countExpr0} == 0 ? CS2SX_ThrowNoElements() : CS2SX_ThrowInvalidOp(\"Sequence contains more than one element\"), {retVar}))";
                        ctx.LocalTypes[retVar] = inner; // element type, so `var x = ...First()` is typed
                    }
                    return true;
                }

            case "FirstOrDefault":
            case "SingleOrDefault":
                {
                    var defaultVal = isStructElem ? "(" + cInnerType + "){0}" : isPrim ? "0" : "NULL";
                    if (lambdaArg != null)
                    {
                        var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                        var idxVar = ctx.NextTmp("i");
                        var retVar = ctx.NextTmp("fod");
                        ctx.WriteLine($"{cInnerType}{elemPtr} {retVar} = {defaultVal};");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine("{");
                        ctx.Indent();
                        ctx.WriteLine($"if ({predFn}({listGet.Replace("_idx", idxVar)})) {{ {retVar} = {listGet.Replace("_idx", idxVar)}; break; }}");
                        ctx.Dedent();
                        ctx.WriteLine("}");
                        result = retVar;
                        ctx.LocalTypes[retVar] = inner; // element type, so `var x = ...First()` is typed
                    }
                    else
                    {
                        var countExpr = listCount.Replace("_idx", "0");
                        result = "(" + countExpr + " > 0 ? " + listGet.Replace("_idx", "0") + " : " + defaultVal + ")";
                    }
                    return true;
                }

            case "Last":
            case "LastOrDefault":
                {
                    bool isStrict = methodName == "Last";
                    var defaultVal = isStructElem ? "(" + cInnerType + "){0}" : isPrim ? "0" : "NULL";
                    if (lambdaArg != null)
                    {
                        // Last(predicate): scan full list, keep last match
                        var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                        var idxVar2 = ctx.NextTmp("i");
                        var retVar2 = ctx.NextTmp("last");
                        var foundVar = ctx.NextTmp("found");
                        ctx.WriteLine($"{cInnerType}{elemPtr} {retVar2} = {defaultVal};");
                        ctx.WriteLine($"int {foundVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar2} = 0; {idxVar2} < {listCount.Replace("_idx", idxVar2)}; {idxVar2}++)");
                        ctx.WriteLine($"  if ({predFn}({listGet.Replace("_idx", idxVar2)})) {{ {retVar2} = {listGet.Replace("_idx", idxVar2)}; {foundVar} = 1; }}");
                        result = isStrict
                            ? $"({foundVar} ? {retVar2} : (CS2SX_ThrowInvalidOp(\"Sequence contains no matching element\"), {retVar2}))"
                            : retVar2;
                        ctx.LocalTypes[retVar2] = inner; // element type, so `var x = ...First()` is typed
                    }
                    else if (isStrict)
                    {
                        // Last() without predicate — abort on empty, no silent default
                        var countExpr = listCount.Replace("_idx", "0");
                        var retVar2 = ctx.NextTmp("last");
                        ctx.WriteLine($"{cInnerType}{elemPtr} {retVar2} = {defaultVal};");
                        ctx.WriteLine($"if ({countExpr} > 0) {{ {retVar2} = {listGet.Replace("_idx", countExpr + " - 1")}; }}");
                        result = $"({countExpr} > 0 ? {retVar2} : (CS2SX_ThrowNoElements(), {retVar2}))";
                        ctx.LocalTypes[retVar2] = inner; // element type, so `var x = ...First()` is typed
                    }
                    else
                    {
                        var countExpr = listCount.Replace("_idx", "0");
                        result = "(" + countExpr + " > 0 ? " + listGet.Replace("_idx", countExpr + " - 1") + " : " + defaultVal + ")";
                    }
                    return true;
                }

            case "ElementAt":
                {
                    result = listGet.Replace("_idx", args.Count > 0 ? args[0] : "0");
                    return true;
                }

            case "ElementAtOrDefault":
                {
                    var idxArg = args.Count > 0 ? args[0] : "0";
                    var countExpr = listCount.Replace("_idx", idxArg);
                    var defaultVal = isStructElem ? "(" + cInnerType + "){0}" : isPrim ? "0" : "NULL";
                    result = "(" + idxArg + " >= 0 && " + idxArg + " < " + countExpr + " ? "
                           + listGet.Replace("_idx", idxArg) + " : " + defaultVal + ")";
                    return true;
                }

            case "Any":
                {
                    if (lambdaArg != null)
                    {
                        var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                        var idxVar = ctx.NextTmp("i");
                        var retVar = ctx.NextTmp("any");
                        ctx.WriteLine($"int {retVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  if ({predFn}({listGet.Replace("_idx", idxVar)})) {{ {retVar} = 1; break; }}");
                        result = retVar;
                    }
                    else
                    {
                        result = "(" + listCount.Replace("_idx", "0") + " > 0)";
                    }
                    return true;
                }

            case "All":
                {
                    if (lambdaArg == null) { result = "1"; return true; }
                    var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                    var idxVar = ctx.NextTmp("i");
                    var retVar = ctx.NextTmp("all");
                    ctx.WriteLine($"int {retVar} = 1;");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  if (!{predFn}({listGet.Replace("_idx", idxVar)})) {{ {retVar} = 0; break; }}");
                    result = retVar;
                    return true;
                }

            case "Count":
                {
                    if (lambdaArg != null)
                    {
                        var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                        var idxVar = ctx.NextTmp("i");
                        var retVar = ctx.NextTmp("cnt");
                        ctx.WriteLine($"int {retVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  if ({predFn}({listGet.Replace("_idx", idxVar)})) {retVar}++;");
                        result = retVar;
                    }
                    else
                    {
                        result = listCount.Replace("_idx", "0");
                    }
                    return true;
                }

            case "Sum":
                {
                    if (lambdaArg != null)
                    {
                        // list.Sum(x => x.Score) — project each element, then sum
                        var projFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},double>", elementTypeHint: inner);
                        var idxVar = ctx.NextTmp("i");
                        var sumVar = ctx.NextTmp("sum");
                        // The sum has the type of the selector's result (int for x => x.Length).
                        var sumCs = ctx.SemanticModel?.GetTypeInfo(inv).Type is { SpecialType: not SpecialType.None } st
                            ? TranspilerContext.FormatTypeSymbol(st) : "double";
                        var sumC = TypeRegistry.MapType(sumCs);
                        ctx.WriteLine($"{sumC} {sumVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  {sumVar} += ({sumC}){projFn}({listGet.Replace("_idx", idxVar)});");
                        ctx.LocalTypes[sumVar] = sumCs;
                        result = sumVar;
                    }
                    else
                    {
                        var idxVar = ctx.NextTmp("i");
                        var sumVar = ctx.NextTmp("sum");
                        ctx.WriteLine($"{cInnerType} {sumVar} = 0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  {sumVar} += {listGet.Replace("_idx", idxVar)};");
                        result = sumVar;
                    }
                    return true;
                }

            case "Min":
                {
                    if (lambdaArg != null)
                    {
                        // The selector's own type: Max(x => x * 3) over ints is an int.
                        var keyCs = InferLambdaBody(lambdaArg, inner);
                        if (keyCs is not ("int" or "long" or "short" or "byte" or "sbyte" or "ushort" or "uint" or "ulong" or "float" or "double" or "char"))
                            keyCs = "double";
                        var keyC = TypeRegistry.MapType(keyCs);
                        var projFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},{keyCs}>", elementTypeHint: inner);
                        var idxVar = ctx.NextTmp("i");
                        var minVar = ctx.NextTmp("minv");
                        var countExpr = listCount.Replace("_idx", "0");
                        ctx.WriteLine($"{keyC} {minVar} = ({countExpr} > 0) ? ({keyC}){projFn}({listGet.Replace("_idx", "0")}) : 0;");
                        ctx.WriteLine($"for (int {idxVar} = 1; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"{{ {keyC} _mv = ({keyC}){projFn}({listGet.Replace("_idx", idxVar)}); if (_mv < {minVar}) {minVar} = _mv; }}");
                        result = $"({countExpr} > 0 ? {minVar} : (CS2SX_ThrowNoElements(), {minVar}))";
                    }
                    else
                    {
                        var idxVar = ctx.NextTmp("i");
                        var minVar = ctx.NextTmp("minv");
                        var countExpr = listCount.Replace("_idx", "0");
                        ctx.WriteLine($"{cInnerType} {minVar} = ({countExpr} > 0) ? {listGet.Replace("_idx", "0")} : 0;");
                        ctx.WriteLine($"for (int {idxVar} = 1; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  if ({listGet.Replace("_idx", idxVar)} < {minVar}) {minVar} = {listGet.Replace("_idx", idxVar)};");
                        result = $"({countExpr} > 0 ? {minVar} : (CS2SX_ThrowNoElements(), {minVar}))";
                    }
                    return true;
                }

            case "Max":
                {
                    if (lambdaArg != null)
                    {
                        // The selector's own type: Max(x => x * 3) over ints is an int.
                        var keyCs = InferLambdaBody(lambdaArg, inner);
                        if (keyCs is not ("int" or "long" or "short" or "byte" or "sbyte" or "ushort" or "uint" or "ulong" or "float" or "double" or "char"))
                            keyCs = "double";
                        var keyC = TypeRegistry.MapType(keyCs);
                        var projFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},{keyCs}>", elementTypeHint: inner);
                        var idxVar = ctx.NextTmp("i");
                        var maxVar = ctx.NextTmp("maxv");
                        var countExpr = listCount.Replace("_idx", "0");
                        ctx.WriteLine($"{keyC} {maxVar} = ({countExpr} > 0) ? ({keyC}){projFn}({listGet.Replace("_idx", "0")}) : 0;");
                        ctx.WriteLine($"for (int {idxVar} = 1; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"{{ {keyC} _mv = ({keyC}){projFn}({listGet.Replace("_idx", idxVar)}); if (_mv > {maxVar}) {maxVar} = _mv; }}");
                        result = $"({countExpr} > 0 ? {maxVar} : (CS2SX_ThrowNoElements(), {maxVar}))";
                    }
                    else
                    {
                        var idxVar = ctx.NextTmp("i");
                        var maxVar = ctx.NextTmp("maxv");
                        var countExpr = listCount.Replace("_idx", "0");
                        ctx.WriteLine($"{cInnerType} {maxVar} = ({countExpr} > 0) ? {listGet.Replace("_idx", "0")} : 0;");
                        ctx.WriteLine($"for (int {idxVar} = 1; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"  if ({listGet.Replace("_idx", idxVar)} > {maxVar}) {maxVar} = {listGet.Replace("_idx", idxVar)};");
                        result = $"({countExpr} > 0 ? {maxVar} : (CS2SX_ThrowNoElements(), {maxVar}))";
                    }
                    return true;
                }

            case "Average":
                {
                    if (lambdaArg != null)
                    {
                        var projFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},double>", elementTypeHint: inner);
                        var idxVar = ctx.NextTmp("i");
                        var sumVar = ctx.NextTmp("avgs");
                        var cntExpr = listCount.Replace("_idx", idxVar);
                        ctx.WriteLine($"double {sumVar} = 0.0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {cntExpr}; {idxVar}++)");
                        ctx.WriteLine($"  {sumVar} += (double){projFn}({listGet.Replace("_idx", idxVar)});");
                        var cntVar = listCount.Replace("_idx", "0");
                        result = "(" + cntVar + " > 0 ? " + sumVar + " / " + cntVar + " : (CS2SX_ThrowNoElements(), 0.0))";
                    }
                    else
                    {
                        var idxVar = ctx.NextTmp("i");
                        var sumVar = ctx.NextTmp("avgs");
                        var cntExpr = listCount.Replace("_idx", idxVar);
                        ctx.WriteLine($"double {sumVar} = 0.0;");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {cntExpr}; {idxVar}++)");
                        ctx.WriteLine($"  {sumVar} += (double){listGet.Replace("_idx", idxVar)};");
                        var cntVar = listCount.Replace("_idx", "0");
                        result = "(" + cntVar + " > 0 ? " + sumVar + " / " + cntVar + " : (CS2SX_ThrowNoElements(), 0.0))";
                    }
                    return true;
                }

            case "Aggregate":
                {
                    // list.Aggregate(seed, (acc, x) => ...) — two-argument form
                    // list.Aggregate((acc, x) => ...) — no-seed form (first element is seed)
                    LambdaExpressionSyntax? accLambda = null;
                    string seedExpr = "0";

                    if (inv.ArgumentList.Arguments.Count >= 2
                        && inv.ArgumentList.Arguments[1].Expression is LambdaExpressionSyntax accLam2)
                    {
                        seedExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);
                        accLambda = accLam2;
                    }
                    else if (inv.ArgumentList.Arguments.Count == 1
                        && inv.ArgumentList.Arguments[0].Expression is LambdaExpressionSyntax accLam1)
                    {
                        accLambda = accLam1;
                    }

                    if (accLambda == null)
                    {
                        ctx.Warn(inv, "Aggregate: kein Accumulator-Lambda gefunden — no-op");
                        result = sourceExpr;
                        return true;
                    }

                    string accRetType = inner;
                    if (accLambda is SimpleLambdaExpressionSyntax aslAgg)
                        accRetType = TypeInferrer.InferCSharpType(aslAgg.Body, ctx);
                    else if (accLambda is ParenthesizedLambdaExpressionSyntax aplAgg)
                        accRetType = TypeInferrer.InferCSharpType(aplAgg.Body, ctx);
                    var accFn = MakeLifter().LiftLambda(accLambda, hintType: $"Func<{inner},{inner},{accRetType}>", elementTypeHint: inner);
                    var accVar = ctx.NextTmp("acc");
                    var idxVar = ctx.NextTmp("i");
                    int startIdx = 0;

                    // No-seed: use first element as acc, loop from 1
                    if (inv.ArgumentList.Arguments.Count == 1)
                    {
                        ctx.WriteLine($"__auto_type {accVar} = {listGet.Replace("_idx", "0")};");
                        startIdx = 1;
                    }
                    else
                    {
                        ctx.WriteLine($"__auto_type {accVar} = {seedExpr};");
                    }

                    ctx.WriteLine($"for (int {idxVar} = {startIdx}; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  {accVar} = {accFn}({accVar}, {listGet.Replace("_idx", idxVar)});");
                    result = accVar;
                    return true;
                }

            case "ToArray":
                {
                    // A C# array (length header), not a list: arr.Length, int[] x = …
                    var elemC = ArrayModel.ElemCType(inner);
                    var outVar = ctx.NextTmp("toa");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"{elemC}* {outVar} = {ArrayModel.NewHeap(elemC, listCount.Replace("_idx", "0"))};");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    // The array owns its elements like any string[] / T[] (CS2SX_StrArr_FromList,
                    // traced array fields): copies of the strings, a reference to each object.
                    var item = listGet.Replace("_idx", idxVar);
                    if (inner == "string")
                        item = $"_cs2sx_heap_strdup({item})";
                    else if (TypeRegistry.ArcRoot(inner) is { } itemRoot)
                        item = $"({{ __auto_type _ti = ({item}); if (_ti) {itemRoot}_Retain(({itemRoot}*)_ti); _ti; }})";
                    ctx.WriteLine($"  {outVar}[{idxVar}] = {item};");
                    result = outVar;
                    ctx.LocalTypes[outVar] = inner + "[]";
                    return true;
                }

            case "ToList":
                {
                    var outVar = ctx.NextTmp("tol");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "OrderBy":
            case "OrderByDescending":
            case "ThenBy":
            case "ThenByDescending":
                {
                    var outVar = ctx.NextTmp("ord");
                    var idxVar = ctx.NextTmp("i");
                    var jVar = ctx.NextTmp("j");
                    var tmpVar = ctx.NextTmp("otmp");
                    var descending = methodName.Contains("Descending");

                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");

                    if (lambdaArg != null)
                    {
                        string keyType = InferLambdaBody(lambdaArg, inner);
                        var keyFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},{keyType}>", elementTypeHint: inner);

                        // Build the key chain: ThenBy extends the source's OrderBy chain
                        // so the comparison is composite (primary, then secondary, ...).
                        var chain = new List<(string KeyFn, bool Desc, bool Str)>();
                        bool isThen = methodName.StartsWith("ThenBy", StringComparison.Ordinal);
                        if (isThen && ctx.OrderKeyChains.TryGetValue(sourceExpr, out var prev))
                            chain.AddRange(prev);
                        chain.Add((keyFn, descending, keyType == "string"));

                        // Composite "data[j] should come after tmp" test: compare keys in
                        // order; the first differing key decides, ties fall through (stable).
                        string Cmp(string a, string b)
                        {
                            string expr = "0";
                            for (int k = chain.Count - 1; k >= 0; k--)
                            {
                                var kf = chain[k].KeyFn;
                                if (chain[k].Str)
                                {
                                    // Text keys by content (ordinal), not by pointer.
                                    var c = $"CS2SX_strcmp_safe({kf}({a}), {kf}({b}))";
                                    expr = $"({c} != 0 ? ({c} {(chain[k].Desc ? "<" : ">")} 0) : {expr})";
                                    continue;
                                }
                                var gt = chain[k].Desc
                                    ? $"{kf}({a}) < {kf}({b})"
                                    : $"{kf}({a}) > {kf}({b})";
                                expr = $"({kf}({a}) != {kf}({b}) ? ({gt}) : {expr})";
                            }
                            return expr;
                        }

                        ctx.WriteLine($"for (int {idxVar} = 1; {idxVar} < {outVar}->count; {idxVar}++)");
                        ctx.WriteLine("{");
                        ctx.Indent();
                        ctx.WriteLine($"{cInnerType}{elemPtr} {tmpVar} = {outVar}->data[{idxVar}];");
                        ctx.WriteLine($"int {jVar} = {idxVar} - 1;");
                        ctx.WriteLine($"while ({jVar} >= 0 && {Cmp($"{outVar}->data[{jVar}]", tmpVar)})");
                        ctx.WriteLine($"  {{ {outVar}->data[{jVar}+1] = {outVar}->data[{jVar}]; {jVar}--; }}");
                        ctx.WriteLine($"{outVar}->data[{jVar}+1] = {tmpVar};");
                        ctx.Dedent();
                        ctx.WriteLine("}");

                        ctx.OrderKeyChains[outVar] = chain;
                    }
                    else
                    {
                        ctx.WriteLine($"List_{cInner}_Sort({outVar});");
                        if (descending)
                            ctx.WriteLine($"List_{cInner}_Reverse({outVar});");
                    }

                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Contains":
                {
                    if (args.Count == 0) { result = "0"; return true; }
                    if (colType.EndsWith("[]"))
                    {
                        // array.Contains(x): a loop over the array (texts by content)
                        var eq = inner == "string" ? "CS2SX_strcmp_safe(_ca[_ci], _cv) == 0" : "_ca[_ci] == _cv";
                        result = $"({{ __auto_type _ca = ({sourceExpr}); __auto_type _cv = ({args[0]}); int _cf = 0; "
                               + $"for (int _ci = 0; _ci < {listCount.Replace("_idx", "0")} && !_cf; _ci++) if ({eq}) _cf = 1; _cf; }})";
                        return true;
                    }
                    result = "List_" + cInner + "_Contains(" + sourceExpr + ", " + args[0] + ")";
                    return true;
                }

            case "Distinct":
                {
                    var outVar = ctx.NextTmp("dist");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _de = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (!List_{cInner}_Contains({outVar}, _de)) List_{cInner}_Add({outVar}, _de);");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Skip":
                {
                    var skipN = args.Count > 0 ? args[0] : "0";
                    var outVar = ctx.NextTmp("skp");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = {skipN}; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Take":
                {
                    var takeN = args.Count > 0 ? args[0] : "0";
                    var outVar = ctx.NextTmp("tak");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {takeN} && {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Concat":
                {
                    var otherExpr = args.Count > 0 ? args[0] : "NULL";
                    var outVar = ctx.NextTmp("cat");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    ctx.WriteLine($"if ({otherExpr}) for (int {idxVar} = 0; {idxVar} < {otherExpr}->count; {idxVar}++)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, List_{cInner}_Get({otherExpr}, {idxVar}));");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Reverse":
                {
                    var outVar = ctx.NextTmp("rev");
                    var idxVar = ctx.NextTmp("i");
                    var countExpr = listCount.Replace("_idx", "0");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = {countExpr} - 1; {idxVar} >= 0; {idxVar}--)");
                    ctx.WriteLine($"  List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "DefaultIfEmpty":
                {
                    // list.DefaultIfEmpty([defaultVal]) → wenn leer, Liste mit einem Default-Element zurückgeben
                    var defaultVal = args.Count > 0 ? args[0] : (isStructElem ? "(" + cInnerType + "){0}" : isPrim ? "0" : "NULL");
                    var outVar = ctx.NextTmp("die");
                    var countExprDie = listCount.Replace("_idx", "0");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"if ({countExprDie} > 0)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {countExprDie}; {idxVar}++)");
                    ctx.WriteLine($"    List_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    ctx.WriteLine($"else List_{cInner}_Add({outVar}, {defaultVal});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "ToHashSet":
                {
                    // list.ToHashSet() → HashSet_T_New() + loop Add
                    var outVar = ctx.NextTmp("ths");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"HashSet_{cInner}* {outVar} = HashSet_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine($"  HashSet_{cInner}_Add({outVar}, {listGet.Replace("_idx", idxVar)});");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "HashSet<" + inner + ">";
                    return true;
                }

            case "ToDictionary":
                {
                    // list.ToDictionary(x => x.Key, x => x.Value)
                    // or list.ToDictionary(x => x.Key)  — value = element itself
                    if (lambdaArg == null) { result = "NULL /* ToDictionary: no key selector */"; return true; }

                    LambdaExpressionSyntax? valLambda = null;
                    if (inv.ArgumentList.Arguments.Count >= 2
                        && inv.ArgumentList.Arguments[1].Expression is LambdaExpressionSyntax vl)
                        valLambda = vl;

                    string keyInner = "int";
                    if (lambdaArg is SimpleLambdaExpressionSyntax skl)
                        keyInner = TypeInferrer.InferCSharpType(skl.Body, ctx);
                    else if (lambdaArg is ParenthesizedLambdaExpressionSyntax pkl)
                        keyInner = TypeInferrer.InferCSharpType(pkl.Body, ctx);
                    var keyFn = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},{keyInner}>", elementTypeHint: inner);
                    var cKey = keyInner == "string" ? "str" : TypeRegistry.MapType(keyInner);

                    string valInner = inner;
                    string valFnName = "";
                    if (valLambda != null)
                    {
                        if (valLambda is SimpleLambdaExpressionSyntax svl)
                            valInner = TypeInferrer.InferCSharpType(svl.Body, ctx);
                        else if (valLambda is ParenthesizedLambdaExpressionSyntax pvl)
                            valInner = TypeInferrer.InferCSharpType(pvl.Body, ctx);
                        valFnName = MakeLifter().LiftLambda(valLambda, hintType: $"Func<{inner},{valInner}>", elementTypeHint: inner);
                    }
                    var cVal = valInner == "string" ? "str" : TypeRegistry.MapType(valInner);

                    var outVar = ctx.NextTmp("tdict");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"Dict_{cKey}_{cVal}* {outVar} = Dict_{cKey}_{cVal}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _td_e = {listGet.Replace("_idx", idxVar)};");
                    var valExpr = valLambda != null
                        ? $"{valFnName}(_td_e)"
                        : "_td_e";
                    ctx.WriteLine($"Dict_{cKey}_{cVal}_Set({outVar}, {keyFn}(_td_e), {valExpr});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = $"Dictionary<{keyInner},{valInner}>";
                    return true;
                }

            case "GroupBy":
                {
                    // list.GroupBy(x => x.Key) → Dict<Key, List<T>>
                    if (lambdaArg == null) { result = sourceExpr; return true; }

                    string keyInnerGrp = "int";
                    if (lambdaArg is SimpleLambdaExpressionSyntax sgb)
                        keyInnerGrp = TypeInferrer.InferCSharpType(sgb.Body, ctx);
                    else if (lambdaArg is ParenthesizedLambdaExpressionSyntax pgb)
                        keyInnerGrp = TypeInferrer.InferCSharpType(pgb.Body, ctx);
                    var keyFnGrp = MakeLifter().LiftLambda(lambdaArg, hintType: $"Func<{inner},{keyInnerGrp}>", elementTypeHint: inner);
                    var cKeyGrp = keyInnerGrp == "string" ? "str" : TypeRegistry.MapType(keyInnerGrp);
                    var cKeyTypeGrp = keyInnerGrp == "string" ? "const char*" : TypeRegistry.MapType(keyInnerGrp);

                    var outVar = ctx.NextTmp("grp");
                    var idxVar = ctx.NextTmp("i");
                    var keyVar = ctx.NextTmp("k");
                    var grpVar = ctx.NextTmp("gl");
                    ctx.WriteLine($"Dict_{cKeyGrp}_ptr* {outVar} = Dict_{cKeyGrp}_ptr_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _ge_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"{cKeyTypeGrp} {keyVar} = {keyFnGrp}(_ge_{outVar});");
                    ctx.WriteLine($"{{ void** _slot_{grpVar} = (void**)Dict_{cKeyGrp}_ptr_Get({outVar}, {keyVar});");
                    ctx.WriteLine($"List_{cInner}* {grpVar} = _slot_{grpVar} ? (List_{cInner}*)*_slot_{grpVar} : NULL;");
                    ctx.WriteLine($"if (!{grpVar})");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{grpVar} = List_{cInner}_New();");
                    ctx.WriteLine($"Dict_{cKeyGrp}_ptr_Set({outVar}, {keyVar}, {grpVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    ctx.WriteLine($"List_{cInner}_Add({grpVar}, _ge_{outVar});");
                    ctx.WriteLine("}"); // close slot scope
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = $"Dictionary<{keyInnerGrp},List<{inner}>>";
                    return true;
                }

            case "TakeWhile":
                {
                    if (lambdaArg == null) return NotHandled(out result);
                    var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                    var outVar = ctx.NextTmp("tw");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (!{predFn}(_e_{outVar})) break;");
                    ctx.WriteLine($"List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "SkipWhile":
                {
                    if (lambdaArg == null) return NotHandled(out result);
                    var predFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner, isPredicate: true);
                    var outVar = ctx.NextTmp("sw");
                    var idxVar = ctx.NextTmp("i");
                    var foundVar = ctx.NextTmp("found");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"int {foundVar} = 0;");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (!{foundVar} && {predFn}(_e_{outVar})) continue;");
                    ctx.WriteLine($"{foundVar} = 1;");
                    ctx.WriteLine($"List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "SelectMany":
                {
                    if (lambdaArg == null) return NotHandled(out result);
                    // x => x.Items — projector returns a List<Inner> or array
                    var projFn = MakeLifter().LiftLambda(lambdaArg, elementTypeHint: inner);
                    // Try to infer the projected element type
                    string projInner = "int";
                    if (lambdaArg is SimpleLambdaExpressionSyntax smLam)
                    {
                        var inferred = TypeInferrer.InferCSharpType(smLam.Body, ctx);
                        projInner = TypeRegistry.IsList(inferred)
                            ? TypeRegistry.GetListInnerType(inferred) ?? "int"
                            : inferred.EndsWith("[]") ? inferred[..^2].Trim() : "int";
                    }
                    var cProjInner = projInner == "string" ? "str" : TypeRegistry.MapType(projInner);
                    var cProjType  = projInner == "string" ? "const char*" : TypeRegistry.MapType(projInner);
                    var outVar = ctx.NextTmp("sm");
                    var idxVar = ctx.NextTmp("i");
                    var subVar = ctx.NextTmp("sub");
                    var jVar   = ctx.NextTmp("j");
                    ctx.WriteLine($"List_{cProjInner}* {outVar} = List_{cProjInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"List_{cProjInner}* {subVar} = {projFn}(_e_{outVar});");
                    ctx.WriteLine($"if ({subVar})");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"for (int {jVar} = 0; {jVar} < {subVar}->count; {jVar}++)");
                    ctx.WriteLine($"    List_{cProjInner}_Add({outVar}, List_{cProjInner}_Get({subVar}, {jVar}));");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + projInner + ">";
                    return true;
                }

            case "Except":
                {
                    if (inv.ArgumentList.Arguments.Count < 1) { result = sourceExpr; return true; }
                    var otherExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);
                    var outVar = ctx.NextTmp("exc");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (!List_{cInner}_Contains({otherExpr}, _e_{outVar})) List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Intersect":
                {
                    if (inv.ArgumentList.Arguments.Count < 1) { result = sourceExpr; return true; }
                    var otherExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);
                    var outVar = ctx.NextTmp("isec");
                    var idxVar = ctx.NextTmp("i");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (List_{cInner}_Contains({otherExpr}, _e_{outVar})) List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "Union":
                {
                    if (inv.ArgumentList.Arguments.Count < 1) { result = sourceExpr; return true; }
                    var otherExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);
                    var outVar = ctx.NextTmp("uni");
                    var idxVar = ctx.NextTmp("i");
                    var jVar   = ctx.NextTmp("j");
                    ctx.WriteLine($"List_{cInner}* {outVar} = List_{cInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _e_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"if (!List_{cInner}_Contains({outVar}, _e_{outVar})) List_{cInner}_Add({outVar}, _e_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    ctx.WriteLine($"for (int {jVar} = 0; {jVar} < {otherExpr}->count; {jVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _oe_{outVar} = List_{cInner}_Get({otherExpr}, {jVar});");
                    ctx.WriteLine($"if (!List_{cInner}_Contains({outVar}, _oe_{outVar})) List_{cInner}_Add({outVar}, _oe_{outVar});");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + inner + ">";
                    return true;
                }

            case "OfType":
                {
                    // No RTTI on Switch — OfType<T> treated as passthrough with warning
                    ctx.Warn(inv, "OfType<T> — no RTTI on Switch; treated as passthrough (all elements included)");
                    result = sourceExpr;
                    return true;
                }

            case "Cast":
                {
                    // Cast<T>: element-by-element pointer cast
                    if (inv.Expression is MemberAccessExpressionSyntax castMem
                        && castMem.Name is GenericNameSyntax castGeneric
                        && castGeneric.TypeArgumentList.Arguments.Count > 0)
                    {
                        var targetType = castGeneric.TypeArgumentList.Arguments[0].ToString().Trim();
                        var cTarget    = targetType == "string" ? "str" : TypeRegistry.MapType(targetType);
                        var cTargetType = targetType == "string" ? "const char*" : TypeRegistry.MapType(targetType);
                        var outVar = ctx.NextTmp("cast");
                        var idxVar = ctx.NextTmp("i");
                        ctx.WriteLine($"List_{cTarget}* {outVar} = List_{cTarget}_New();");
                        ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                        ctx.WriteLine($"    List_{cTarget}_Add({outVar}, ({cTargetType}{(TypeRegistry.IsPrimitive(targetType) ? "" : "*")}){listGet.Replace("_idx", idxVar)});");
                        result = outVar;
                        ctx.LocalTypes[outVar] = "List<" + targetType + ">";
                        return true;
                    }
                    ctx.Warn(inv, "Cast<T> — could not determine target type; treated as passthrough");
                    result = sourceExpr;
                    return true;
                }

            case "Join":
                {
                    // list.Join(inner, outerKey, innerKey, resultSelector)
                    if (inv.ArgumentList.Arguments.Count < 4) { result = "NULL /* Join: insufficient args */"; return true; }

                    var innerSrcExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);
                    LambdaExpressionSyntax? outerKeyLam = inv.ArgumentList.Arguments[1].Expression as LambdaExpressionSyntax;
                    LambdaExpressionSyntax? innerKeyLam = inv.ArgumentList.Arguments[2].Expression as LambdaExpressionSyntax;
                    LambdaExpressionSyntax? resultLam   = inv.ArgumentList.Arguments[3].Expression as LambdaExpressionSyntax;

                    if (outerKeyLam == null || innerKeyLam == null || resultLam == null)
                    { ctx.Warn(inv, "Join — key/result selectors must be lambda expressions"); result = sourceExpr; return true; }

                    var outerKeyFn = MakeLifter().LiftLambda(outerKeyLam, elementTypeHint: inner);
                    var innerKeyFn = MakeLifter().LiftLambda(innerKeyLam);
                    var resultFn   = MakeLifter().LiftLambda(resultLam);

                    // Infer inner-source element type
                    var innerSrcRaw = inv.ArgumentList.Arguments[0].Expression.ToString();
                    var innerSrcKey = innerSrcRaw.TrimStart('_');
                    string? innerSrcType = null;
                    ctx.LocalTypes.TryGetValue(innerSrcRaw, out innerSrcType);
                    if (innerSrcType == null) ctx.FieldTypes.TryGetValue(innerSrcKey, out innerSrcType);
                    var innerSrcInner = innerSrcType != null && TypeRegistry.IsList(innerSrcType)
                        ? TypeRegistry.GetListInnerType(innerSrcType) ?? "int"
                        : "int";
                    var cInnerSrc = innerSrcInner == "string" ? "str" : TypeRegistry.MapType(innerSrcInner);
                    var cInnerSrcType = innerSrcInner == "string" ? "const char*" : TypeRegistry.MapType(innerSrcInner);

                    string projResult = "int";
                    if (resultLam is ParenthesizedLambdaExpressionSyntax prl)
                        projResult = TypeInferrer.InferCSharpType(prl.Body, ctx);
                    var cResult = projResult == "string" ? "str" : TypeRegistry.MapType(projResult);

                    var outVar  = ctx.NextTmp("join");
                    var idxVar  = ctx.NextTmp("i");
                    var jVar    = ctx.NextTmp("j");
                    ctx.WriteLine($"List_{cResult}* {outVar} = List_{cResult}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {listCount.Replace("_idx", idxVar)}; {idxVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerType}{elemPtr} _oe_{outVar} = {listGet.Replace("_idx", idxVar)};");
                    ctx.WriteLine($"for (int {jVar} = 0; {jVar} < {innerSrcExpr}->count; {jVar}++)");
                    ctx.WriteLine("{");
                    ctx.Indent();
                    ctx.WriteLine($"{cInnerSrcType}{(TypeRegistry.IsPrimitive(innerSrcInner) ? "" : "*")} _ie_{outVar} = List_{cInnerSrc}_Get({innerSrcExpr}, {jVar});");
                    // Detect string key type to use strcmp instead of pointer ==
                    bool keyIsStr = false;
                    if (outerKeyLam is ParenthesizedLambdaExpressionSyntax pklStr)
                        keyIsStr = TypeInferrer.InferCSharpType(pklStr.Body, ctx) == "string";
                    else if (outerKeyLam is SimpleLambdaExpressionSyntax sklStr)
                        keyIsStr = TypeInferrer.InferCSharpType(sklStr.Body, ctx) == "string";
                    var keyCmp = keyIsStr
                        ? $"CS2SX_strcmp_safe({outerKeyFn}(_oe_{outVar}), {innerKeyFn}(_ie_{outVar})) == 0"
                        : $"{outerKeyFn}(_oe_{outVar}) == {innerKeyFn}(_ie_{outVar})";
                    ctx.WriteLine($"if ({keyCmp})");
                    ctx.WriteLine($"    List_{cResult}_Add({outVar}, {resultFn}(_oe_{outVar}, _ie_{outVar}));");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    ctx.Dedent();
                    ctx.WriteLine("}");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + projResult + ">";
                    return true;
                }

            case "Zip":
                {
                    // list.Zip(other, (a, b) => result)
                    if (inv.ArgumentList.Arguments.Count < 2) { result = "NULL"; return true; }
                    var otherExpr = writeExpr(inv.ArgumentList.Arguments[0].Expression);

                    LambdaExpressionSyntax? zipLambda = null;
                    if (inv.ArgumentList.Arguments.Count >= 2
                        && inv.ArgumentList.Arguments[1].Expression is LambdaExpressionSyntax zl)
                        zipLambda = zl;

                    if (zipLambda == null) { result = sourceExpr; return true; }

                    string projInner = "int";
                    if (zipLambda is ParenthesizedLambdaExpressionSyntax pzl)
                        projInner = TypeInferrer.InferCSharpType(pzl.Body, ctx);
                    var cProjInner = projInner == "string" ? "str" : TypeRegistry.MapType(projInner);

                    var zipFn = MakeLifter().LiftLambda(zipLambda, elementTypeHint: inner);
                    var outVar = ctx.NextTmp("zip");
                    var idxVar = ctx.NextTmp("i");
                    var otherCount = $"{otherExpr}->count";
                    var srcCount = listCount.Replace("_idx", idxVar);
                    ctx.WriteLine($"List_{cProjInner}* {outVar} = List_{cProjInner}_New();");
                    ctx.WriteLine($"for (int {idxVar} = 0; {idxVar} < {srcCount} && {idxVar} < {otherCount}; {idxVar}++)");
                    ctx.WriteLine($"  List_{cProjInner}_Add({outVar}, {zipFn}({listGet.Replace("_idx", idxVar)}, List_{cInner}_Get({otherExpr}, {idxVar})));");
                    result = outVar;
                    ctx.LocalTypes[outVar] = "List<" + projInner + ">";
                    return true;
                }

            default:
                ctx.Warn(inv, $"LINQ method '{methodName}' not fully supported — emitting no-op");
                result = sourceExpr;
                return true;
        }
    }
}

