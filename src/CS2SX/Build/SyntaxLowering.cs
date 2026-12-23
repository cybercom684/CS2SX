using System.Text;
using CS2SX.Logging;
using CS2SX.Transpiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CS2SX.Build;

/// C# conveniences rewritten into constructs the transpiler handles, at the C# level
/// and before anything else runs (like GenericMethodMonomorphizer):
///
///   local function (no captured locals) → private method of the type
///   [1, 2, 3]                            → new List&lt;int&gt; { 1, 2, 3 } / new int[] { … }
///   p with { X = 5 }                     → new Punkt(5, p.Y)               (records)
///   foreach (var i in a..b)              → for (int i = a; i &lt; b; i++)
///   s[a..b] / s[^n] / list[a..]          → Substring / Length - n / GetRange
///   delegate int Op(int a);              → Func&lt;int, int&gt; at every use
///   interface I { string D() => …; }     → abstract in I, the body copied into every
///                                          class that implements I without its own D
///   record Dog(…) : Animal(…)             → a class with the record's members (properties,
///                                          constructor, ToString, value ==, Deconstruct)
///                                          when it needs class semantics: inheritance,
///                                          abstract/virtual members, stored as object
///   expr with { X = 1 } (expr not simple) → CS2SX_With.Of(expr, r => new T(1, r.Y))
///
/// Every replacement keeps the number of lines, so diagnostics point at the user's
/// lines. What cannot be lowered (a local function using the method's locals, …)
/// is left alone and reported by UnsupportedSyntax.
public static class SyntaxLowering
{
    private sealed record Edit(int Start, int Length, string Text);

    public static List<string> Rewrite(IReadOnlyList<string> files, string outDir)
    {
        static bool Candidate(SyntaxNode n) => n is LocalFunctionStatementSyntax or CollectionExpressionSyntax
            or WithExpressionSyntax or RangeExpressionSyntax or DelegateDeclarationSyntax
            or AnonymousFunctionExpressionSyntax
            or GenericNameSyntax { Identifier.Text: "Predicate" or "Comparison" }
            or MethodDeclarationSyntax { Parent: InterfaceDeclarationSyntax, Body: not null }
            or MethodDeclarationSyntax { Parent: InterfaceDeclarationSyntax, ExpressionBody: not null }
            or RecordDeclarationSyntax
            || n.IsKind(SyntaxKind.IndexExpression);
        if (!files.Any(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f)).GetRoot()
                .DescendantNodes().Any(Candidate)))
            return files.ToList();

        var sem = new SemanticModelBuilder(files);
        var edits = files.ToDictionary(f => f, _ => new List<Edit>());
        var refTypes = new Dictionary<string, string>(StringComparer.Ordinal);   // __Ref_int → int
        var inserts = new Dictionary<(string file, int pos), StringBuilder>();
        int lowered = 0;

        // Delegate types → Func/Action, project-wide (uses may be in any file).
        var delegateTypes = new Dictionary<INamedTypeSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var f in files)
        {
            if (sem.GetModel(f) is not { } model) continue;
            foreach (var dd in model.SyntaxTree.GetRoot().DescendantNodes().OfType<DelegateDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(dd) is not INamedTypeSymbol sym || DelegateAsFunc(sym) is not { } func)
                    continue;
                delegateTypes[sym] = func;
                edits[f].Add(Blank(dd, model));
                lowered++;
            }
        }

        lowered += LowerDefaultInterfaceMethods(files, sem, edits);
        lowered += LowerRecordsToClasses(files, sem, edits);
        bool needsWith = false;

        foreach (var file in files)
        {
            if (sem.GetModel(file) is not { } model) continue;
            var root = model.SyntaxTree.GetRoot();
            var list = edits[file];

            foreach (var id in root.DescendantNodes().OfType<IdentifierNameSyntax>())
                if (delegateTypes.Count > 0 && model.GetSymbolInfo(id).Symbol is INamedTypeSymbol t
                    && delegateTypes.TryGetValue(t, out var func)
                    && id.Parent is not DelegateDeclarationSyntax)
                    list.Add(new Edit(id.SpanStart, id.Span.Length, func));

            // Predicate<T> → Func<T, bool>, Comparison<T> → Func<T, T, int>: one delegate model.
            foreach (var gn in root.DescendantNodes().OfType<GenericNameSyntax>())
                if (gn.Identifier.Text is "Predicate" or "Comparison"
                    && model.GetSymbolInfo(gn).Symbol is INamedTypeSymbol { ContainingNamespace.Name: "System" } bcl
                    && bcl.IsGenericType && DelegateAsFunc(bcl.ConstructedFrom) is null
                    && bcl.DelegateInvokeMethod is { } inv)
                {
                    var parts = inv.Parameters.Select(pa => Display(pa.Type)).Append(Display(inv.ReturnType));
                    list.Add(new Edit(gn.SpanStart, gn.Span.Length, "Func<" + string.Join(", ", parts) + ">"));
                    lowered++;
                }

            lowered += LowerLocalFunctions(root, model, list, inserts, file);
            lowered += BoxMutatedCaptures(root, model, list, refTypes);

            foreach (var node in root.DescendantNodes())
            {
                // Nodes inside a local function that is being lifted are handled there.
                if (node.Ancestors().OfType<LocalFunctionStatementSyntax>().Any(lf => IsLiftable(lf, model)))
                    continue;
                var text = node switch
                {
                    CollectionExpressionSyntax ce => LowerCollection(ce, model),
                    WithExpressionSyntax we => LowerWith(we, model) ?? LowerWithAny(we, model, ref needsWith),
                    ForEachStatementSyntax fe => LowerForEachRange(fe, model),
                    ElementAccessExpressionSyntax ea => LowerIndexing(ea, model),
                    _ => null,
                };
                if (text == null) continue;
                var span = node is ForEachStatementSyntax fes
                    ? Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(fes.ForEachKeyword.SpanStart, fes.CloseParenToken.Span.End)
                    : node.Span;
                list.Add(new Edit(span.Start, span.Length, KeepLines(model, span, text)));
                lowered++;
            }
        }

        foreach (var ((file, pos), sb) in inserts)
            edits[file].Add(new Edit(pos, 0, sb.ToString()));

        // The shared-variable classes (__Ref_int, …) and the with-helper, at the end of
        // the first file.
        if (refTypes.Count > 0 || needsWith)
        {
            var first = files[0];
            var sb = new StringBuilder("\n");
            foreach (var (name, type) in refTypes.OrderBy(kv => kv.Key))
                sb.Append($"public sealed class {name} {{ public {type} V; public {name}({type} v) {{ V = v; }} }}\n");
            if (needsWith)
                sb.Append("public static class CS2SX_With\n{\n    public static T Of<T>(T x, System.Func<T, T> f) => f(x);\n}\n");   // own lines: specialisations go below the method
            edits[first].Add(new Edit(File.ReadAllText(first).Length, 0, sb.ToString()));
        }

        if (lowered == 0) return files.ToList();

        var result = new List<string>();
        var dir = Path.Combine(outDir, "_cs");
        Directory.CreateDirectory(dir);
        foreach (var file in files)
        {
            var list = edits[file];
            if (list.Count == 0) { result.Add(file); continue; }
            var text = File.ReadAllText(file);
            text = Apply(text, list);
            var target = Path.Combine(dir, Path.GetFileName(file));
            if (!File.Exists(target) || File.ReadAllText(target) != text)
                File.WriteAllText(target, text);
            result.Add(target);
        }
        Log.Info($"Lowered {lowered} C# construct(s)");
        return result;
    }

    // Non-overlapping edits; nested ones (inside a replaced span) are dropped.
    private static string Apply(string text, List<Edit> edits)
    {
        var kept = new List<Edit>();
        foreach (var e in edits.OrderBy(e => e.Start).ThenByDescending(e => e.Length))
        {
            if (kept.Count > 0 && e.Length > 0)
            {
                var last = kept[^1];
                if (e.Start < last.Start + last.Length) continue;   // inside a replaced span
            }
            kept.Add(e);
        }
        foreach (var e in kept.OrderByDescending(e => e.Start).ThenByDescending(e => e.Length))
            text = text.Remove(e.Start, e.Length).Insert(e.Start, e.Text);
        return text;
    }

    /// <paramref name="text"/> padded with line breaks so it spans as many lines as
    /// the replaced span (whitespace is fine inside any C# construct).
    private static string KeepLines(SemanticModel model, Microsoft.CodeAnalysis.Text.TextSpan span, string text)
    {
        var lines = model.SyntaxTree.GetText().Lines;
        int had = lines.GetLineFromPosition(span.End).LineNumber - lines.GetLineFromPosition(span.Start).LineNumber;
        int has = text.Count(c => c == '\n');
        return has < had ? text + new string('\n', had - has) : text;
    }

    /// Replaces a node with only its line breaks.
    private static Edit Blank(SyntaxNode node, SemanticModel model)
    {
        var span = node.Span;
        return new Edit(span.Start, span.Length, KeepLines(model, span, ""));
    }

    // ── default interface methods ───────────────────────────────────────────

    /// An interface method with a body becomes abstract; each class that lists the
    /// interface and has no implementation of its own gets the body as a public
    /// method (on the line of its closing brace, so no line moves). Inside the body,
    /// the interface's members are the class's members of the same name.
    private static int LowerDefaultInterfaceMethods(IReadOnlyList<string> files, SemanticModelBuilder sem,
        Dictionary<string, List<Edit>> edits)
    {
        int count = 0;
        var defaults = new List<(IMethodSymbol sym, MethodDeclarationSyntax decl, string file, SemanticModel model)>();
        foreach (var f in files)
        {
            if (sem.GetModel(f) is not { } model) continue;
            foreach (var m in model.SyntaxTree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                if (m.Parent is InterfaceDeclarationSyntax && (m.Body != null || m.ExpressionBody != null)
                    && !m.Modifiers.Any(x => x.IsKind(SyntaxKind.StaticKeyword) || x.IsKind(SyntaxKind.PrivateKeyword))
                    && model.GetDeclaredSymbol(m) is { } sym)
                    defaults.Add((sym, m, f, model));
        }
        if (defaults.Count == 0) return 0;

        foreach (var f in files)
        {
            if (sem.GetModel(f) is not { } model) continue;
            foreach (var cls in model.SyntaxTree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(cls) is not INamedTypeSymbol ct) continue;
                var added = new StringBuilder();
                foreach (var (sym, decl, _, _) in defaults)
                {
                    // The class that first implements the interface (also through a derived
                    // interface, class C : IB with IB : IA); its subclasses inherit the copy.
                    if (!ct.AllInterfaces.Contains(sym.ContainingType, SymbolEqualityComparer.Default)) continue;
                    if (ct.BaseType != null && ct.BaseType.AllInterfaces.Contains(sym.ContainingType, SymbolEqualityComparer.Default)) continue;
                    var impl = ct.FindImplementationForInterfaceMember(sym);
                    if (impl != null && !SymbolEqualityComparer.Default.Equals(impl, sym)) continue;   // own implementation
                    added.Append(' ').Append(OneLine(decl));
                }
                if (added.Length == 0) continue;
                edits[f].Add(new Edit(cls.CloseBraceToken.SpanStart, 0, added.ToString() + " "));
                count++;
            }
        }
        foreach (var (_, decl, f, _) in defaults)
        {
            // `string D() => …;` / `string D() { … }` → `string D();`
            var start = decl.ExpressionBody?.SpanStart ?? decl.Body!.SpanStart;
            var end = decl.Span.End;
            var removed = decl.SyntaxTree.GetText().ToString(Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(start, end));
            edits[f].Add(new Edit(start, end - start, ";" + new string('\n', removed.Count(c => c == '\n'))));
            count++;
        }
        return count;
    }

    /// The method as `public …` on one line, without comments.
    private static string OneLine(MethodDeclarationSyntax m)
    {
        var clean = m.ReplaceTrivia(m.DescendantTrivia(descendIntoTrivia: true).Where(t =>
                t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.EndOfLineTrivia)),
            (_, _) => SyntaxFactory.Space);
        var mods = string.Join(" ", clean.Modifiers.Where(x => !x.IsKind(SyntaxKind.PublicKeyword) && !x.IsKind(SyntaxKind.VirtualKeyword)).Select(x => x.Text));
        var body = clean.Body != null ? clean.Body.ToString() : clean.ExpressionBody!.ToString() + ";";
        // Line breaks between tokens are gone with the trivia; those inside a multi-line
        // string stay (they are its text).
        return "public " + mods + " " + clean.ReturnType + " " + clean.Identifier.Text + clean.TypeParameterList
                + clean.ParameterList + clean.ConstraintClauses + " " + body;
    }

    // ── delegate types ──────────────────────────────────────────────────────

    private static string? DelegateAsFunc(INamedTypeSymbol d)
    {
        var invoke = d.DelegateInvokeMethod;
        if (invoke == null || d.IsGenericType || invoke.Parameters.Length > 16
            || invoke.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams)
            || invoke.ReturnsByRef)
            return null;
        var args = invoke.Parameters.Select(p => p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)).ToList();
        if (invoke.ReturnsVoid)
            return args.Count == 0 ? "Action" : "Action<" + string.Join(", ", args) + ">";
        args.Add(invoke.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        return "Func<" + string.Join(", ", args) + ">";
    }

    // ── local functions ─────────────────────────────────────────────────────

    /// A local function that only uses its own parameters/locals, fields and `this`.
    private static bool IsLiftable(LocalFunctionStatementSyntax lf, SemanticModel model)
    {
        if (lf.TypeParameterList != null) return false;
        if (lf.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() == null) return false;
        if (model.GetDeclaredSymbol(lf) is not IMethodSymbol self) return false;
        foreach (var id in lf.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            var s = model.GetSymbolInfo(id).Symbol;
            if (s is ILocalSymbol or IParameterSymbol
                && !SymbolEqualityComparer.Default.Equals(s.ContainingSymbol, self)
                && !IsInside(s.ContainingSymbol, self))
                return false;   // uses a local of the enclosing method
        }
        return true;
    }

    private static bool IsInside(ISymbol? s, IMethodSymbol self)
    {
        for (; s != null; s = s.ContainingSymbol)
            if (SymbolEqualityComparer.Default.Equals(s, self)) return true;
        return false;
    }

    private static int LowerLocalFunctions(SyntaxNode root, SemanticModel model, List<Edit> edits,
        Dictionary<(string, int), StringBuilder> inserts, string file)
    {
        var liftable = root.DescendantNodes().OfType<LocalFunctionStatementSyntax>()
            .Where(lf => IsLiftable(lf, model)).ToList();
        if (liftable.Count == 0) return 0;

        var names = new Dictionary<IMethodSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var lf in liftable)
        {
            var outer = lf.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault();
            var outerName = outer switch
            {
                MethodDeclarationSyntax m => m.Identifier.Text,
                ConstructorDeclarationSyntax => "Ctor",
                _ => "Member",
            };
            names[(IMethodSymbol)model.GetDeclaredSymbol(lf)!] = outerName + "__" + lf.Identifier.Text;
        }

        // Renamed calls (outside the lifted bodies; inside they are renamed below).
        foreach (var id in root.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (model.GetSymbolInfo(id).Symbol is not IMethodSymbol m || !names.TryGetValue(m, out var n)) continue;
            if (liftable.Any(lf => lf.Span.Contains(id.Span))) continue;
            edits.Add(new Edit(id.SpanStart, id.Span.Length, n));
        }

        foreach (var lf in liftable)
        {
            var self = (IMethodSymbol)model.GetDeclaredSymbol(lf)!;
            var outerStatic = lf.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault()?
                .Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)) == true;
            var isStatic = outerStatic || lf.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));

            // The body with nested renames, relative to the local function.
            var local = new List<Edit>();
            int Rel(int p) => p - lf.SpanStart;
            foreach (var id in lf.DescendantNodes().OfType<IdentifierNameSyntax>())
                if (model.GetSymbolInfo(id).Symbol is IMethodSymbol m && names.TryGetValue(m, out var n))
                    local.Add(new Edit(Rel(id.SpanStart), id.Span.Length, n));
            local.Add(new Edit(Rel(lf.Identifier.SpanStart), lf.Identifier.Span.Length, names[self]));
            foreach (var mod in lf.Modifiers)
                local.Add(new Edit(Rel(mod.SpanStart), mod.Span.Length, ""));
            var text = Apply(lf.ToString(), local).Trim();

            var type = lf.Ancestors().OfType<TypeDeclarationSyntax>().First();
            var at = (file, type.CloseBraceToken.SpanStart);
            if (!inserts.TryGetValue(at, out var sb)) inserts[at] = sb = new StringBuilder();
            sb.Append("\n    private ").Append(isStatic ? "static " : "").Append(text).Append('\n');

            edits.Add(Blank(lf, model));
        }
        return liftable.Count;
    }

    // ── variables shared with lambdas ───────────────────────────────────────

    /// A local or parameter captured by a lambda and modified anywhere becomes a
    /// shared object, as the C# compiler does it (closures copy captured values):
    ///   int z = 0; Action a = () => z++;   →   var z = new __Ref_int(0); … z.V++ …
    private static int BoxMutatedCaptures(SyntaxNode root, SemanticModel model, List<Edit> edits,
        Dictionary<string, string> refTypes)
    {
        var captured = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var lam in root.DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>())
        {
            DataFlowAnalysis? flow;
            try { flow = model.AnalyzeDataFlow(lam); } catch { continue; }
            if (flow is not { Succeeded: true }) continue;
            foreach (var s in flow.CapturedInside)
                if (s is ILocalSymbol or IParameterSymbol) captured.Add(s);
        }

        int count = 0;
        foreach (var sym in captured)
        {
            if (!IsWritten(sym, root, model)) continue;   // read-only: a copy is exact
            var type = sym is ILocalSymbol l ? l.Type : ((IParameterSymbol)sym).Type;
            if (type is IErrorTypeSymbol || sym is IParameterSymbol { RefKind: not RefKind.None }) continue;
            var typeText = Display(type);
            var refName = "__Ref_" + Suffix(typeText);

            string access;
            if (sym is ILocalSymbol)
            {
                if (sym.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax decl
                    || decl.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } vd
                    || vd.Parent is not LocalDeclarationStatementSyntax)
                    continue;   // foreach/out/pattern variables, multiple declarators
                edits.Add(new Edit(vd.Type.SpanStart, vd.Type.Span.Length, "var"));
                if (decl.Initializer != null)
                    edits.Add(new Edit(decl.Initializer.Value.SpanStart, decl.Initializer.Value.Span.Length,
                        $"new {refName}({decl.Initializer.Value})"));
                else
                    edits.Add(new Edit(decl.Identifier.Span.End, 0, $" = new {refName}(default({typeText}))"));
                access = sym.Name + ".V";
            }
            else
            {
                // A parameter: copied into a shared object at the start of the body.
                var owner = sym.ContainingSymbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
                var body = owner switch
                {
                    BaseMethodDeclarationSyntax m => m.Body,
                    LocalFunctionStatementSyntax lf => lf.Body,
                    _ => null,
                };
                if (body == null) continue;
                var boxed = sym.Name + "__r";
                edits.Add(new Edit(body.OpenBraceToken.Span.End, 0, $" var {boxed} = new {refName}({sym.Name});"));
                access = boxed + ".V";
            }

            foreach (var id in root.DescendantNodes().OfType<IdentifierNameSyntax>())
                if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(id).Symbol, sym))
                    edits.Add(new Edit(id.SpanStart, id.Span.Length, access));
            refTypes[refName] = typeText;
            count++;
        }
        return count;
    }

    private static bool IsWritten(ISymbol sym, SyntaxNode root, SemanticModel model)
    {
        bool Is(ExpressionSyntax e) => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(e).Symbol, sym);
        foreach (var n in root.DescendantNodes())
        {
            switch (n)
            {
                case AssignmentExpressionSyntax a when Is(a.Left):
                    return true;
                case PostfixUnaryExpressionSyntax p when (p.IsKind(SyntaxKind.PostIncrementExpression)
                                                          || p.IsKind(SyntaxKind.PostDecrementExpression)) && Is(p.Operand):
                    return true;
                case PrefixUnaryExpressionSyntax p when (p.IsKind(SyntaxKind.PreIncrementExpression)
                                                         || p.IsKind(SyntaxKind.PreDecrementExpression)) && Is(p.Operand):
                    return true;
                case ArgumentSyntax arg when !arg.RefKindKeyword.IsKind(SyntaxKind.None) && Is(arg.Expression):
                    return true;
            }
        }
        return false;
    }

    /// Class-name suffix for a type: int → int, string → str, List<int> → List_int.
    private static string Suffix(string t) =>
        t == "string" ? "str"
        : System.Text.RegularExpressions.Regex.Replace(t.Replace("[]", "Arr"), @"[^A-Za-z0-9]+", "_").Trim('_');

    // ── collection expressions ──────────────────────────────────────────────

    private static string? LowerCollection(CollectionExpressionSyntax ce, SemanticModel model)
    {
        if (ce.Elements.Any(e => e is not ExpressionElementSyntax)) return null;   // spread ..x
        var target = model.GetTypeInfo(ce).ConvertedType;
        var items = string.Join(", ", ce.Elements.Cast<ExpressionElementSyntax>().Select(e => e.Expression.ToString()));
        if (target is IArrayTypeSymbol arr)
        {
            var elem = Display(arr.ElementType);
            return ce.Elements.Count == 0 ? $"new {elem}[0]" : $"new {elem}[] {{ {items} }}";
        }
        if (target is INamedTypeSymbol { TypeArguments.Length: 1 } nt)
        {
            var elem = Display(nt.TypeArguments[0]);
            var kind = nt.Name switch
            {
                "List" or "IList" or "IEnumerable" or "ICollection" or "IReadOnlyList" or "IReadOnlyCollection" => "List",
                "HashSet" or "ISet" => "HashSet",
                "Stack" => "Stack",
                "Queue" => "Queue",
                _ => null,
            };
            if (kind == null) return null;
            return ce.Elements.Count == 0 || kind is "Stack" or "Queue"
                ? (ce.Elements.Count == 0 ? $"new {kind}<{elem}>()" : null)
                : $"new {kind}<{elem}> {{ {items} }}";
        }
        return null;
    }

    // ── with ────────────────────────────────────────────────────────────────

    private static string? LowerWith(WithExpressionSyntax we, SemanticModel model)
    {
        if (!IsSimple(we.Expression)) return null;   // would be evaluated more than once
        if (model.GetTypeInfo(we).Type is not INamedTypeSymbol { IsRecord: true } rec) return null;
        var decl = rec.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<RecordDeclarationSyntax>()
            .FirstOrDefault(r => r.ParameterList != null);
        if (decl == null) return null;
        var parameters = decl.ParameterList!.Parameters.Select(p => p.Identifier.Text).ToList();
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in we.Initializer.Expressions)
        {
            if (e is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } a
                || !parameters.Contains(name.Identifier.Text))
                return null;   // only the positional members
            given[name.Identifier.Text] = a.Right.ToString();
        }
        var src = we.Expression.ToString();
        var args = parameters.Select(p => given.TryGetValue(p, out var v) ? v : src + "." + p);
        return $"new {Display(rec)}({string.Join(", ", args)})";
    }

    /// `GetDog() with { Age = 4 }`: the receiver evaluated once, through a lambda.
    private static string? LowerWithAny(WithExpressionSyntax we, SemanticModel model, ref bool needsWith)
    {
        if (model.GetTypeInfo(we).Type is not INamedTypeSymbol { IsRecord: true } rec) return null;
        var decl = rec.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<RecordDeclarationSyntax>()
            .FirstOrDefault(r => r.ParameterList != null);
        if (decl == null) return null;
        var parameters = decl.ParameterList!.Parameters.Select(p => p.Identifier.Text).ToList();
        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in we.Initializer.Expressions)
        {
            if (e is not AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } a
                || !parameters.Contains(name.Identifier.Text))
                return null;
            given[name.Identifier.Text] = a.Right.ToString();
        }
        needsWith = true;
        var t = Display(rec);
        var args = parameters.Select(p => given.TryGetValue(p, out var v) ? v : "recW." + p);
        return $"CS2SX_With.Of<{t}>({we.Expression}, recW => new {t}({string.Join(", ", args)}))";
    }

    // ── records that need class semantics ───────────────────────────────────

    /// A record class that takes part in inheritance (has or is a base record), has
    /// abstract/virtual members, or is stored as object / tested as a pattern from one
    /// becomes an ordinary class with the members C# would generate. Other records keep
    /// their direct C translation.
    private static int LowerRecordsToClasses(IReadOnlyList<string> files, SemanticModelBuilder sem, Dictionary<string, List<Edit>> edits)
    {
        var all = new List<(RecordDeclarationSyntax decl, INamedTypeSymbol sym, string file, SemanticModel model)>();
        foreach (var f in files)
            if (sem.GetModel(f) is { } model)
                foreach (var r in model.SyntaxTree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>())
                    if (!r.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) && r.TypeParameterList == null
                        && model.GetDeclaredSymbol(r) is INamedTypeSymbol sym)
                        all.Add((r, sym, f, model));
        if (all.Count == 0) return 0;

        var lower = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var (decl, sym, _, _) in all)
        {
            if (sym.BaseType is { IsRecord: true } || sym.IsAbstract
                || decl.Members.Any(m => m.Modifiers.Any(x => x.IsKind(SyntaxKind.AbstractKeyword) || x.IsKind(SyntaxKind.VirtualKeyword))))
                lower.Add(sym);
            if (sym.BaseType is { IsRecord: true } b && b.Locations.Any(l => l.IsInSource)) lower.Add(b.OriginalDefinition);
        }
        // stored as object, or a pattern / cast from object to it
        foreach (var f in files)
        {
            if (sem.GetModel(f) is not { } model) continue;
            foreach (var n in model.SyntaxTree.GetRoot().DescendantNodes())
            {
                ITypeSymbol? used = n switch
                {
                    ExpressionSyntax x when model.GetTypeInfo(x).ConvertedType?.SpecialType == SpecialType.System_Object
                        && !IsTextUse(x, model) => model.GetTypeInfo(x).Type,
                    DeclarationPatternSyntax dp => model.GetTypeInfo(dp.Type).Type,
                    RecursivePatternSyntax { Type: { } rt } => model.GetTypeInfo(rt).Type,
                    TypePatternSyntax tp => model.GetTypeInfo(tp.Type).Type,
                    _ => null,
                };
                if (used is INamedTypeSymbol { IsRecord: true, TypeKind: TypeKind.Class } ur && all.Any(a => SymbolEqualityComparer.Default.Equals(a.sym, ur)))
                    lower.Add(ur);
            }
        }
        // the whole chain of a lowered record is lowered
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (var (_, sym, _, _) in all)
            {
                if (lower.Contains(sym)) continue;
                // derives from a lowered record, or holds one in a member: its value
                // comparison calls the lowered record's operator ==
                bool holds = sym.GetMembers().OfType<IPropertySymbol>().Any(m => m.Type.OriginalDefinition is INamedTypeSymbol mt && lower.Contains(mt))
                          || sym.GetMembers().OfType<IFieldSymbol>().Any(m => m.Type.OriginalDefinition is INamedTypeSymbol mt && lower.Contains(mt));
                if ((sym.BaseType is { } b2 && lower.Contains(b2)) || holds) { lower.Add(sym); grew = true; }
            }
        }

        // "x" + rec, $"{rec}", Console.WriteLine(rec): only turned into text, not stored as object
        static bool IsTextUse(ExpressionSyntax x, SemanticModel model)
        {
            var parent = x.Parent;
            while (parent is ParenthesizedExpressionSyntax) parent = parent.Parent;
            if (parent is InterpolationSyntax) return true;
            if (parent is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } add
                && model.GetTypeInfo(add).Type?.SpecialType == SpecialType.System_String) return true;
            if (parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax inv } }
                && model.GetSymbolInfo(inv).Symbol is IMethodSymbol callee
                && !callee.ContainingType.Locations.Any(l => l.IsInSource)
                && callee.ContainingType.ToDisplayString() is "System.Console" or "System.String" or "System.Text.StringBuilder")
                return true;
            return false;
        }

        int count = 0;
        int kind = 0;
        foreach (var (decl, sym, file, model) in all)
        {
            if (!lower.Contains(sym)) continue;
            kind++;
            var list = edits[file];
            var name = sym.Name;
            // record → class (record class → class)
            var kw = decl.ClassOrStructKeyword.IsKind(SyntaxKind.ClassKeyword)
                ? Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(decl.Keyword.SpanStart, decl.ClassOrStructKeyword.Span.End)
                : decl.Keyword.Span;
            list.Add(new Edit(kw.Start, kw.Length, "class"));
            var parms = decl.ParameterList?.Parameters.ToList() ?? new List<ParameterSyntax>();
            if (decl.ParameterList != null) list.Add(new Edit(decl.ParameterList.SpanStart, decl.ParameterList.Span.Length, ""));
            string baseCall = "";
            if (decl.BaseList?.Types.FirstOrDefault() is PrimaryConstructorBaseTypeSyntax pb)
            {
                baseCall = " : base" + pb.ArgumentList;
                list.Add(new Edit(pb.ArgumentList.SpanStart, pb.ArgumentList.Span.Length, ""));
            }
            var baseRec = sym.BaseType is { IsRecord: true } br && lower.Contains(br) ? br : null;
            bool HasOwn(string n) => decl.Members.Any(m => m switch
            {
                PropertyDeclarationSyntax pr => pr.Identifier.Text == n,
                FieldDeclarationSyntax fd => fd.Declaration.Variables.Any(v => v.Identifier.Text == n),
                MethodDeclarationSyntax md => md.Identifier.Text == n,
                _ => false,
            });
            bool Inherited(string n) => baseRec != null && baseRec.GetMembers(n).OfType<IPropertySymbol>().Any();

            var g = new StringBuilder(" ");
            var ownProps = new List<(string type, string name)>();
            foreach (var pa in parms)
            {
                var pn = pa.Identifier.Text;
                if (HasOwn(pn) || Inherited(pn)) continue;
                var pt = model.GetDeclaredSymbol(pa)?.Type is { } ts ? Display(ts) : pa.Type!.ToString();
                ownProps.Add((pt, pn));
                g.Append($"public {pt} {pn} {{ get; set; }} ");
            }
            if (parms.Count > 0)
            {
                var plist = string.Join(", ", parms.Select(pa => (model.GetDeclaredSymbol(pa)?.Type is { } ts ? Display(ts) : pa.Type!.ToString()) + " " + pa.Identifier.Text));
                var assigns = string.Concat(ownProps.Select(op => $"this.{op.name} = {op.name}; "));
                g.Append($"public {name}({plist}){baseCall} {{ {assigns}}} ");
                // Deconstruct over the positional members
                var outs = string.Join(", ", parms.Select(pa => "out " + (model.GetDeclaredSymbol(pa)?.Type is { } ts ? Display(ts) : pa.Type!.ToString()) + " recD" + pa.Identifier.Text));
                var sets = string.Concat(parms.Select(pa => $"recD{pa.Identifier.Text} = this.{pa.Identifier.Text}; "));
                if (!HasOwn("Deconstruct")) g.Append($"public void Deconstruct({outs}) {{ {sets}}} ");
            }
            // members shown and compared: positional and public instance members of this level
            var shown = new List<string>();
            shown.AddRange(ownProps.Select(op => op.name));
            foreach (var m in decl.Members)
                if (m is PropertyDeclarationSyntax pr && pr.Modifiers.Any(x => x.IsKind(SyntaxKind.PublicKeyword)) && !pr.Modifiers.Any(x => x.IsKind(SyntaxKind.StaticKeyword))
                    && pr.ExpressionBody == null && pr.AccessorList?.Accessors.All(a => a.Body == null && a.ExpressionBody == null) == true)
                    shown.Add(pr.Identifier.Text);
                else if (m is FieldDeclarationSyntax fd && fd.Modifiers.Any(x => x.IsKind(SyntaxKind.PublicKeyword)) && !fd.Modifiers.Any(x => x.IsKind(SyntaxKind.StaticKeyword) || x.IsKind(SyntaxKind.ConstKeyword)))
                    shown.AddRange(fd.Declaration.Variables.Select(v => v.Identifier.Text));
            // PrintMembers chain → ToString like .NET: "Dog { Name = Bello, Age = 4 }"
            var own = string.Join(" + \", \" + ", shown.Select(s => $"\"{s} = \" + {s}"));
            var print = baseRec != null
                ? (shown.Count > 0 ? $"base.RecPrintMembers() + \", \" + {own}" : "base.RecPrintMembers()")
                : (shown.Count > 0 ? own : "\"\"");
            g.Append($"protected {(baseRec != null ? "override" : "virtual")} string RecPrintMembers() => {print}; ");
            if (!HasOwn("ToString"))
                g.Append($"public override string ToString() {{ string recM = RecPrintMembers(); return recM.Length == 0 ? \"{name} {{ }}\" : \"{name} {{ \" + recM + \" }}\"; }} ");
            // value equality, the runtime type included (EqualityContract): RecKind()
            g.Append($"protected {(baseRec != null ? "override" : "virtual")} int RecKind() => {kind}; ");
            var cmp = string.Concat(shown.Select(s => $" && {s} == recO.{s}"));
            if (baseRec != null)
                g.Append($"public bool Equals({name}? recO) => recO is not null && base.Equals(recO){cmp}; ");
            else
                g.Append($"public bool Equals({name}? recO) => recO is not null && RecKind() == recO.RecKind(){cmp}; ");
            g.Append($"public static bool operator ==({name}? recA, {name}? recB) => ReferenceEquals(recA, recB) || (recA is not null && recA.Equals(recB)); ");
            g.Append($"public static bool operator !=({name}? recA, {name}? recB) => !(recA == recB); ");

            if (decl.CloseBraceToken.IsKind(SyntaxKind.None) || decl.OpenBraceToken.IsKind(SyntaxKind.None))
                list.Add(new Edit(decl.SemicolonToken.SpanStart, decl.SemicolonToken.Span.Length, "{" + g + "}"));
            else
                list.Add(new Edit(decl.CloseBraceToken.SpanStart, 0, g.ToString()));
            count++;
        }
        return count;
    }

    private static bool IsSimple(ExpressionSyntax e) => e switch
    {
        IdentifierNameSyntax or ThisExpressionSyntax => true,
        MemberAccessExpressionSyntax ma => IsSimple(ma.Expression),
        ParenthesizedExpressionSyntax p => IsSimple(p.Expression),
        _ => false,
    };

    // ── foreach over a range ────────────────────────────────────────────────

    private static string? LowerForEachRange(ForEachStatementSyntax fe, SemanticModel model)
    {
        if (fe.Expression is not RangeExpressionSyntax { LeftOperand: { } from, RightOperand: { } to }) return null;
        if (from.IsKind(SyntaxKind.IndexExpression) || to.IsKind(SyntaxKind.IndexExpression)) return null;
        var v = fe.Identifier.Text;
        return $"for (int {v} = ({from}); {v} < ({to}); {v}++)";
    }

    // ── ranges and ^ on strings, lists, arrays ──────────────────────────────

    private static string? LowerIndexing(ElementAccessExpressionSyntax ea, SemanticModel model)
    {
        if (ea.ArgumentList.Arguments.Count != 1) return null;
        var arg = ea.ArgumentList.Arguments[0].Expression;
        if (arg is not RangeExpressionSyntax && !arg.IsKind(SyntaxKind.IndexExpression)) return null;
        if (!IsSimple(ea.Expression)) return null;
        var recvType = model.GetTypeInfo(ea.Expression).Type;
        var recv = ea.Expression.ToString();
        string? length = recvType switch
        {
            { SpecialType: SpecialType.System_String } => recv + ".Length",
            IArrayTypeSymbol => recv + ".Length",
            INamedTypeSymbol { Name: "List" } => recv + ".Count",
            _ => null,
        };
        if (length == null) return null;

        string Index(ExpressionSyntax e) => e is PrefixUnaryExpressionSyntax p && p.IsKind(SyntaxKind.IndexExpression)
            ? $"{length} - ({p.Operand})" : $"({e})";

        if (arg is PrefixUnaryExpressionSyntax hat)   // s[^1]
            return $"{recv}[{Index(hat)}]";

        var r = (RangeExpressionSyntax)arg;
        var start = r.LeftOperand != null ? Index(r.LeftOperand) : "0";
        var end = r.RightOperand != null ? Index(r.RightOperand) : length;
        return recvType switch
        {
            { SpecialType: SpecialType.System_String } => $"{recv}.Substring({start}, ({end}) - ({start}))",
            INamedTypeSymbol { Name: "List" } => $"{recv}.GetRange({start}, ({end}) - ({start}))",
            _ => null,   // array slices: no cheap equivalent
        };
    }

    private static string Display(ITypeSymbol t) => t.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
