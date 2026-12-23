using CS2SX.Core;
using CS2SX.Transpiler.Writers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CS2SX.Transpiler.Writers;

/// <summary>
/// Behandelt Nullable-Typen (T?) und Pattern-Matching-Ausdrücke.
///
/// Nullable value types (int?, float?, MyEnum?, MyStruct?) are C value structs
/// <c>typedef struct { T value; int has; } Nullable_T;</c> — no heap, no pointer:
/// ───────────────────────────────────────────────────────────────────
/// int? x = null;          → Nullable_int x = (Nullable_int){0};
/// int? x = 5; / x = 5;    → x = (Nullable_int){ 5, 1 }   (implicit T → T? conversion,
///                            applied centrally in ExpressionWriter.Write)
/// x.HasValue              → (x).has
/// x.Value                 → (x).value
/// x ?? 0                  → ((x).has ? (x).value : 0)
/// x == null / x != null   → !(x).has / (x).has
/// string? / Enemy?        → unchanged pointers (nullable reference annotation)
///
/// Pattern Matching:
/// ───────────────────────────────────────────────────────────────────
/// switch (x)              → if (x == 1) { ... }
/// {                          else if (x == 2) { ... }
///   case 1: ...              else { ... }
///   case 2: ...
///   default: ...
/// }
///
/// switch expression:
/// x switch {              → (x == 1 ? a : x == 2 ? b : c)
///   1 => a,
///   2 => b,
///   _ => c,
/// }
///
/// Type-Pattern:
/// if (obj is Dog d) { }   → if (Dog_Is(obj)) { Dog* d = (Dog*)obj;  ... }
/// obj is null             → obj == NULL
/// obj is not null         → obj != NULL
/// </summary>
public static class NullableHandler
{
    /// <summary>True for a nullable VALUE type (int?, Nullable&lt;float&gt;, MyEnum?).</summary>
    public static bool IsNullable(string csType) => TypeRegistry.IsNullableValueType(csType);

    /// <summary>"int?" → "int", "Nullable&lt;float&gt;" → "float"</summary>
    public static string GetInnerType(string csType) => TypeRegistry.NullableInner(csType);

    /// <summary>C struct type of a nullable value type: "int?" → "Nullable_int"</summary>
    public static string MapNullableType(string csType) => TypeRegistry.MapType(csType);

    /// <summary><c>(Nullable_T){ value, 1 }</c> — wraps a plain value.</summary>
    public static string WrapValue(string nullableC, string valueExpr) =>
        "((" + nullableC + "){ " + valueExpr + ", 1 })";

    /// <summary><c>(Nullable_T){0}</c> — the null value.</summary>
    public static string Null(string nullableC) => "((" + nullableC + "){0})";

    /// <summary>
    /// x ?? fallback. With a plain fallback the result is T; when the fallback is
    /// itself nullable (<paramref name="resultIsNullable"/>) the result stays T?.
    /// </summary>
    public static string WriteNullCoalescing(string nullableExpr, string fallbackExpr, bool resultIsNullable) =>
        resultIsNullable
            ? "((" + nullableExpr + ").has ? (" + nullableExpr + ") : (" + fallbackExpr + "))"
            : "((" + nullableExpr + ").has ? (" + nullableExpr + ").value : (" + fallbackExpr + "))";

    /// <summary>
    /// Transpiliert den null-conditional Operator: x?.Method()
    /// → (x != NULL ? x->Method(x) : NULL)
    /// </summary>
    public static string WriteNullConditional(
        string nullableExpr,
        string accessExpr)
    {
        return "(" + nullableExpr + " != NULL ? " + accessExpr + " : NULL)";
    }

    /// <summary>x.HasValue → (x).has</summary>
    public static string WriteHasValue(string expr) => "(" + expr + ").has";

    /// <summary>x.Value → (x).value</summary>
    public static string WriteGetValue(string expr) => "(" + expr + ").value";
}

/// <summary>
/// Transpiliert switch-Ausdrücke und Pattern-Matching.
/// </summary>
public static class PatternMatchingWriter
{
    /// <summary>
    /// Transpiliert einen switch-Ausdruck (C# 8+) zu einem verschachtelten ternären Ausdruck.
    ///
    /// x switch { 1 => "one", 2 => "two", _ => "other" }
    /// → (x == 1 ? "one" : (x == 2 ? "two" : "other"))
    /// </summary>
    public static string WriteSwitchExpression(
        SwitchExpressionSyntax switchExpr,
        TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr)
    {
        var governed = writeExpr(switchExpr.GoverningExpression);
        var arms = switchExpr.Arms.ToList();

        // Arms that bind a variable (`string s => s.Length`): the value is evaluated
        // once, the variables are declared and set when their arm matches.
        var bound = arms.Where(a => a.Pattern is DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax }
                                    or RecursivePatternSyntax { Type: not null, Designation: SingleVariableDesignationSyntax }).ToList();
        if (bound.Count == 0 || ctx.SemanticModel == null)
            return BuildTernaryChain(governed, arms, 0, ctx, writeExpr);

        var temp = ctx.NextTmp("sw");
        var decls = new System.Text.StringBuilder();
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var arm in bound)
        {
            var (patType, patDesig) = arm.Pattern switch
            {
                DeclarationPatternSyntax d => (d.Type, d.Designation),
                RecursivePatternSyntax r => (r.Type!, r.Designation!),
                _ => throw new InvalidOperationException(),
            };
            var name = ((SingleVariableDesignationSyntax)patDesig).Identifier.Text;
            var target = ctx.SemanticModel.GetTypeInfo(patType).Type;
            var typeName = patType.ToString().Trim();
            var cType = TypeRegistry.MapType(typeName);
            var varType = target?.SpecialType == SpecialType.System_String ? "const char*"
                : target != null && target.IsValueType ? cType : cType + "*";
            ctx.LocalTypes[name] = typeName;
            // Two arms may bind the same name (int i when … => …, int i => …): one variable.
            if (declared.Add(name + "\u0001" + varType))
                decls.Append($"{varType} {name} = {{0}}; ");
        }
        var chain = BuildTernaryChain(temp, arms, 0, ctx, writeExpr);
        return $"({{ __auto_type {temp} = ({governed}); {decls}{chain}; }})";
    }

    private static string BuildTernaryChain(
        string governed,
        List<SwitchExpressionArmSyntax> arms,
        int index,
        TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr)
    {
        if (index >= arms.Count) return "0 /* unreachable */";

        var arm = arms[index];
        // What the arm writes in front of the statement (string buffers, LINQ loops)
        // moves into the arm: it runs only when the arm is taken, after its variable is set.
        var val = InArm(ctx, () => writeExpr(arm.Expression));

        // Discard pattern "_" → else-Zweig
        if (arm.Pattern is DiscardPatternSyntax)
            return val;

        var cond = WritePattern(arm.Pattern, governed, ctx, writeExpr);
        if (arm.Pattern is DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax v } bdp
            && governed.StartsWith("_sw") && ctx.SemanticModel != null)
        {
            var ti = ctx.SemanticModel.GetTypeInfo(bdp);
            var binding = Arc.TypeBinding(governed, ti.Type, ti.ConvertedType, TypeRegistry.MapType(bdp.Type.ToString().Trim()));
            cond = "((" + cond + ") ? (" + v.Identifier.Text + " = " + binding + ", 1) : 0)";
        }

        // When-Klausel
        if (arm.WhenClause != null)
            cond = "(" + cond + " && " + InArm(ctx, () => writeExpr(arm.WhenClause.Condition)) + ")";

        var rest = BuildTernaryChain(governed, arms, index + 1, ctx, writeExpr);
        return "(" + cond + " ? " + val + " : " + rest + ")";
    }

    private static string InArm(TranspilerContext ctx, Func<string> write)
    {
        var sb = ctx.Out.GetStringBuilder();
        int mark = sb.Length;
        var code = write();
        if (sb.Length == mark) return code;
        var pre = sb.ToString(mark, sb.Length - mark).Trim();
        sb.Length = mark;
        return "({ " + pre + " " + code + "; })";
    }

    /// <summary>
    /// Schreibt eine Pattern-Bedingung.
    ///
    /// ConstantPattern    1       → x == 1
    /// NullPattern        null    → x == NULL
    /// NotPattern         not null→ x != NULL
    /// TypePattern        Dog d   → Dog_Is(x) (mit Binding-Variable)
    /// RelationalPattern  > 5     → x > 5
    /// BinaryPattern      and/or  → (a && b) / (a || b)
    /// </summary>
    public static string WritePattern(
    PatternSyntax pattern,
    string subject,
    TranspilerContext ctx,
    Func<SyntaxNode?, string> writeExpr)
    {
        return pattern switch
        {
            // `Foo =>` / `case Foo:` with a type name is a type pattern.
            ConstantPatternSyntax cp when IsTypeName(cp.Expression, ctx) =>
                PatternTypeTest(cp, subject, ctx),

            ConstantPatternSyntax cp =>
                subject + " == " + writeExpr(cp.Expression),

            UnaryPatternSyntax up when up.IsKind(SyntaxKind.NotPattern) =>
                "!(" + WritePattern(up.Pattern, subject, ctx, writeExpr) + ")",

            BinaryPatternSyntax bp when bp.IsKind(SyntaxKind.AndPattern) =>
                WritePattern(bp.Left, subject, ctx, writeExpr)
                + " && "
                + WritePattern(bp.Right, subject, ctx, writeExpr),

            BinaryPatternSyntax bp when bp.IsKind(SyntaxKind.OrPattern) =>
                WritePattern(bp.Left, subject, ctx, writeExpr)
                + " || "
                + WritePattern(bp.Right, subject, ctx, writeExpr),

            RelationalPatternSyntax rp =>
                subject + " " + rp.OperatorToken.Text + " " + writeExpr(rp.Expression),

            DeclarationPatternSyntax dp =>
                WriteTypePattern(dp, subject, ctx),

            TypePatternSyntax tp =>
                PatternTypeTest(tp, subject, ctx),

            DiscardPatternSyntax =>
                "1 /* _ */",

            ListPatternSyntax lp =>
                WriteListPattern(lp, subject, ctx, writeExpr),

            RecursivePatternSyntax rp when rp.PropertyPatternClause != null =>
                WritePropertyPattern(rp, subject, ctx, writeExpr),

            _ => FallbackPattern(pattern, subject, ctx),
        };
    }

    // Roslyn represents { Prop: Pattern } as RecursivePatternSyntax with PropertyPatternClause
    private static string WritePropertyPattern(
        RecursivePatternSyntax rp,
        string subject,
        TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr)
    {
        // Dog { Name: "Rex", Age: > 2 }  →  (subject != NULL && subject->f_Name == "Rex" && subject->Age > 2)
        var conditions = new List<string>();

        // Optional type check before property access
        if (rp.Type != null)
        {
            var typeName = rp.Type.ToString().Trim();
            var typeSym = ctx.SemanticModel?.GetTypeInfo(rp.Type).Type;
            if (typeSym is INamedTypeSymbol { TypeKind: TypeKind.Class } cls && TranspilerContext.IsUserCode(cls)
                && TypeRegistry.ArcRoot(cls.Name) != null)
            {
                // From object or a base class: test the run-time type, read through a cast.
                conditions.Add($"CS2SX_Obj_Is((void*)({subject}), &{cls.Name}_ClassInfo)");
                subject = $"(({cls.Name}*)({subject}))";
                if (rp.Designation is SingleVariableDesignationSyntax bind)
                    conditions.Add($"(({bind.Identifier.Text} = {subject}), 1)");
            }
            else if (!TypeRegistry.IsPrimitive(typeName))
                conditions.Add($"({subject} != NULL)");
        }
        else
        {
            conditions.Add($"({subject} != NULL)");
        }

        if (rp.PropertyPatternClause != null)
        {
            foreach (var sub in rp.PropertyPatternClause.Subpatterns)
            {
                var propName = sub.NameColon?.Name.Identifier.Text
                            ?? sub.ExpressionColon?.Expression.ToString().Trim();
                if (propName == null) continue;

                var cProp = TypeRegistry.HasNoPrefix(propName) ? propName : "f_" + propName;
                var access = $"{subject}->{cProp}";
                conditions.Add(WritePattern(sub.Pattern, access, ctx, writeExpr));
            }
        }

        return "(" + string.Join(" && ", conditions) + ")";
    }

    private static string FallbackPattern(PatternSyntax pattern, string subject, TranspilerContext ctx)
    {
        ctx.Warn($"Unsupported pattern type: {pattern.GetType().Name} — falling back to null check",
            pattern.ToString());
        return "(" + subject + " != NULL) /* unsupported pattern: " + pattern.GetType().Name + " */";
    }

    private static string WriteTypePattern(
        DeclarationPatternSyntax dp,
        string subject,
        TranspilerContext ctx)
    {
        var typeName = dp.Type.ToString().Trim();
        var varDesig = dp.Designation as SingleVariableDesignationSyntax;
        var bindingVar = varDesig?.Identifier.Text;

        // Binding-Variable als gecasteten Pointer registrieren
        if (bindingVar != null)
            ctx.LocalTypes[bindingVar] = typeName;

        // Für Primitive (int, float, ...) ist die Bedingung immer wahr — außer auf einem
        // object, das prüft, was es hält.
        if (TypeRegistry.IsPrimitive(typeName) && typeName != "string" && !OnObject(dp, ctx))
            return "1";
        return PatternTypeTest(dp, subject, ctx);
    }

    private static bool IsTypeName(ExpressionSyntax e, TranspilerContext ctx)
    {
        try { return ctx.SemanticModel?.GetSymbolInfo(e).Symbol is ITypeSymbol; }
        catch { return false; }
    }

    private static bool OnObject(PatternSyntax pattern, TranspilerContext ctx)
    {
        try { return ctx.SemanticModel?.GetTypeInfo(pattern).Type?.SpecialType == SpecialType.System_Object; }
        catch { return false; }
    }

    /// The run-time type test of a type or declaration pattern (see Arc.TypeTest):
    /// for a pattern the semantic model gives the input type and the narrowed type.
    private static string PatternTypeTest(PatternSyntax pattern, string subject, TranspilerContext ctx)
    {
        try
        {
            var ti = ctx.SemanticModel?.GetTypeInfo(pattern);
            return Arc.TypeTest(subject, ti?.Type, ti?.ConvertedType);
        }
        catch { return "(" + subject + " != NULL)"; }
    }


    private static string WriteListPattern(
        ListPatternSyntax lp,
        string subject,
        TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr)
    {
        // C has no built-in list patterns; we emit a length + element check.
        // Works for arrays and List<T>* where we know the count.
        // Determine whether subject is a list or array via LocalTypes/FieldTypes.
        var subjectKey = subject.TrimStart('_').Replace("self->f_", "").Replace("self->", "");
        string? colType = null;
        ctx.LocalTypes.TryGetValue(subject, out colType);
        if (colType == null) ctx.FieldTypes.TryGetValue(subjectKey, out colType);

        var patterns = lp.Patterns.ToList();
        var hasRest = lp.Patterns.OfType<SlicePatternSyntax>().Any();
        var fixedPatterns = patterns.Where(p => p is not SlicePatternSyntax).ToList();

        var conditions = new List<string>();

        // Length check (only when there's no slice pattern, or slice is at end)
        if (!hasRest)
        {
            var countExpr = TypeRegistry.IsList(colType ?? "")
                ? subject + "->count"
                : "(sizeof(" + subject + ")/sizeof(" + subject + "[0]))";
            conditions.Add(countExpr + " == " + patterns.Count);
        }
        else
        {
            var countExpr = TypeRegistry.IsList(colType ?? "")
                ? subject + "->count"
                : "(sizeof(" + subject + ")/sizeof(" + subject + "[0]))";
            // At least fixedPatterns.Count elements needed
            if (fixedPatterns.Count > 0)
                conditions.Add(countExpr + " >= " + fixedPatterns.Count);
        }

        // Element checks (skip discard and slice patterns)
        int elemIdx = 0;
        foreach (var p in patterns)
        {
            if (p is SlicePatternSyntax or DiscardPatternSyntax) { elemIdx++; continue; }

            var elemAccess = TypeRegistry.IsList(colType ?? "")
                ? "List_" + GetListInnerCType(colType!) + "_Get(" + subject + ", " + elemIdx + ")"
                : subject + "[" + elemIdx + "]";

            conditions.Add(WritePattern(p, elemAccess, ctx, writeExpr));
            elemIdx++;
        }

        return conditions.Count == 0
            ? "1 /* empty list pattern */"
            : "(" + string.Join(" && ", conditions) + ")";
    }

    /// <summary>
    /// Gibt C-Code aus der eine is-Pattern-Prüfung + Binding-Variable deklariert.
    /// Wird von StatementWriter für `if (obj is Dog d)` Statements aufgerufen.
    /// </summary>
    public static string WriteIsPattern(
        IsPatternExpressionSyntax isExpr,
        TranspilerContext ctx,
        Func<SyntaxNode?, string> writeExpr)
    {
        var subject = writeExpr(isExpr.Expression);
        // `x is T v` anywhere but as the whole condition of an if (StatementWriter
        // declares v there): v is declared in front of the statement and assigned
        // when the test succeeds — `if (o is string s && s.Length > 2)`, `?:`, while.
        if (isExpr.Pattern is DeclarationPatternSyntax dp && dp.Designation is SingleVariableDesignationSyntax v
            && !(isExpr.Parent is IfStatementSyntax ifs && ifs.Condition == isExpr) && ctx.SemanticModel != null)
        {
            var ti = ctx.SemanticModel.GetTypeInfo(dp);
            var target = ctx.SemanticModel.GetTypeInfo(dp.Type).Type;
            var typeName = dp.Type.ToString().Trim();
            var cType = TypeRegistry.MapType(typeName);
            var varType = target?.SpecialType == SpecialType.System_String ? "const char*"
                : target != null && target.IsValueType ? cType : cType + "*";
            ctx.LocalTypes[v.Identifier.Text] = typeName;
            ctx.WriteLine($"{varType} {v.Identifier.Text} = {{0}};");
            var test = WritePattern(isExpr.Pattern, "_cs2sx_ps", ctx, writeExpr);
            var binding = Arc.TypeBinding("_cs2sx_ps", ti.Type, ti.ConvertedType, cType);
            return $"({{ __auto_type _cs2sx_ps = ({subject}); ({test}) ? ({v.Identifier.Text} = {binding}, 1) : 0; }})";
        }
        // x is Dog { Age: > 5 } d: d declared in front, set by the pattern itself
        if (isExpr.Pattern is RecursivePatternSyntax { Type: { } rpt, Designation: SingleVariableDesignationSyntax rv }
            && ctx.SemanticModel?.GetTypeInfo(rpt).Type is INamedTypeSymbol { TypeKind: TypeKind.Class } rcls)
        {
            ctx.LocalTypes[rv.Identifier.Text] = rcls.Name;
            ctx.WriteLine($"{rcls.Name}* {rv.Identifier.Text} = NULL;");
        }
        return WritePattern(isExpr.Pattern, subject, ctx, writeExpr);
    }

    private static string GetListInnerCType(string listType)
    {
        var inner = TypeRegistry.GetListInnerType(listType) ?? "int";
        return inner == "string" ? "str" : TypeRegistry.MapType(inner);
    }
}
