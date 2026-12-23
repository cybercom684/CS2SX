// Datei: Transpiler/CSharpToC.cs
//
// FIX: VisitMethodDeclaration() ruft _ctx.FlushLambdaPreludes() auf,
//      BEVOR die Methodensignatur in den Output geschrieben wird.
//      Das ist der zentrale Flush-Punkt für alle Lambda-Preludes
//      (Struct-Defs + statische Hilfsfunktionen), die LambdaLifter
//      während der Transpilierung des Methoden-Bodys gesammelt hat.
//
//      Ablauf:
//        1. Methoden-Body wird transpiliert → Lambdas erzeugen Preludes
//           in _ctx.PendingLambdaPreludes (via LambdaLifter.LiftLambda())
//        2. FlushLambdaPreludes() schreibt alle Preludes VOR die Signatur
//        3. Signatur + Body werden normal geschrieben
//
//      Das ersetzt den alten O(n²)-StringWriter-Rewrite in ExpressionWriter.

using System.Xml.Linq;
using CS2SX.Core;
using CS2SX.Logging;
using CS2SX.Transpiler.Handlers;
using CS2SX.Transpiler.Strategies;
using CS2SX.Transpiler.Writers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CS2SX.Transpiler;

public sealed class CSharpToC : CSharpSyntaxWalker
{
    public enum TranspileMode
    {
        HeaderOnly, Implementation
    }

    private readonly TranspileMode _mode;
    private readonly TranspilerContext _ctx;
    private readonly ExpressionWriter _exprWriter;
    private readonly StatementWriter _stmtWriter;
    private string _sourceFilePath = string.Empty;

    private const string SwitchAppBase = "SwitchApp";

    private readonly IConstructorStrategy[] _constructorStrategies;

    private readonly GenericInstantiationCollector? _genericCollector;
    private readonly InterfaceExpander? _interfaceExpander;
    private readonly ExtensionMethodHandler _extensionHandler;

    // ── Konstruktoren ─────────────────────────────────────────────────────────

    public CSharpToC(TranspileMode mode = TranspileMode.Implementation)
    {
        _mode = mode;
        _ctx = new TranspilerContext(new StringWriter());
        _extensionHandler = new ExtensionMethodHandler();
        _exprWriter = new ExpressionWriter(_ctx, _extensionHandler);
        _stmtWriter = new StatementWriter(_ctx, _exprWriter);
        _constructorStrategies = BuildStrategies();
    }

    public CSharpToC(
        TranspileMode mode,
        GenericInstantiationCollector collector,
        InterfaceExpander interfaceExpander,
        DiagnosticReporter? sharedDiagnostics = null)
    {
        _mode = mode;
        _ctx = new TranspilerContext(new StringWriter(), sharedDiagnostics);
        _genericCollector = collector;
        _interfaceExpander = interfaceExpander;
        _extensionHandler = new ExtensionMethodHandler(collector.ExtensionMethods);
        _exprWriter = new ExpressionWriter(_ctx, _extensionHandler);
        _stmtWriter = new StatementWriter(_ctx, _exprWriter);
        _constructorStrategies = BuildStrategies();

        foreach (var ifaceName in collector.Interfaces.Keys)
            _ctx.InterfaceTypes.Add(ifaceName);
    }

    private IConstructorStrategy[] BuildStrategies() =>
    [
        new SwitchAppConstructorStrategy(),
        new ControlSubclassConstructorStrategy(),
        new DefaultConstructorStrategy(),
    ];

    // ── Öffentliche API ───────────────────────────────────────────────────────

    public TranspileResult Transpile(
        string csharpSource,
        string? filePath = null,
        SemanticModel? semanticModel = null)
    {
        _sourceFilePath = filePath ?? string.Empty;
        _ctx.CurrentFile = System.IO.Path.GetFileName(_sourceFilePath);
        _ctx.SemanticModel = semanticModel;

        var tree = semanticModel?.SyntaxTree
            ?? CSharpSyntaxTree.ParseText(csharpSource);

        _ctx.UsingStaticResolver.Collect(tree.GetRoot());
        // Sync type aliases (using X = Y;) into context
        _ctx.TypeAliases.Clear();
        foreach (var kv in _ctx.UsingStaticResolver.UsingAliases)
            _ctx.TypeAliases[kv.Key] = kv.Value;

        var diags = tree.GetDiagnostics()
            .Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
            .ToList();

        if (diags.Count > 0)
            foreach (var d in diags)
            {
                var lineSpan = d.Location.GetLineSpan();
                var line = lineSpan.StartLinePosition.Line + 1;
                Log.Error($"{_ctx.CurrentFile}({line}): CS{d.Id}: {d.GetMessage()}");
            }

        // Constructs without a C translation: errors with a workaround; the build
        // stops before GCC (see BuildPipeline).
        if (_mode == TranspileMode.Implementation)
            UnsupportedSyntax.Report(tree.GetRoot(), semanticModel, (node, message) =>
                _ctx.Diagnostics.Error(_ctx.CurrentFile,
                    node.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
                    message, node.ToString().Split('\n')[0].Trim()));

        Visit(tree.GetRoot());

        return new TranspileResult(
            _ctx.Out.ToString(),
            _ctx.Diagnostics.All);
    }

    // ── Namespace ─────────────────────────────────────────────────────────────

    public override void VisitNamespaceDeclaration(NamespaceDeclarationSyntax node)
        => base.VisitNamespaceDeclaration(node);

    public override void VisitFileScopedNamespaceDeclaration(FileScopedNamespaceDeclarationSyntax node)
        => base.VisitFileScopedNamespaceDeclaration(node);

    // ── Enum ──────────────────────────────────────────────────────────────────

    public override void VisitEnumDeclaration(EnumDeclarationSyntax node)
    {
        var enumName = node.Identifier.Text;

        // Always register so EnumDefs can be consulted for pointer-type decisions.
        var memberNames = new List<string>();
        foreach (var member in node.Members)
        {
            var mname = member.Identifier.Text;
            _ctx.EnumMembers.Add(mname);
            memberNames.Add(mname);
        }
        _ctx.EnumDefs[enumName] = memberNames;
        // Register as value type so NeedsPointerSuffix never adds * for enum fields/locals
        TypeRegistry.RegisterUserEnum(enumName);

        // The enum's full `typedef enum {…}` definition is emitted once into
        // _forward.h (see BuildPipeline.WriteForwardDeclarations) so it is visible
        // across all translation units. Emitting it per-file too would be a C
        // redefinition error, so we only register here.

        // Type info of a boxed value (`object o = Rank.Gold; o is Rank`), once per program.
        if (_mode == TranspileMode.Implementation)
        {
            _ctx.WriteLine($"static const char* {enumName}__boxstr(void* b) {{ return {enumName}_ToString(((CS2SX_Box*)b)->v.i); }}");
            _ctx.WriteLine($"const CS2SX_ClassInfo {enumName}_BoxInfo = {{ \"{enumName}\", NULL, {enumName}__boxstr }};");
        }

        // List<E>: a list of the enum's values (in this file's header, like structs).
        if (_mode == TranspileMode.HeaderOnly)
        {
            _ctx.WriteLine($"#ifndef CS2SX_LIST_{enumName}_DEFINED");
            _ctx.WriteLine($"#define CS2SX_LIST_{enumName}_DEFINED");
            _ctx.WriteLine($"CS2SX_LIST_DEFINE_HOOK_EQ({enumName}, {enumName}, CS2SX_ID, CS2SX_NOREF, CS2SX_EQ_MEM)");
            _ctx.WriteLine("#endif");
        }
    }

    // ── Klassen ───────────────────────────────────────────────────────────────

    public override void VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        _ctx.ClearClassContext();
        _ctx.CurrentClass = node.Identifier.Text;
        _ctx.CurrentBaseType = ResolveBaseClass(node);

        var lineSpan = node.GetLocation().GetLineSpan();
        _ctx.CurrentLine = lineSpan.StartLinePosition.Line + 1;

        if (_genericCollector != null
            && node.TypeParameterList?.Parameters.Count > 0)
        {
            Log.Debug($"CSharpToC: Generische Klasse '{node.Identifier.Text}' übersprungen");
            return;
        }

        bool isExtensionClass = node.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
            && node.Members.OfType<MethodDeclarationSyntax>().Any(m =>
                m.ParameterList.Parameters.FirstOrDefault()?.Modifiers
                    .Any(mod => mod.IsKind(SyntaxKind.ThisKeyword)) == true);

        var baseType = _ctx.CurrentBaseType;
        var isSwitchAppChild = baseType == SwitchAppBase;
        var isStaticClass = node.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));

        if (!string.IsNullOrEmpty(baseType) && baseType != SwitchAppBase)
            LoadBaseFields(baseType);

        // VTable override validation
        if (!string.IsNullOrEmpty(_ctx.CurrentBaseType)
            && _ctx.CurrentBaseType != SwitchAppBase
            && !IsControlSubclass(_ctx.CurrentBaseType)
            && _mode == TranspileMode.Implementation)
        {
            VTableBuilder.ValidateOverrides(node, _ctx.CurrentBaseType, _ctx);
        }

        CollectFieldTypes(node);

        if (_mode == TranspileMode.Implementation)
            CheckFootguns(node);

        if (VTableBuilder.HasVirtualMethods(node))
            _ctx.VTableTypes.Add(node.Identifier.Text);

        if (!string.IsNullOrEmpty(baseType)
            && _ctx.VTableTypes.Contains(baseType)
            && !IsControlSubclass(baseType)
            && baseType != SwitchAppBase)
        {
            _ctx.VTableTypes.Add(node.Identifier.Text);
        }

        if (_interfaceExpander != null
            && _interfaceExpander.ClassInterfaces.ContainsKey(node.Identifier.Text))
        {
            _ctx.VTableTypes.Add(node.Identifier.Text);
        }

        if (_mode == TranspileMode.HeaderOnly)
        {
            // Hoist nested enum declarations before the class struct so they are
            // declared before any field or method signature that references them.
            foreach (var nestedEnum in node.Members.OfType<EnumDeclarationSyntax>())
                VisitEnumDeclaration(nestedEnum);

            if (!isStaticClass && VTableBuilder.HasVirtualMethods(node))
                VTableBuilder.WriteVTableStruct(node, node.Identifier.Text, _ctx.Out);

            if (!isStaticClass)
                WriteStructDefinition(node, baseType);

            WriteFunctionSignatures(node, isSwitchAppChild, isStaticClass);

      

            // In WriteMethodBodies, also write operator bodies:
            

            if (!isStaticClass)
                WriteDestructor(node, _ctx.CurrentClass, baseType);

            foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
                if (!PropertyWriter.IsAutoProperty(prop))
                    PropertyWriter.WriteSignatures(prop, node.Identifier.Text, _ctx.Out);
            foreach (var ix in node.Members.OfType<IndexerDeclarationSyntax>())
                VisitIndexerDeclaration(ix);   // this[…]: T_get / T_set

            if (_interfaceExpander != null)
            {
                var ifaceDecls = _interfaceExpander.ExpandClassVTableDeclarations(node.Identifier.Text);
                if (!string.IsNullOrEmpty(ifaceDecls))
                    _ctx.Out.WriteLine(ifaceDecls);
            }
        }
        else
        {
            // Register nested enums for pointer-type decisions in method bodies.
            foreach (var nestedEnum in node.Members.OfType<EnumDeclarationSyntax>())
                VisitEnumDeclaration(nestedEnum);

            if (isStaticClass)
                WriteStaticFieldDefinitions(node, _ctx.CurrentClass);  // static classes need field defs
            else
                WriteConstructor(node);

            WriteMethodBodies(node);

            if (!isStaticClass)
                WriteDestructor(node, _ctx.CurrentClass, baseType);

            foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
                if (!PropertyWriter.IsAutoProperty(prop))
                    PropertyWriter.WriteImplementations(prop, node.Identifier.Text, _ctx, _exprWriter, _stmtWriter);
            foreach (var ix in node.Members.OfType<IndexerDeclarationSyntax>())
                VisitIndexerDeclaration(ix);

            if (!isStaticClass
                && !string.IsNullOrEmpty(baseType)
                && baseType != SwitchAppBase
                && !IsControlSubclass(baseType)
                && _ctx.VTableTypes.Contains(baseType)
                && _ctx.VTableRoot.ContainsKey(node.Identifier.Text))   // a class vtable, not only interfaces
            {
                // Use the vtable-declaring root as the instance's struct type
                // (overrides reuse the root's `_vtable`, so a 3-level chain must
                // not emit a nonexistent {immediateBase}_vtable).
                var vtType = _ctx.VTableRoot.TryGetValue(node.Identifier.Text, out var vr)
                    ? vr : baseType;
                VTableBuilder.WriteVTableInstance(node, node.Identifier.Text, vtType, _ctx.Out, _ctx.SemanticModel);
            }

            if (_interfaceExpander != null)
            {
                var ifaceImpls = _interfaceExpander.ExpandClassVTableInstances(
                    node.Identifier.Text, node);
                if (!string.IsNullOrEmpty(ifaceImpls))
                    _ctx.Out.WriteLine(ifaceImpls);
            }
        }

        _ctx.ClearClassContext();

        // Nested classes become ordinary C types named after their simple name
        // (Outer.Inner → Inner), emitted after the outer class.
        foreach (var nested in node.Members.OfType<ClassDeclarationSyntax>())
            VisitClassDeclaration(nested);
    }

    /// Initial value of a class field: strings get their own marked copy (see
    /// CS2SX_STR_STORE), reference-counted objects a reference.
    private string FieldInit(ExpressionSyntax value, string code)
    {
        try
        {
            if (code != "NULL"
                && _ctx.SemanticModel?.GetTypeInfo(value).ConvertedType?.SpecialType == SpecialType.System_String)
                return "CS2SX_StrOwn(" + code + ")";
        }
        catch { }
        try
        {
            if (_ctx.SemanticModel?.GetTypeInfo(value).ConvertedType is INamedTypeSymbol { TypeKind: TypeKind.Struct } st
                && Arc.StructHasRefs(st))
                return Arc.ValueCName(st) + "_KeepV(" + code + ")";
        }
        catch { }
        return Arc.RetainAny(value, code, _ctx);
    }

    /// Frame of the C# call trace for the current function (cs2sx_exc.h): shows up as
    /// "at Class.Method (File.cs:line)" in exception stack traces.
    internal void WriteTraceFrame(string member)
    {
        var owner = string.IsNullOrEmpty(_ctx.CurrentClass) ? "" : _ctx.CurrentClass + ".";
        _ctx.WriteLine($"CS2SX_TRACE(\"{owner}{member}\", \"{_ctx.CurrentFile}\");");
    }

    private INamedTypeSymbol? DeclaredSymbol(ClassDeclarationSyntax node)
    {
        try { return _ctx.SemanticModel?.GetDeclaredSymbol(node); }
        catch { return null; }
    }

    private void WriteDestructor(ClassDeclarationSyntax node, string name, string baseType)
    {
        var sym = DeclaredSymbol(node);
        if (Arc.UsesDispose(sym))
        {
            WriteArcLifecycle(node, name, baseType, Arc.Root(sym)!);
            return;
        }

        bool isRootClass = string.IsNullOrEmpty(baseType);

        if (_mode == TranspileMode.HeaderOnly)
        {
            _ctx.Out.WriteLine($"void {name}_Free({name}* self);");
            if (isRootClass)
                _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self);");
            return;
        }

        _ctx.Out.WriteLine($"void {name}_Free({name}* self)");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();
        _ctx.WriteLine("if (!self) return;");
        if (isRootClass)
            _ctx.WriteLine("if (--self->_rc > 0) return;");
        WriteFieldCleanup(node, name);

        // When a base _Free is called it chains up to the root class which calls free(self).
        // Calling free(self) again here would be a double-free. Only the root class frees memory.
        bool delegatedToBase = !string.IsNullOrEmpty(baseType)
            && baseType != "SwitchApp"
            && !IsControlSubclass(baseType)
            && !_ctx.InterfaceTypes.Contains(baseType); // interface base has no _Free chain

        if (delegatedToBase)
            _ctx.WriteLine($"{baseType}_Free(({baseType}*)self);");
        else
            _ctx.WriteLine("free(self);");
        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        if (isRootClass)
        {
            _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self)");
            _ctx.Out.WriteLine("{");
            _ctx.Out.WriteLine($"    if (self) self->_rc++;");
            _ctx.Out.WriteLine($"    return self;");
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();
        }
    }

    /// The C function of the nearest `override string ToString()` in the class or its
    /// base classes (CS2SX_ClassInfo.str: "" + obj, obj.ToString()); null: the class name.
    private string? EffectiveToString(ClassDeclarationSyntax node, string name)
    {
        if (Build.ProjectTypeScanner.OverridesToString(node)) return name + "_ToString";
        if (_ctx.SemanticModel?.GetDeclaredSymbol(node) is not INamedTypeSymbol sym) return null;
        for (var t = sym.BaseType; t != null && t.SpecialType == SpecialType.None
             && t.Locations.Any(l => l.IsInSource); t = t.BaseType)
            if (t.GetMembers("ToString").OfType<IMethodSymbol>()
                    .Any(m => m.IsOverride && m.Parameters.Length == 0 && !m.IsStatic))
                return t.Name + "_ToString";
        return null;
    }

    /// Reference-counted user class (see <see cref="Arc"/>):
    ///   T__Destroy — releases T's own fields, then the base's (no memory freed)
    ///   T_Free    — drops one reference; at zero runs the dynamic type's __Destroy, frees
    ///   T_Retain  — takes one reference
    /// Free/Retain work on the root's counter, so any static type in the chain is fine.
    private void WriteArcLifecycle(ClassDeclarationSyntax node, string name, string baseType, string root)
    {
        bool hasBase = !string.IsNullOrEmpty(baseType);
        if (_mode == TranspileMode.HeaderOnly)
        {
            _ctx.Out.WriteLine($"void {name}__Destroy({name}* self);");
            _ctx.Out.WriteLine($"extern const CS2SX_ClassInfo {name}_ClassInfo;");
            _ctx.Out.WriteLine($"void {name}_Gc(void* self, CS2SX_GcVisit visit);");
            if (!hasBase)
                _ctx.Out.WriteLine($"extern const CS2SX_GcKind {name}_GcKind;");
            _ctx.Out.WriteLine($"void {name}_Free({name}* self);");
            _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self);");
            return;
        }

        // Run-time type (x is T): linked to the base class.
        var strFn = EffectiveToString(node, name);
        _ctx.Out.WriteLine($"const CS2SX_ClassInfo {name}_ClassInfo = {{ \"{name}\", {(hasBase && TypeRegistry.ArcRoot(baseType) != null ? "&" + baseType + "_ClassInfo" : "NULL")}, "
            + (strFn != null ? $"(const char* (*)(void*)){strFn}" : "NULL") + " };");
        _ctx.Out.WriteLine();

        // Cycle collection (CS2SX_GcKind): visit the objects and lists of objects
        // this class's fields hold, or — visit == NULL — give them up.
        _ctx.Out.WriteLine($"void {name}_Gc(void* _self, CS2SX_GcVisit visit)");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();
        _ctx.WriteLine($"{name}* self = ({name}*)_self; (void)self;");
        foreach (var (expr, kind, release, array) in TracedFields(node))
        {
            if (array)
            {
                // Array fields: every element is a reference of the object.
                _ctx.WriteLine($"for (int _ai = 0; {expr} && _ai < CS2SX_ArrLen({expr}); _ai++) {{");
                _ctx.WriteLine($"    if (visit) visit((void*){expr}[_ai], &{kind});");
                _ctx.WriteLine($"    else if ({expr}[_ai]) {{ void* _o = (void*){expr}[_ai]; {expr}[_ai] = NULL; {release}(_o); }} }}");
                continue;
            }
            _ctx.WriteLine($"if (visit) visit((void*){expr}, &{kind});");
            _ctx.WriteLine($"else if ({expr}) {{ void* _o = (void*){expr}; {expr} = NULL; {release}(_o); }}");
        }
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;
            if (FieldSymbolType(field) is not INamedTypeSymbol { TypeKind: TypeKind.Struct } gcSt || !Arc.StructHasRefs(gcSt)) continue;
            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                _ctx.WriteLine($"{Arc.ValueCName(gcSt)}_Gc(&self->{prefix}{fieldName}, visit);");
            }
        }
        if (hasBase)
            _ctx.WriteLine($"{baseType}_Gc(_self, visit);");
        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();
        if (!hasBase)
        {
            _ctx.Out.WriteLine($"static void {name}_GcDyn(void* self, CS2SX_GcVisit visit) {{ (({name}*)self)->_gc(self, visit); }}");
            _ctx.Out.WriteLine($"const CS2SX_GcKind {name}_GcKind = {{ offsetof({name}, _rc), {name}_GcDyn, (CS2SX_FreeFn){name}_Free }};");
            _ctx.Out.WriteLine();
        }

        _ctx.Out.WriteLine($"void {name}__Destroy({name}* self)");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();
        WriteFieldCleanup(node, name);
        if (hasBase)
            _ctx.WriteLine($"{baseType}__Destroy(({baseType}*)self);");
        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        _ctx.Out.WriteLine($"void {name}_Free({name}* self)");
        _ctx.Out.WriteLine("{");
        _ctx.Out.WriteLine("    if (!self) return;");
        _ctx.Out.WriteLine($"    {root}* _o = ({root}*)self;");
        _ctx.Out.WriteLine($"    if (--_o->_rc > 0) {{ CS2SX_GcSuspect(_o, &{root}_GcKind); return; }}");
        _ctx.Out.WriteLine("    CS2SX_GcForget(_o);");
        _ctx.Out.WriteLine("    _o->_dtor(_o);");
        _ctx.Out.WriteLine("    free(_o);");
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self)");
        _ctx.Out.WriteLine("{");
        _ctx.Out.WriteLine($"    if (self) (({root}*)self)->_rc++;");
        _ctx.Out.WriteLine("    return self;");
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();
    }

    /// The fields and auto-properties of a class that the cycle collector follows:
    /// reference-counted objects and lists of them. Each holds exactly one reference
    /// (the same ones WriteFieldCleanup releases). Yields the C expression, the
    /// CS2SX_GcKind of the target and the function that releases it.
    private IEnumerable<(string expr, string kind, string release, bool array)> TracedFields(ClassDeclarationSyntax node)
    {
        (string kind, string release)? Element(string elemType)
        {
            elemType = elemType.Trim().TrimEnd('?');
            if (TypeRegistry.ArcRoot(elemType) is { } r) return (r + "_GcKind", "((void (*)(void*))" + r + "_Free)");
            if (Arc.RcValue(elemType) is { } rv) return (rv.kind, "((void (*)(void*))" + rv.free + ")");
            return null;
        }
        (string kind, string release)? Target(string csType)
        {
            csType = csType.Trim().TrimEnd('?');
            if (Arc.RcValue(csType) is { } rcv) return (rcv.kind, "((void (*)(void*))" + rcv.free + ")");
            if (TypeRegistry.IsList(csType))
            {
                var inner = (TypeRegistry.GetListInnerType(csType) ?? "").TrimEnd('?');
                if (Element(inner) == null) return null;
                var list = "List_" + TypeRegistry.ListElementName(inner);
                return (list + "_GcKind", "((void (*)(void*))" + list + "_Free)");
            }
            if (csType.EndsWith("[]") || NullableHandler.IsNullable(csType)) return null;
            // Dictionary values and Stack/Queue/HashSet elements (CS2SX_GC_ELEMENTS in _generics.h).
            string? elem = null;
            if (TypeRegistry.IsDictionary(csType) && TypeRegistry.GetDictionaryTypes(csType) is { } kv)
                elem = TypeRegistry.IsUserStruct(kv.key) ? null : kv.val;
            else if (TypeRegistry.IsStack(csType) || TypeRegistry.IsQueue(csType) || TypeRegistry.IsHashSet(csType))
                elem = csType[(csType.IndexOf('<') + 1)..csType.LastIndexOf('>')];
            if (elem != null)
                return Element(elem) != null && Arc.CollectionPrefix(csType) is { } coll
                    ? (coll + "_GcKind", "((void (*)(void*))" + coll + "_Free)")
                    : null;
            if (TypeRegistry.IsDictionary(csType)) return null;
            return TypeRegistry.ArcRoot(csType) is { } root
                ? (root + "_GcKind", "((void (*)(void*))" + root + "_Free)")
                : null;
        }

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;
            var fieldType = ResolveFieldType(field).Trim().TrimEnd('?');
            bool isArray = fieldType.EndsWith("[]") && !fieldType[..^2].EndsWith("[]");
            if (IsAppType(field.Declaration.Type)) continue;
            if ((isArray ? Element(fieldType[..^2]) : Target(fieldType)) is not { } t) continue;
            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                yield return ($"self->{prefix}{fieldName}", t.kind, t.release, isArray);
            }
        }
        foreach (var ev in node.Members.OfType<EventFieldDeclarationSyntax>())
        {
            if (ev.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            foreach (var v in ev.Declaration.Variables)
            {
                var pfx = TypeRegistry.HasNoPrefix(v.Identifier.Text) ? "" : "f_";
                yield return ($"self->{pfx}{v.Identifier.Text}", "CS2SX_Delegate_GcKind", "((void (*)(void*))CS2SX_Delegate_Release)", false);
            }
        }
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            if (Target(ResolvePropertyType(prop)) is not { } t) continue;
            var pfx = TypeRegistry.HasNoPrefix(prop.Identifier.Text) ? "" : "f_";
            yield return ($"self->{pfx}{prop.Identifier.Text}", t.kind, t.release, false);
        }
    }

    /// True for a type derived from SwitchApp.
    private bool IsAppType(TypeSyntax type)
    {
        try
        {
            for (var t = _ctx.SemanticModel?.GetTypeInfo(type).Type; t != null; t = t.BaseType)
                if (t.Name == "SwitchApp") return true;
        }
        catch { }
        return false;
    }

    /// The user destructor body (C# finalizer) followed by releasing the class's own
    /// heap fields.
    private void WriteFieldCleanup(ClassDeclarationSyntax node, string name)
    {
        // Benutzerdefinierter Destruktor-Body (falls vorhanden) VOR dem automatischen Cleanup ausführen.
        // C#-Konvention: Finalizer läuft zuerst, danach GC → hier: user-code, dann field-cleanup.
        var customDtor = node.Members.OfType<DestructorDeclarationSyntax>().FirstOrDefault();
        // A finalizer is an instance member (IsStaticMethod is whatever was written before).
        if (customDtor != null) _ctx.IsStaticMethod = false;
        if (customDtor?.Body != null)
        {
            _ctx.CurrentClass = name;
            foreach (var stmt in customDtor.Body.Statements)
                _stmtWriter.Write(stmt);
        }
        else if (customDtor?.ExpressionBody != null)
        {
            _ctx.CurrentClass = name;
            _ctx.WriteLine(_exprWriter.Write(customDtor.ExpressionBody.Expression) + ";");
        }

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;

            var csType = ResolveFieldType(field);

            // The app object belongs to the runtime: a field pointing at it (a state
            // machine's `this`, a back reference of a helper class) never frees it.
            if (IsAppType(field.Declaration.Type)) continue;

            // String fields own a marked copy (CS2SX_STR_STORE).
            if (csType.TrimEnd('?') == "string")
            {
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                    _ctx.WriteLine($"CS2SX_StrDrop(self->{prefix}{fieldName}); self->{prefix}{fieldName} = NULL;");
                }
                continue;
            }

            // Nullable value types are inline value structs — nothing to free.
            if (NullableHandler.IsNullable(csType)) continue;

            // Array fields are header arrays (CS2SX_ArrNew): the allocation starts at the
            // header before the pointer, so plain free() would corrupt the heap.
            // CS2SX_ArrFree also leaves stack/static arrays alone.
            if (csType.EndsWith("[]"))
            {
                var elemRoot = TypeRegistry.ArcRoot(csType[..^2].TrimEnd('?'));
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                    var arr = $"self->{prefix}{fieldName}";
                    // The array holds a reference per element (reference-counted classes,
                    // collections).
                    if (elemRoot != null)
                        _ctx.WriteLine($"for (int _ai = 0; _ai < CS2SX_ArrLen({arr}); _ai++) {elemRoot}_Free(({elemRoot}*){arr}[_ai]);");
                    else if (Arc.CollectionPrefix(csType[..^2]) is { } elemColl)
                        _ctx.WriteLine($"for (int _ai = 0; _ai < CS2SX_ArrLen({arr}); _ai++) {elemColl}_Free({arr}[_ai]);");
                    else if ((FieldSymbolType(field) as IArrayTypeSymbol)?.ElementType is { } arrElem && Arc.RcValue(arrElem) is { } arrRc)
                        _ctx.WriteLine($"for (int _ai = 0; _ai < CS2SX_ArrLen({arr}); _ai++) {arrRc.free}({arr}[_ai]);");
                    _ctx.WriteLine($"CS2SX_ArrFree({arr}); {arr} = NULL;");
                }
                continue;
            }

            // Exceptions of the runtime (a field that remembers a caught exception):
            // the field holds no reference of its own.
            if (IsRuntimeException(FieldSymbolType(field))) continue;

            // A struct that holds references: the field keeps them (S_Keep).
            if (FieldSymbolType(field) is INamedTypeSymbol { TypeKind: TypeKind.Struct } heldSt && Arc.StructHasRefs(heldSt))
            {
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                    _ctx.WriteLine($"{Arc.ValueCName(heldSt)}_Drop(&self->{prefix}{fieldName});");
                }
                continue;
            }

            // Delegates and interface values: the field holds one reference.
            if (Arc.RcValue(FieldSymbolType(field) ) is { } rcField)
            {
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                    _ctx.WriteLine($"if (self->{prefix}{fieldName}) {{ {rcField.free}(self->{prefix}{fieldName}); self->{prefix}{fieldName} = NULL; }}");
                }
                continue;
            }
            if (TypeRegistry.IsRegisteredInterface(csType)) continue;

            // Collections (List, Dictionary, Stack, Queue, HashSet, StringBuilder): the
            // field holds one reference, taken by its initializer or CS2SX_COLL_STORE.
            if (Arc.CollectionPrefix(csType) is { } collection)
            {
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                    var fieldExpr = $"self->{prefix}{fieldName}";
                    _ctx.WriteLine($"if ({fieldExpr}) {{ {collection}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                continue;
            }

            var needsFree = TypeRegistry.NeedsPointerSuffix(csType)
                         && !TypeRegistry.IsTuple(csType)   // value struct
                         && !TypeRegistry.IsPrimitive(csType)
                         && csType != "string"
                         && !TypeRegistry.IsLibNxStruct(csType);

            if (!needsFree) continue;

            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                var fieldExpr = $"self->{prefix}{fieldName}";

                if (TypeRegistry.IsList(csType))
                {
                    var inner = TypeRegistry.GetListInnerType(csType) ?? "int";
                    var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
                    _ctx.WriteLine($"if ({fieldExpr}) {{ List_{cInner}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                else if (TypeRegistry.IsDictionary(csType))
                {
                    var types = TypeRegistry.GetDictionaryTypes(csType);
                    if (types.HasValue)
                    {
                        var ck = types.Value.key == "string" ? "str" : TypeRegistry.MapType(types.Value.key);
                        var cv = types.Value.val == "string" ? "str" : TypeRegistry.MapType(types.Value.val);
                        _ctx.WriteLine($"if ({fieldExpr}) {{ Dict_{ck}_{cv}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                    }
                }
                else if (TypeRegistry.IsStringBuilder(csType))
                {
                    _ctx.WriteLine($"if ({fieldExpr}) {{ StringBuilder_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                else if (TypeRegistry.IsDisposable(csType))
                {
                    _ctx.WriteLine($"if ({fieldExpr}) {{ {csType}_Dispose({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                else
                {
                    var cType = TypeRegistry.MapType(csType);
                    _ctx.WriteLine($"if ({fieldExpr}) {{ {cType}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
            }
        }

        // Auto-properties are fields too: their strings and objects are owned.
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            var csType = ResolvePropertyType(prop).TrimEnd('?');
            var pfx = TypeRegistry.HasNoPrefix(prop.Identifier.Text) ? "" : "f_";
            var expr = $"self->{pfx}{prop.Identifier.Text}";
            if (csType == "string")
                _ctx.WriteLine($"CS2SX_StrDrop({expr}); {expr} = NULL;");
            else if (TypeRegistry.ArcRoot(csType) is { } root)
                _ctx.WriteLine($"if ({expr}) {{ {root}_Free(({root}*){expr}); {expr} = NULL; }}");
            else if (Arc.CollectionPrefix(csType) is { } coll)
                _ctx.WriteLine($"if ({expr}) {{ {coll}_Free({expr}); {expr} = NULL; }}");
            else if (Arc.RcValue(PropertySymbolType(prop)) is { } rcProp)
                _ctx.WriteLine($"if ({expr}) {{ {rcProp.free}({expr}); {expr} = NULL; }}");
            else if (PropertySymbolType(prop) is INamedTypeSymbol { TypeKind: TypeKind.Struct } propSt && Arc.StructHasRefs(propSt))
                _ctx.WriteLine($"{Arc.ValueCName(propSt)}_Drop(&{expr});");
        }

        // Field-like events are delegate fields.
        foreach (var ev in node.Members.OfType<EventFieldDeclarationSyntax>())
        {
            if (ev.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            foreach (var v in ev.Declaration.Variables)
            {
                var pfx = TypeRegistry.HasNoPrefix(v.Identifier.Text) ? "" : "f_";
                var expr = $"self->{pfx}{v.Identifier.Text}";
                _ctx.WriteLine($"if ({expr}) {{ CS2SX_Delegate_Release({expr}); {expr} = NULL; }}");
            }
        }
    }

    private static bool IsRuntimeException(ITypeSymbol? t)
    {
        if (t == null || TranspilerContext.IsUserCode(t)) return false;
        for (var b = t; b != null; b = b.BaseType)
            if (b.Name == "Exception" && b.ContainingNamespace?.ToDisplayString() == "System") return true;
        return false;
    }

    private ITypeSymbol? FieldSymbolType(BaseFieldDeclarationSyntax field)
    {
        try { return _ctx.SemanticModel?.GetTypeInfo(field.Declaration.Type).Type; }
        catch { return null; }
    }

    private ITypeSymbol? PropertySymbolType(PropertyDeclarationSyntax prop)
    {
        try { return _ctx.SemanticModel?.GetTypeInfo(prop.Type).Type; }
        catch { return null; }
    }

    public override void VisitStructDeclaration(StructDeclarationSyntax node) => WriteValueStruct(node);

    // Interfaces are emitted by InterfaceExpander (vtable struct + per-class adapters).
    // Walking into them here would turn their method declarations into bodiless
    // global C functions (`int IsAlive() { }`).
    public override void VisitInterfaceDeclaration(InterfaceDeclarationSyntax node) { }

    /// The base CLASS of a class declaration ("" when it only implements interfaces):
    /// `class Bullet : IUpdatable` has no base class and is a refcounted root.
    private string ResolveBaseClass(ClassDeclarationSyntax node)
    {
        var first = node.BaseList?.Types.FirstOrDefault()?.Type;
        if (first == null) return string.Empty;
        if (_ctx.SemanticModel != null)
        {
            try
            {
                var sym = _ctx.SemanticModel.GetTypeInfo(first).Type;
                if (sym != null && sym.TypeKind == TypeKind.Interface) return string.Empty;
                if (sym != null && sym.TypeKind == TypeKind.Class) return first.ToString().Trim();
            }
            catch { }
        }
        var text = first.ToString().Trim();
        bool looksLikeInterface = _ctx.InterfaceTypes.Contains(text)
            || (text.Length > 1 && text[0] == 'I' && char.IsUpper(text[1]));
        return looksLikeInterface ? string.Empty : text;
    }

    private void WriteValueStruct(TypeDeclarationSyntax node)
    {
        var structName = node.Identifier.Text;
        _ctx.ValueTypeStructs.Add(structName);

        if (_mode == TranspileMode.HeaderOnly)
        {
            var sw = new StructWriter(_ctx, _exprWriter, _stmtWriter);
            sw.WriteHeaderDecl(node);
        }
        else
        {
            _ctx.ClearClassContext();
            _ctx.CurrentClass = structName;

            if (node is RecordDeclarationSyntax rec && rec.ParameterList != null)
                foreach (var p in rec.ParameterList.Parameters)
                    _ctx.FieldTypes[p.Identifier.Text] = p.Type?.ToString().Trim() ?? "int";

            foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
            {
                var csType = field.Declaration.Type.ToString().Trim();
                foreach (var v in field.Declaration.Variables)
                    _ctx.FieldTypes[v.Identifier.Text] = csType;
            }
            foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
                _ctx.FieldTypes[prop.Identifier.Text] = prop.Type.ToString().Trim();

            var sw = new StructWriter(_ctx, _exprWriter, _stmtWriter);
            sw.WriteImpl(node);

            _ctx.ClearClassContext();
        }
    }

    public TranspilerContext GetContext() => _ctx;

    // ── Field-Type-Sammlung ───────────────────────────────────────────────────

    private void CollectFieldTypes(ClassDeclarationSyntax node)
    {
        // Fields and field-like events (event Action<int> Changed; is a delegate field).
        foreach (var field in node.Members.OfType<BaseFieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword))) continue;

            var csType = ResolveFieldType(field);

            foreach (var v in field.Declaration.Variables)
                _ctx.FieldTypes[v.Identifier.Text.TrimStart('_')] = csType;
        }

        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            bool isStaticProp = prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));

            var csType = ResolvePropertyType(prop);
            _ctx.PropertyTypes[prop.Identifier.Text] = csType;
            if (PropertyWriter.IsAutoProperty(prop))
            {
                // Instance auto-props only — static auto-props are global C variables, not struct fields
                if (!isStaticProp)
                    _ctx.FieldTypes[prop.Identifier.Text] = csType;
            }
            else
            {
                // Computed properties (static or instance) → call getter function
                _ctx.ComputedPropertyNames.Add(prop.Identifier.Text);
            }
        }
    }

    private string ResolveFieldType(BaseFieldDeclarationSyntax field)
    {
        if (_ctx.SemanticModel != null)
        {
            try
            {
                var typeSymbol = _ctx.SemanticModel.GetTypeInfo(field.Declaration.Type).Type;
                if (typeSymbol != null && typeSymbol is not IErrorTypeSymbol)
                    return TranspilerContext.FormatTypeSymbol(typeSymbol);
            }
            catch { }
        }
        var csType = field.Declaration.Type.ToString().Trim();
        if (TypeRegistry.IsDecimalType(csType))
            _ctx.Warn(field, "decimal field mapped to double (precision loss possible)");
        return csType;
    }

    private void WriteOperatorBody(OperatorDeclarationSyntax op, string className)
    {
        var opToken = op.OperatorToken.Text;
        if (!OperatorOverloadWriter.s_opNames.TryGetValue(opToken, out var suffix))
            suffix = "op_unknown";

        var retType = OperatorOverloadWriter.ReturnCType(op.ReturnType.ToString().Trim());
        var paramList = string.Join(", ",
            op.ParameterList.Parameters.Select(p =>
            {
                var decl = BuildParamDecl(p);
                _ctx.LocalTypes[p.Identifier.Text] = p.Type?.ToString().Trim() ?? "int";
                return decl;
            }));

        _ctx.ClearMethodContext();
        var preSigPosOp = _ctx.Out.GetStringBuilder().Length;

        _ctx.Out.WriteLine($"{retType} {className}_{suffix}({paramList})");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();

        if (op.Body != null)
            foreach (var stmt in op.Body.Statements)
                _stmtWriter.Write(stmt);
        else if (op.ExpressionBody != null)
            _ctx.WriteLine($"return {_exprWriter.Write(op.ExpressionBody.Expression)};");

        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        if (_ctx.PendingLambdaPreludes.Count > 0)
        {
            var sb = _ctx.Out.GetStringBuilder();
            var methodText = sb.ToString(preSigPosOp, sb.Length - preSigPosOp);
            sb.Remove(preSigPosOp, sb.Length - preSigPosOp);
            _ctx.FlushLambdaPreludes();
            _ctx.Out.Write(methodText);
        }
    }

    private string ResolvePropertyType(PropertyDeclarationSyntax prop)
    {
        if (_ctx.SemanticModel != null)
        {
            try
            {
                var typeSymbol = _ctx.SemanticModel.GetTypeInfo(prop.Type).Type;
                if (typeSymbol != null && typeSymbol is not IErrorTypeSymbol)
                    return TranspilerContext.FormatTypeSymbol(typeSymbol);
            }
            catch { }
        }
        return prop.Type.ToString().Trim();
    }

    // ── Struct-Definition (Header) ────────────────────────────────────────────

    private void WriteStructDefinition(ClassDeclarationSyntax node, string? baseType)
    {
        var name = node.Identifier.Text;

        _ctx.Out.WriteLine("struct " + name);
        _ctx.Out.WriteLine("{");
        _ctx.Indent();

        // Root classes: the object header (CS2SX_ObjHdr: _rc, _dtor, _gc, _class) first,
        // so any object reads as `object`; then the vtable pointer.
        // Subclasses: embed BASE struct FIRST — base already contains header and vtable,
        // so (BaseType*)derived addresses the same fields.
        if (string.IsNullOrEmpty(baseType))
        {
            _ctx.WriteLine("int _rc;");
            if (Arc.UsesDispose(DeclaredSymbol(node)))
            {
                _ctx.WriteLine("void (*_dtor)(void* self);   // __Destroy of the dynamic type");
                _ctx.WriteLine("void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type");
                _ctx.WriteLine("const CS2SX_ClassInfo* _class;   // run-time type (x is T)");
            }
            if (VTableBuilder.HasVirtualMethods(node))
                _ctx.WriteLine(name + "_vtable* vtable;");
        }
        else
        {
            var embedType = baseType is "Label" or "Button" or "ProgressBar"
                ? "Control"
                : baseType;
            _ctx.WriteLine(embedType + " base;");
        }

        if (_interfaceExpander != null
            && _interfaceExpander.ClassInterfaces.TryGetValue(name, out var ifaces))
        {
            foreach (var ifaceName in ifaces)
            {
                if (_genericCollector?.Interfaces.ContainsKey(ifaceName) == true)
                    _ctx.WriteLine($"/* implements {ifaceName} */");
            }
        }

        WriteInstanceFieldDeclarations(node);
        WritePropertyDeclarations(node);
        // Individual function-pointer fields are only emitted for classes that do NOT
        // use the vtable dispatch mechanism (e.g. plain SwitchApp subclasses, controls).
        // Classes with virtual methods use the vtable struct instead.
        if (!VTableBuilder.HasVirtualMethods(node))
            WriteVirtualMethodPointers(node, name);

        _ctx.Dedent();
        _ctx.Out.WriteLine("};");
        _ctx.Out.WriteLine();

        WriteStaticFieldExterns(node, name);
    }

    private void WriteInstanceFieldDeclarations(ClassDeclarationSyntax node)
    {
        foreach (var field in node.Members.OfType<BaseFieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;

            var csType = ResolveFieldType(field);
            var cType = ResolveConcreteType(csType);
            var needPtr = !cType.EndsWith("*")
                       && !_ctx.EnumDefs.ContainsKey(csType)
                       && !TypeRegistry.IsTuple(csType)   // _TupleN_… is a value struct
                       && (TypeRegistry.NeedsPointerSuffix(csType)
                       || csType.TrimEnd('?') == "Stopwatch"   // runtime returns CS2SX_Stopwatch*
                       || TypeRegistry.IsStringBuilder(csType)
                       || TypeRegistry.IsControlType(csType));
            var ptr = needPtr ? "*" : "";

            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                _ctx.FieldTypes[fieldName] = csType;
                _ctx.WriteLine(cType + ptr + " " + prefix + fieldName + ";");
            }
        }
    }

    private string ResolveConcreteType(string csType)
    {
        if (_genericCollector != null && csType.Contains('<'))
        {
            var angleBracket = csType.IndexOf('<');
            var baseName = csType[..angleBracket].Trim();
            if (_genericCollector.GenericClasses.ContainsKey(baseName))
            {
                var inner = csType[(angleBracket + 1)..^1].Trim();
                var innerC = inner == "string" ? "str" : TypeRegistry.MapType(inner);
                return $"{baseName}_{innerC}";
            }
        }
        return TypeRegistry.MapType(csType);
    }

    private void WritePropertyDeclarations(ClassDeclarationSyntax node)
    {
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;

            var csType = ResolvePropertyType(prop);
            var cType = TypeRegistry.MapType(csType);
            var ptr = !cType.EndsWith("*") && (NeedsPtr(csType) || csType.TrimEnd('?') == "Stopwatch") ? "*" : "";
            var propPfx = TypeRegistry.HasNoPrefix(prop.Identifier.Text) ? "" : "f_";
            _ctx.WriteLine(cType + ptr + " " + propPfx + prop.Identifier + ";");
        }
    }

    private void WriteVirtualMethodPointers(ClassDeclarationSyntax node, string name)
    {
        foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
        {
            var isAbstract = method.Modifiers.Any(m => m.IsKind(SyntaxKind.AbstractKeyword));
            var isVirtual = method.Modifiers.Any(m => m.IsKind(SyntaxKind.VirtualKeyword));
            if (!isAbstract && !isVirtual) continue;

            var returnType = ResolveMethodReturnType(method);
            var paramTypes = new List<string> { name + "*" };
            foreach (var p in method.ParameterList.Parameters)
            {
                var pt = ResolveParamType(p);
                var isRef = p.Modifiers.Any(m =>
                    m.IsKind(SyntaxKind.RefKeyword) || m.IsKind(SyntaxKind.OutKeyword));
                paramTypes.Add(isRef ? pt + "*" : pt);
            }
            _ctx.WriteLine(returnType + " (*" + method.Identifier.Text + ")("
                         + string.Join(", ", paramTypes) + ");");
        }
    }

    // ── Typ-Auflösung ─────────────────────────────────────────────────────────

    private string ResolveMethodReturnType(MethodDeclarationSyntax method)
    {
        string csType;
        if (_ctx.SemanticModel != null)
        {
            try
            {
                var sym = _ctx.SemanticModel.GetDeclaredSymbol(method);
                if (sym != null)
                {
                    csType = TranspilerContext.FormatTypeSymbol(sym.ReturnType);
                    var mapped = TypeRegistry.MapType(csType);
                    if (!mapped.EndsWith("*") && NeedsPtr(csType))
                        return mapped + "*";
                    return mapped;
                }
            }
            catch { }
        }
        csType = method.ReturnType.ToString().Trim();
        {
            var mapped = TypeRegistry.MapType(csType);
            if (!mapped.EndsWith("*") && NeedsPtr(csType))
                return mapped + "*";
            return mapped;
        }
    }

    private string ResolveParamType(ParameterSyntax p)
    {
        if (p.Type == null) return "int";

        if (_ctx.SemanticModel != null)
        {
            try
            {
                var typeInfo = _ctx.SemanticModel.GetTypeInfo(p.Type);
                if (typeInfo.Type != null && typeInfo.Type is not IErrorTypeSymbol)
                    return TypeRegistry.MapType(TranspilerContext.FormatTypeSymbol(typeInfo.Type));
            }
            catch { }
        }
        return TypeRegistry.MapType(p.Type.ToString().Trim());
    }

    // ── Static-Felder ─────────────────────────────────────────────────────────

    internal void WriteStaticFieldDefinitions(ClassDeclarationSyntax node, string name)
    {
        WriteStaticConstructor(node, name);

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            bool isConst = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword));
            bool isStatic = field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
            bool isReadOnly = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
            // static readonly without initializer: set in the static constructor — an ordinary static field in C.
            if (isReadOnly && field.Declaration.Variables.All(v => v.Initializer == null)) isReadOnly = false;
            // static readonly with a computed initializer (= Compute(), = new Random().Next()):
            // an ordinary static field, set once — as a #define it would be recomputed at every use.
            if (isReadOnly && isStatic && !field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword))
                && !ResolveFieldType(field).EndsWith("[]")
                && field.Declaration.Variables.Any(v => v.Initializer != null && _ctx.SemanticModel?.GetConstantValue(v.Initializer.Value).HasValue != true))
                isReadOnly = false;

            if (isConst || isReadOnly)
            {
                // Instance readonly fields are initialized in the constructor — not as globals.
                // Only static readonly and const fields become global C variables here.
                if (isReadOnly && !isStatic && !isConst)
                    continue;

                var csType = ResolveFieldType(field);
                if (csType == "string")
                {
                    foreach (var v in field.Declaration.Variables)
                    {
                        if (v.Initializer == null) continue;
                        var fieldName = v.Identifier.Text.TrimStart('_');
                        // A compile-time constant (also `const string B = A + "/x";`) is written
                        // as one C literal: writing the expression would hoist a runtime
                        // concatenation (a StringBuilder) to file scope, which is invalid C.
                        var sym = _ctx.SemanticModel?.GetDeclaredSymbol(v) as IFieldSymbol;
                        var initVal = sym is { HasConstantValue: true, ConstantValue: string constStr }
                            ? "\"" + Writers.StringEscaper.EscapeRaw(constStr) + "\""
                            : _exprWriter.Write(v.Initializer.Value);
                        _ctx.Out.WriteLine(
                            $"const char* const {name}_{fieldName} = {initVal};");
                    }
                }
                else if (csType.EndsWith("[]"))
                {
                    WriteStaticArrayFieldDef(field, name, csType);
                }
                else if (!TypeRegistry.IsPrimitive(csType))
                {
                    // Non-primitive const/readonly: emit definition (header has extern decl)
                    var cTypeNP = TypeRegistry.MapType(csType);
                    var needPtrNP = NeedsPtr(csType);
                    var ptrNP = needPtrNP ? "*" : "";
                    // For pointer types: don't add const — header has no const, C functions expect non-const
                    // For non-pointer value types: const is meaningful
                    bool isPointerType = cTypeNP.EndsWith("*") || needPtrNP;
                    foreach (var v in field.Declaration.Variables)
                    {
                        var fieldName = v.Identifier.Text.TrimStart('_');
                        if (v.Initializer != null)
                        {
                            var initVal = Arc.RetainAny(v.Initializer.Value, _exprWriter.Write(v.Initializer.Value), _ctx);
                            // Function-call initializers (like Stack_T_New()) are NOT C compile-time constants.
                            // Emit NULL globally and initialize in a generated static constructor.
                            bool isRuntimeInit = initVal.Contains("_New()") || initVal.Contains("_New(")
                                              || (initVal.Contains("(") && !initVal.StartsWith("\"") && !initVal.StartsWith("("));
                            if (isPointerType && isRuntimeInit)
                            {
                                _ctx.Out.WriteLine($"{cTypeNP}{ptrNP} {name}_{fieldName} = NULL;");
                                // Emit GCC constructor to init at runtime
                                _ctx.Out.WriteLine($"__attribute__((constructor)) static void {name}_{fieldName}_Init(void) {{");
                                _ctx.Out.WriteLine($"    {name}_{fieldName} = {initVal};");
                                _ctx.Out.WriteLine($"}}");
                            }
                            else if (isPointerType)
                            {
                                _ctx.Out.WriteLine($"{cTypeNP}{ptrNP} {name}_{fieldName} = {initVal};");
                            }
                            else
                            {
                                var constPrefix = cTypeNP.StartsWith("const ") ? "" : "const ";
                                _ctx.Out.WriteLine($"{constPrefix}{cTypeNP}{ptrNP} {name}_{fieldName} = {initVal};");
                            }
                        }
                        else
                        {
                            // Static field with no initializer → define as NULL/0
                            _ctx.Out.WriteLine($"{cTypeNP}{ptrNP} {name}_{fieldName} = NULL;");
                        }
                    }
                }
                continue;
            }

            if (!isStatic) continue;

            var csTypeFinal = ResolveFieldType(field);

            if (csTypeFinal.EndsWith("[]"))
            {
                WriteStaticArrayFieldDef(field, name, csTypeFinal);
                continue;
            }

            var cType = TypeRegistry.MapType(csTypeFinal);
            var needPtr = NeedsPtr(csTypeFinal);
            var ptr = needPtr ? "*" : "";

            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                if (v.Initializer == null || IsCConstantInitializer(v.Initializer.Value))
                {
                    var init = v.Initializer != null
                        ? " = " + _exprWriter.Write(v.Initializer.Value)
                        : "";
                    _ctx.Out.WriteLine($"{cType}{ptr} {name}_{fieldName}{init};");
                    continue;
                }

                // `static List<int> Items = new List<int>();`: not a C constant
                // expression — zero-initialise the global, assign before main().
                _ctx.Out.WriteLine($"{cType}{ptr} {name}_{fieldName};");
                _ctx.Out.WriteLine($"__attribute__((constructor)) static void {name}_{fieldName}_Init(void)");
                _ctx.Out.WriteLine("{");
                _ctx.Indent();
                var initVal = FieldInit(v.Initializer.Value, _exprWriter.Write(v.Initializer.Value));   // may hoist statements here
                _ctx.WriteLine($"{name}_{fieldName} = {initVal};");
                _ctx.Dedent();
                _ctx.Out.WriteLine("}");
            }
        }
    }

    /// The initializer is a compile-time constant in C (literal, const, null,
    /// default), so it can stay in the global's definition.
    private bool IsCConstantInitializer(ExpressionSyntax init)
    {
        if (init is LiteralExpressionSyntax or DefaultExpressionSyntax) return true;
        try { return _ctx.SemanticModel?.GetConstantValue(init).HasValue == true; }
        catch { return false; }
    }

    private void WriteStaticConstructor(ClassDeclarationSyntax node, string name)
    {
        var staticCtor = node.Members.OfType<ConstructorDeclarationSyntax>()
            .FirstOrDefault(c => c.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)));
        if (staticCtor == null) return;

        _ctx.Out.WriteLine($"__attribute__((constructor))");
        _ctx.Out.WriteLine($"static void {name}_StaticInit(void)");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();
        if (staticCtor.Body != null)
        {
            var stmtWriter = new Writers.StatementWriter(_ctx, _exprWriter);
            foreach (var s in staticCtor.Body.Statements)
                stmtWriter.Write(s);
        }
        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();
    }

    // Early diagnostics for the most common silent footguns — these otherwise only
    // surface as confusing GCC/linker errors, or worse, wrong behaviour at runtime.
    private void CheckFootguns(ClassDeclarationSyntax node)
    {
        // 1) Instance methods named Free/Retain collide with the generated
        //    <Class>_Free / <Class>_Retain (destructor + refcount helpers) → C redefinition.
        foreach (var m in node.Members.OfType<MethodDeclarationSyntax>())
        {
            if (m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.StaticKeyword))) continue;
            var mn = m.Identifier.Text;
            if (mn == "Free" || mn == "Retain")
                _ctx.Warn(m, $"Methode '{mn}()' kollidiert mit der generierten {node.Identifier.Text}_{mn}-Funktion (Destruktor/Refcount). Methode umbenennen (z.B. 'Release', 'Cleanup').");
        }

        // 2) A field named exactly like its own type shadows static calls on that type
        //    (e.g. `Settings Settings;` makes `Settings.Foo()` resolve to the field).
        foreach (var f in node.Members.OfType<FieldDeclarationSyntax>())
        {
            var typeName = f.Declaration.Type.ToString();
            foreach (var v in f.Declaration.Variables)
                if (v.Identifier.Text == typeName)
                    _ctx.Warn(f, $"Feld '{typeName} {v.Identifier.Text}' heißt wie sein Typ → statische Aufrufe wie '{typeName}.Methode(...)' lösen auf das Feld auf. Feld umbenennen.");
        }

    }

    private void WriteStaticArrayFieldDef(FieldDeclarationSyntax field, string className, string csType)
    {
        // The header declares `extern T* Cls_name;`. A static array is a global with a
        // length header (CS2SX_ARR_STATIC) so `.Length` works everywhere, and it stays
        // a plain pointer variable so it can be reassigned like in C#.
        var elemC = ArrayModel.ElemCType(csType[..^2]);
        foreach (var v in field.Declaration.Variables)
        {
            var fullName = className + "_" + v.Identifier.Text.TrimStart('_');

            InitializerExpressionSyntax? elemsInit = v.Initializer?.Value switch
            {
                ArrayCreationExpressionSyntax { Initializer: { } i } => i,
                ImplicitArrayCreationExpressionSyntax ia => ia.Initializer,
                InitializerExpressionSyntax bare when bare.IsKind(SyntaxKind.ArrayInitializerExpression) => bare,
                _ => null,
            };

            if (elemsInit != null)
            {
                var elems = elemsInit.Expressions.Select(e => _exprWriter.Write(e)).ToList();
                _ctx.Out.WriteLine(ArrayModel.StaticDef(elemC, fullName, elems.Count.ToString(), elems));
            }
            else if (v.Initializer?.Value is ArrayCreationExpressionSyntax arr
                     && arr.Type.RankSpecifiers.Count > 0
                     && arr.Type.RankSpecifiers[0].Sizes.Count > 0
                     && arr.Type.RankSpecifiers[0].Sizes[0] is not OmittedArraySizeExpressionSyntax)
            {
                var size = ArrayModel.ConstantSize(arr.Type.RankSpecifiers[0].Sizes[0], _ctx);
                if (size >= 0)
                    _ctx.Out.WriteLine(ArrayModel.StaticDef(elemC, fullName, size.ToString()));
                else
                {
                    _ctx.Warn(field, $"Statisches Array '{fullName}' braucht eine konstante Größe (z.B. const int) — wird mit null initialisiert.");
                    _ctx.Out.WriteLine($"{elemC}* {fullName} = NULL;");
                }
            }
            else
            {
                _ctx.Out.WriteLine($"{elemC}* {fullName} = NULL;"); // C#: null until assigned
            }
        }
    }

    private void WriteStaticFieldExterns(ClassDeclarationSyntax node, string name)
    {
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            bool isConst = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword));
            bool isStatic = field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
            bool isReadOnly = field.Modifiers.Any(m => m.IsKind(SyntaxKind.ReadOnlyKeyword));
            // static readonly without initializer: set in the static constructor — an ordinary static field in C.
            if (isReadOnly && field.Declaration.Variables.All(v => v.Initializer == null)) isReadOnly = false;
            // static readonly with a computed initializer (= Compute(), = new Random().Next()):
            // an ordinary static field, set once — as a #define it would be recomputed at every use.
            if (isReadOnly && isStatic && !field.Modifiers.Any(m => m.IsKind(SyntaxKind.ConstKeyword))
                && !ResolveFieldType(field).EndsWith("[]")
                && field.Declaration.Variables.Any(v => v.Initializer != null && _ctx.SemanticModel?.GetConstantValue(v.Initializer.Value).HasValue != true))
                isReadOnly = false;

            if (!isStatic && !isConst) continue;

            var csType = ResolveFieldType(field);

            if (isConst || (isStatic && isReadOnly))
            {
                foreach (var v in field.Declaration.Variables)
                {
                    var fieldName = v.Identifier.Text.TrimStart('_');
                    if (v.Initializer == null) continue;

                    // (only written where needed: writing an expression can hoist statements,
                    // which must never land in a header)
                    if (csType == "string")
                        _ctx.Out.WriteLine($"extern const char* const {name}_{fieldName};");
                    else if (TypeRegistry.IsPrimitive(csType))
                    {
                        // The value in the field's type: `const double D = 3;` must not be the
                        // int 3 in C (D / 2 would be 1). A constant is written as a C literal
                        // of that type; other initializers are cast to it.
                        var constant = _ctx.SemanticModel?.GetDeclaredSymbol(v) as IFieldSymbol;
                        var cType = TypeRegistry.MapType(csType);
                        var value = constant is { HasConstantValue: true, ConstantValue: not null and not string }
                            ? Writers.ExpressionWriter.CConstantLiteral(constant.ConstantValue)
                            : "(" + cType + ")(" + _exprWriter.Write(v.Initializer.Value) + ")";
                        _ctx.Out.WriteLine($"#define {name}_{fieldName} ({value})");
                    }
                    else if (csType.EndsWith("[]"))
                    {
                        // Static arrays are header-carrying T* globals (ArrayModel) — a
                        // readonly array's elements are still mutable in C#.
                        _ctx.Out.WriteLine($"extern {ArrayModel.ElemCType(csType[..^2])}* {name}_{fieldName};");
                    }
                    else
                    {
                        var cMapped = TypeRegistry.MapType(csType);
                        if (cMapped.EndsWith("*"))
                            _ctx.Out.WriteLine($"extern {cMapped} {name}_{fieldName};");
                        else
                            _ctx.Out.WriteLine($"extern const {cMapped} {name}_{fieldName};");
                    }
                }
                continue;
            }

            if (csType.EndsWith("[]"))
            {
                var elemC = ArrayModel.ElemCType(csType[..^2]);
                foreach (var v in field.Declaration.Variables)
                    _ctx.Out.WriteLine($"extern {elemC}* {name}_{v.Identifier.Text.TrimStart('_')};");
                continue;
            }

            var cTypeNorm = TypeRegistry.MapType(csType);
            var ptr = NeedsPtr(csType) ? "*" : "";

            foreach (var v in field.Declaration.Variables)
            {
                var fieldName = v.Identifier.Text.TrimStart('_');
                _ctx.Out.WriteLine($"extern {cTypeNorm}{ptr} {name}_{fieldName};");
            }
        }
    }

    // ── Feld-Initializer ─────────────────────────────────────────────────────

    internal void WriteInstanceFieldInitializers(ClassDeclarationSyntax node)
    {
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;

            foreach (var v in field.Declaration.Variables)
            {
                if (v.Initializer == null) continue;
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                var initVal = _exprWriter.Write(v.Initializer.Value);
                // Interface-typed field: wrap initializer with as_IFace() upcast
                var fieldCsType = ResolveFieldType(field);
                initVal = FieldInit(v.Initializer.Value, initVal);   // (wraps class values for interface fields)
                _ctx.WriteLine("self->" + prefix + fieldName + " = " + initVal + ";");
            }
        }

        // Auto-Property-Initializer: public string Value { get; set; } = "x";
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            if (prop.Initializer == null) continue;

            var initPfx = TypeRegistry.HasNoPrefix(prop.Identifier.Text) ? "" : "f_";
            _ctx.WriteLine("self->" + initPfx + prop.Identifier.Text + " = "
                + FieldInit(prop.Initializer.Value, _exprWriter.Write(prop.Initializer.Value)) + ";");
        }

        // Auto-init List<T> properties/fields with no explicit initializer to List_T_New()
        // so that Add() calls don't crash with a null pointer.
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            if (prop.Initializer != null) continue;
            var csType = prop.Type.ToString().Trim();
            if (!TypeRegistry.IsList(csType)) continue;
            var inner = TypeRegistry.GetListInnerType(csType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            _ctx.WriteLine("self->f_" + prop.Identifier.Text + " = List_" + cInner + "_Retain(List_" + cInner + "_New());");
        }

        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;
            var csType = field.Declaration.Type.ToString().Trim();
            if (!TypeRegistry.IsList(csType)) continue;
            var inner = TypeRegistry.GetListInnerType(csType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            foreach (var v in field.Declaration.Variables)
            {
                if (v.Initializer != null) continue;
                var fieldName = v.Identifier.Text.TrimStart('_');
                var prefix = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                _ctx.WriteLine("self->" + prefix + fieldName + " = List_" + cInner + "_Retain(List_" + cInner + "_New());");
            }
        }
    }

    // ── Base-class field initializers for subclass constructors ──────────────

    /// <summary>
    /// Emits property/field initializers from <paramref name="baseType"/>'s declaration
    /// with "self->base." prefix, so subclass _New() functions inherit the base
    /// class's default values (e.g. Visible = true) after memset-to-zero.
    /// </summary>
    internal void WriteInstanceFieldInitializersForBaseClass(string baseType)
    {
        if (string.IsNullOrEmpty(baseType) || _ctx.SemanticModel == null) return;
        try
        {
            foreach (var tree in _ctx.SemanticModel.Compilation.SyntaxTrees)
            {
                var cls = tree.GetRoot()
                    .DescendantNodes()
                    .OfType<ClassDeclarationSyntax>()
                    .FirstOrDefault(c => c.Identifier.Text == baseType);
                if (cls == null) continue;
                WriteInstanceFieldInitializersWithPrefix(cls, "self->base.");
                return;
            }
        }
        catch { }
    }

    private void WriteInstanceFieldInitializersWithPrefix(
        ClassDeclarationSyntax node, string prefix)
    {
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>())
        {
            if (field.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))) continue;
            foreach (var v in field.Declaration.Variables)
            {
                if (v.Initializer == null) continue;
                var fieldName = v.Identifier.Text.TrimStart('_');
                var fp = TypeRegistry.HasNoPrefix(fieldName) ? "" : "f_";
                _ctx.WriteLine(prefix + fp + fieldName + " = "
                    + FieldInit(v.Initializer.Value, _exprWriter.Write(v.Initializer.Value)) + ";");
            }
        }
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            if (prop.Initializer == null) continue;
            var initPfx = TypeRegistry.HasNoPrefix(prop.Identifier.Text) ? "" : "f_";
            _ctx.WriteLine(prefix + initPfx + prop.Identifier.Text + " = "
                + FieldInit(prop.Initializer.Value, _exprWriter.Write(prop.Initializer.Value)) + ";");
        }
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>())
        {
            if (prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))) continue;
            if (!PropertyWriter.IsAutoProperty(prop)) continue;
            if (prop.Initializer != null) continue;
            var csType = prop.Type.ToString().Trim();
            if (!TypeRegistry.IsList(csType)) continue;
            var inner = TypeRegistry.GetListInnerType(csType) ?? "int";
            var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
            _ctx.WriteLine(prefix + "f_" + prop.Identifier.Text + " = List_" + cInner + "_Retain(List_" + cInner + "_New());");
        }
    }

    // ── Konstruktor ───────────────────────────────────────────────────────────

    private void WriteConstructor(ClassDeclarationSyntax node)
    {
        var name = node.Identifier.Text;
        var baseType = _ctx.CurrentBaseType;

        var strategy = _constructorStrategies.First(s => s.Matches(node, baseType));
        strategy.Write(node, name, baseType, _ctx, _exprWriter, this);
    }

    // ── Funktions-Signaturen (Header) ─────────────────────────────────────────

    private void WriteFunctionSignatures(ClassDeclarationSyntax node,
        bool isSwitchAppChild, bool isStaticClass)
    {
        var name = node.Identifier.Text;

        if (isStaticClass)
            WriteStaticFieldExterns(node, name);

        if (!isStaticClass)
        {
            if (isSwitchAppChild)
            {
                _ctx.Out.WriteLine("void " + name + "_Init(" + name + "* self);");
            }
            else if (IsControlSubclass(_ctx.CurrentBaseType))
            {
                _ctx.Out.WriteLine(name + "* " + name + "_New();");
            }
            else
            {
                Strategies.DefaultConstructorStrategy.WritePrototypes(node, name, _ctx, this);
            }
        }

        RegisterClassOverloads(node, name);
        foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
            WriteMethodSignature(method, name, isStaticClass);

        // Write operator overload signatures
        foreach (var opDecl in node.Members.OfType<OperatorDeclarationSyntax>())
        {
            var sig = OperatorOverloadWriter.BuildSignature(opDecl, name, BuildParamDecl);
            _ctx.Out.WriteLine(sig + ";");
        }
        // Write conversion operator signatures
        foreach (var convDecl in node.Members.OfType<ConversionOperatorDeclarationSyntax>())
        {
            var sig = OperatorOverloadWriter.BuildConversionSignature(convDecl, name, BuildParamDecl);
            _ctx.Out.WriteLine(sig + ";");
        }

        _ctx.Out.WriteLine();
    }

    // ── Methoden-Überladungen ─────────────────────────────────────────────────

    private void RegisterClassOverloads(TypeDeclarationSyntax node, string className)
    {
        if (_ctx.OverloadedMethods.ContainsKey(className)) return;
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in node.Members.OfType<MethodDeclarationSyntax>()
                     .GroupBy(m => m.Identifier.Text)
                     .Where(g => g.Count() > 1))
        {
            set.Add(g.Key);
            foreach (var key in SameArityKeys(g)) set.Add(key);
        }
        _ctx.OverloadedMethods[className] = set;
    }

    /// "Name/N" for every parameter count that several overloads of one name share:
    /// those are told apart by their parameter types (see BuildCMethodName).
    internal static IEnumerable<string> SameArityKeys(IEnumerable<MethodDeclarationSyntax> overloads) =>
        overloads.GroupBy(m => m.ParameterList.Parameters.Count).Where(c => c.Count() > 1)
            .Select(c => c.First().Identifier.Text + "/" + c.Key);

    // Returns "ClassName_MethodName" for unique methods, "ClassName_MethodName_N" for overloads.
    // Overloads with the same number of parameters add the parameter types:
    // "ClassName_MethodName_1_int", "ClassName_MethodName_1_str" (needs the symbol).
    internal static string BuildCMethodName(string className, string methodName, int userParamCount,
        Dictionary<string, HashSet<string>> overloadedMethods, IMethodSymbol? symbol = null)
    {
        if (overloadedMethods.TryGetValue(className, out var set) && set.Contains(methodName))
        {
            var name = $"{className}_{methodName}_{userParamCount}";
            if (symbol != null && set.Contains(methodName + "/" + userParamCount))
                foreach (var p in (symbol.ReducedFrom ?? symbol).OriginalDefinition.Parameters)
                {
                    var type = p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                    name += "_" + (type == "string" ? "str"
                        : System.Text.RegularExpressions.Regex.Replace(type.Replace("[]", "Arr"), "[^A-Za-z0-9]+", "_").Trim('_'));
                }
            return name;
        }
        return $"{className}_{methodName}";
    }

    // ── Methoden-Signaturen ───────────────────────────────────────────────────

    private void WriteMethodSignature(MethodDeclarationSyntax method,
        string className, bool isStaticClass = false)
    {
        var isAbstract = method.Modifiers.Any(m => m.IsKind(SyntaxKind.AbstractKeyword));
        var isStatic = method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                      || isStaticClass;

        bool isExtension = method.ParameterList.Parameters.FirstOrDefault()?.Modifiers
            .Any(m => m.IsKind(SyntaxKind.ThisKeyword)) == true;

        var returnType = ResolveMethodReturnType(method);
        int userParamCount = method.ParameterList.Parameters.Count;
        var name = BuildCMethodName(className, method.Identifier.Text, userParamCount, _ctx.OverloadedMethods,
            _ctx.SemanticModel?.GetDeclaredSymbol(method));

        var parameters = new List<string>();
        if (!isStatic && !isExtension) parameters.Add(className + "* self");

        foreach (var p in method.ParameterList.Parameters)
        {
            if (p.Modifiers.Any(m => m.IsKind(SyntaxKind.ThisKeyword))) continue;
            parameters.Add(BuildParamDecl(p));
        }

        if (isExtension && method.ParameterList.Parameters.Count > 0)
        {
            var thisParam = method.ParameterList.Parameters[0];
            parameters.Insert(0, BuildParamDecl(thisParam, skipThis: true));
        }

        var sig = returnType + " " + name + "(" + string.Join(", ", parameters) + ")";

        if (isAbstract) _ctx.Out.WriteLine("/* abstract: " + sig + " */");
        else _ctx.Out.WriteLine(sig + ";");
    }

    // ── Methoden-Bodies ───────────────────────────────────────────────────────
    private void WriteMethodBodies(ClassDeclarationSyntax node)
    {
        var className = node.Identifier.Text;
        RegisterClassOverloads(node, className);
        foreach (var opDecl in node.Members.OfType<OperatorDeclarationSyntax>())
            WriteOperatorBody(opDecl, className);

        foreach (var convDecl in node.Members.OfType<ConversionOperatorDeclarationSyntax>())
            WriteConversionOperatorBody(convDecl, className);

        foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
            VisitMethodDeclaration(method);
    }

    private void WriteConversionOperatorBody(ConversionOperatorDeclarationSyntax conv, string className)
    {
        // implicit/explicit operator TargetType(SourceType x)
        // → TargetType ClassName_to_TargetType(SourceType x) { ... }
        var retCsType = conv.Type.ToString().Trim();
        var retTypeMapped = TypeRegistry.MapType(retCsType);
        var retType = retTypeMapped + (NeedsPtr(retCsType) ? "*" : "");
        var isImplicit = conv.ImplicitOrExplicitKeyword.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.ImplicitKeyword);
        var suffix = isImplicit ? "implicit_" : "explicit_";
        suffix += conv.Type.ToString().Trim().Replace(".", "_");

        var paramList = string.Join(", ",
            conv.ParameterList.Parameters.Select(p =>
            {
                var decl = BuildParamDecl(p);
                _ctx.LocalTypes[p.Identifier.Text] = p.Type?.ToString().Trim() ?? "int";
                return decl;
            }));

        OperatorOverloadWriter.RegisterConversion(className, conv.Type.ToString().Trim(), isImplicit);

        _ctx.ClearMethodContext();
        var preSigPosConv = _ctx.Out.GetStringBuilder().Length;

        _ctx.Out.WriteLine($"{retType} {className}_{suffix}({paramList})");
        _ctx.Out.WriteLine("{");
        _ctx.Indent();

        if (conv.Body != null)
            foreach (var stmt in conv.Body.Statements)
                _stmtWriter.Write(stmt);
        else if (conv.ExpressionBody != null)
            _ctx.WriteLine($"return {_exprWriter.Write(conv.ExpressionBody.Expression)};");

        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        if (_ctx.PendingLambdaPreludes.Count > 0)
        {
            var sb = _ctx.Out.GetStringBuilder();
            var methodText = sb.ToString(preSigPosConv, sb.Length - preSigPosConv);
            sb.Remove(preSigPosConv, sb.Length - preSigPosConv);
            _ctx.FlushLambdaPreludes();
            _ctx.Out.Write(methodText);
        }
    }

    public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        var lineSpan = node.GetLocation().GetLineSpan();
        _ctx.CurrentLine = lineSpan.StartLinePosition.Line + 1;

        var csReturnType = node.ReturnType.ToString().Trim();
        if (_ctx.SemanticModel != null)
        {
            try
            {
                var sym = _ctx.SemanticModel.GetDeclaredSymbol(node);
                if (sym != null)
                    csReturnType = TranspilerContext.FormatTypeSymbol(sym.ReturnType);
            }
            catch { }
        }
        _ctx.MethodReturnTypes[node.Identifier.Text] = csReturnType;

        var isAbstract = node.Modifiers.Any(m => m.IsKind(SyntaxKind.AbstractKeyword));
        var isExtern = node.Modifiers.Any(m => m.IsKind(SyntaxKind.ExternKeyword));
        var isStatic = node.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));

        bool isExtension = node.ParameterList.Parameters.FirstOrDefault()?.Modifiers
            .Any(m => m.IsKind(SyntaxKind.ThisKeyword)) == true;

        string cReturnType;
        if (TypeRegistry.IsTuple(csReturnType))
        {
            var tupleStructName = TypeRegistry.GetTupleStructName(csReturnType);
            _ctx.CurrentTupleReturnType = tupleStructName;
            cReturnType = tupleStructName;

            if (_mode == TranspileMode.HeaderOnly)
            {
                var structDef = TypeRegistry.GenerateTupleStruct(csReturnType);
                if (!string.IsNullOrEmpty(structDef))
                    _ctx.Out.WriteLine(structDef);
            }
        }
        else
        {
            _ctx.CurrentTupleReturnType = null;
            cReturnType = TypeRegistry.MapType(csReturnType);
            if (!cReturnType.EndsWith("*") && NeedsPtr(csReturnType))
                cReturnType += "*";
        }

        int userParamCount = node.ParameterList.Parameters.Count;
        var name = string.IsNullOrEmpty(_ctx.CurrentClass)
            ? node.Identifier.Text
            : BuildCMethodName(_ctx.CurrentClass, node.Identifier.Text, userParamCount, _ctx.OverloadedMethods,
                _ctx.SemanticModel?.GetDeclaredSymbol(node));

        var parameters = new List<string>();
        if (!string.IsNullOrEmpty(_ctx.CurrentClass) && !isStatic && !isExtension)
            parameters.Add(_ctx.CurrentClass + "* self");

        if (isExtension && node.ParameterList.Parameters.Count > 0)
        {
            var thisParam = node.ParameterList.Parameters[0];
            parameters.Add(BuildParamDecl(thisParam, skipThis: true));
        }

        foreach (var p in node.ParameterList.Parameters)
        {
            if (p.Modifiers.Any(m => m.IsKind(SyntaxKind.ThisKeyword))) continue;
            parameters.Add(BuildParamDecl(p));
        }

        var sig = cReturnType + " " + name + "(" + string.Join(", ", parameters) + ")";

        if (_mode == TranspileMode.HeaderOnly)
        {
            if (isAbstract)
                _ctx.Out.WriteLine("/* abstract: " + sig + " */");
            else if (isExtern)
                // [DllImport] / extern method → emit as C extern declaration (links to native lib)
                _ctx.Out.WriteLine("extern " + sig + ";");
            else
                _ctx.Out.WriteLine(sig + ";");
            return;
        }

        if (isAbstract) return;
        // extern methods have no body — only the header declaration is needed
        if (isExtern) return;

        _ctx.ClearMethodContext();
        _ctx.IsStaticMethod = isStatic;
        _ctx.CurrentReturnBuffer = null;
        if (csReturnType == "string"
            && ReturnStringFixHelper.HasInterpolatedStringReturn(node))
        {
            _ctx.CurrentReturnBuffer = "_ret_buf";
        }

        foreach (var p in node.ParameterList.Parameters)
        {
            if (p.Type == null) continue;

            var isParams = p.Modifiers.Any(m => m.IsKind(SyntaxKind.ParamsKeyword));
            var isThisParam = p.Modifiers.Any(m => m.IsKind(SyntaxKind.ThisKeyword));

            string paramType;
            if (_ctx.SemanticModel != null)
            {
                try
                {
                    var typeInfo = _ctx.SemanticModel.GetTypeInfo(p.Type);
                    paramType = typeInfo.Type != null && typeInfo.Type is not IErrorTypeSymbol
                        ? TranspilerContext.FormatTypeSymbol(typeInfo.Type)
                        : p.Type.ToString().Trim();
                }
                catch { paramType = p.Type.ToString().Trim(); }
            }
            else
            {
                paramType = p.Type.ToString().Trim();
            }

            var isRefParam = p.Modifiers.Any(m =>
                m.IsKind(SyntaxKind.RefKeyword) || m.IsKind(SyntaxKind.OutKeyword));
            _ctx.LocalTypes[p.Identifier.Text] =
                isRefParam ? "@ref:" + paramType : paramType;
        }

        // FIX: Lambda-Preludes (Struct-Defs + statische Funktionen) müssen VOR der
        // Methodensignatur erscheinen, damit GCC die Funktionsnamen bei ihrer Nutzung
        // als Argument im Body bereits kennt (C99: kein implizites Function-Decl).
        // Da Preludes erst WÄHREND der Body-Verarbeitung gesammelt werden, markieren
        // wir die aktuelle Output-Position und verschieben die Preludes via
        // StringBuilder-Manipulation nachträglich an die richtige Stelle.
        var preSigPos = _ctx.Out.GetStringBuilder().Length;

        _ctx.Out.WriteLine(sig);
        _ctx.Out.WriteLine("{");
        _ctx.Indent();

        if (_ctx.CurrentReturnBuffer != null)
            _ctx.WriteLine("static char _ret_buf[CS2SX_RETURN_BUF_SIZE];");
        WriteTraceFrame(node.Identifier.Text);

        if (node.Body != null)
            foreach (var stmt in node.Body.Statements)
                _stmtWriter.Write(stmt);
        else if (node.ExpressionBody != null)
        {
            _ctx.WriteLine($"CS2SX_LINE({node.ExpressionBody.GetLocation().GetLineSpan().StartLinePosition.Line + 1});");
            var exprCode = _exprWriter.Write(node.ExpressionBody.Expression);
            if (cReturnType == "void")
                _ctx.WriteLine(exprCode + ";");
            else
                _ctx.WriteLine("return " + exprCode + ";");
        }

        _ctx.Dedent();
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        // Falls während der Body-Verarbeitung Lambda-Preludes gesammelt wurden:
        // Signatur + Body aus dem Buffer extrahieren, Preludes voranstellen, dann
        // den Method-Text wieder anfügen. So stehen die statischen Lambda-Funktionen
        // immer vor der Methode, die sie referenziert.
        if (_ctx.PendingLambdaPreludes.Count > 0)
        {
            var sb = _ctx.Out.GetStringBuilder();
            var methodText = sb.ToString(preSigPos, sb.Length - preSigPos);
            sb.Remove(preSigPos, sb.Length - preSigPos);
            _ctx.FlushLambdaPreludes();
            _ctx.Out.Write(methodText);
        }
    }

    // ── Records ───────────────────────────────────────────────────────────────

    /// The members a record compares and prints: its positional parameters, then the
    /// fields and auto-properties of its body (instance only).
    private List<(string csType, string name)> RecordMembers(RecordDeclarationSyntax node)
    {
        var list = new List<(string, string)>();
        foreach (var p in node.ParameterList?.Parameters ?? default)
            list.Add((_ctx.ResolveAlias(p.Type?.ToString().Trim() ?? "int"), p.Identifier.Text));
        foreach (var field in node.Members.OfType<FieldDeclarationSyntax>()
                     .Where(f => !f.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))))
            foreach (var v in field.Declaration.Variables)
                list.Add((_ctx.ResolveAlias(field.Declaration.Type.ToString().Trim()), v.Identifier.Text.TrimStart('_')));
        foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>()
                     .Where(p => !p.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)) && PropertyWriter.IsAutoProperty(p)))
            list.Add((_ctx.ResolveAlias(prop.Type.ToString().Trim()), prop.Identifier.Text.TrimStart('_')));
        return list;
    }

    /// record equality (like C#: every member) and ToString ("Pair { X = 1, Y = 2 }").
    private void WriteRecordValueFunctions(RecordDeclarationSyntax node, string name)
    {
        var members = RecordMembers(node);
        _ctx.Out.WriteLine($"int {name}_Equals({name}* a, {name}* b)");
        _ctx.Out.WriteLine("{");
        _ctx.Out.WriteLine("    if (a == b) return 1;");
        _ctx.Out.WriteLine("    if (!a || !b) return 0;");
        foreach (var (csType, field) in members)
        {
            var t = csType.TrimEnd('?');
            var cmp = t == "string" ? $"CS2SX_strcmp_safe(a->f_{field}, b->f_{field}) == 0"
                : TypeRegistry.IsRecordClass(t) ? $"{t}_Equals(a->f_{field}, b->f_{field})"
                : TypeRegistry.IsUserStruct(t) && !NullableHandler.IsNullable(csType) ? $"{t}_Equals(a->f_{field}, b->f_{field})"
                : NullableHandler.IsNullable(csType) && TypeRegistry.IsNullableValueType(csType)
                    ? $"(a->f_{field}.has == b->f_{field}.has && (!a->f_{field}.has || a->f_{field}.value == b->f_{field}.value))"
                : $"a->f_{field} == b->f_{field}";
            _ctx.Out.WriteLine($"    if (!({cmp})) return 0;");
        }
        _ctx.Out.WriteLine("    return 1;");
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();

        if (node.Members.OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.Text == "ToString" && m.ParameterList.Parameters.Count == 0))
            return;   // the record's own ToString
        var fmt = new System.Text.StringBuilder(name + " { ");
        var args = new List<string>();
        for (int i = 0; i < members.Count; i++)
        {
            var (csType, field) = members[i];
            var t = csType.TrimEnd('?');
            var code = "self->f_" + field;
            string spec;
            if (t == "string") { spec = "%s"; code = $"({code} ? {code} : \"\")"; }
            else if (TypeRegistry.IsRecordClass(t)) { spec = "%s"; code = $"({code} ? {t}_ToString({code}) : \"\")"; }
            else if (NullableHandler.IsNullable(csType) && TypeRegistry.IsNullableValueType(csType))
            {
                var inner = NullableHandler.GetInnerType(csType);
                var (s2, c2) = Writers.FormatArg.Adapt(inner, TypeRegistry.FormatSpecifier(TypeRegistry.MapType(inner)), code + ".value");
                spec = "%s";
                code = $"({code}.has ? ({{ char* _cs2sx_nv = _cs2sx_next_buf(); CS2SX_Format(_cs2sx_nv, \"{s2}\", {c2}); }}) : \"\")";
            }
            else if (TypeRegistry.IsPrimitive(t) || TypeRegistry.IsUserDefinedEnum(t))
                (spec, code) = Writers.FormatArg.Adapt(t, TypeRegistry.FormatSpecifier(TypeRegistry.MapType(t)), code);
            else if (TypeRegistry.ArcRoot(t) != null && !TypeRegistry.IsUserStruct(t)) { spec = "%s"; code = $"({code} ? CS2SX_Obj_ToString((void*){code}) : \"\")"; }
            else { spec = "%s"; code = "\"" + t + "\""; }
            fmt.Append(field + " = " + spec + (i < members.Count - 1 ? ", " : " "));
            args.Add(code);
        }
        fmt.Append('}');
        _ctx.Out.WriteLine($"const char* {name}_ToString({name}* self)");
        _ctx.Out.WriteLine("{");
        _ctx.Out.WriteLine("    if (!self) return \"\";");
        _ctx.Out.WriteLine("    char* buf = _cs2sx_next_buf();");
        _ctx.Out.WriteLine($"    return CS2SX_Format(buf, \"{fmt}\"{string.Concat(args.Select(a => ", " + a))});");
        _ctx.Out.WriteLine("}");
        _ctx.Out.WriteLine();
    }

    public override void VisitRecordDeclaration(RecordDeclarationSyntax node)
    {
        // record class → heap-allocated reference type (calloc + _rc ref-counting)
        // record struct → value type (plain C struct, no heap, no _rc)
        bool isRecordStruct = node.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword);

        // record struct is a plain value struct — same codegen as `struct`.
        if (isRecordStruct)
        {
            WriteValueStruct(node);
            return;
        }

        var name = node.Identifier.Text;
        _ctx.ClearClassContext();
        _ctx.CurrentClass = name;

        if (isRecordStruct)
            _ctx.ValueTypeStructs.Add(name); // treat as value type in type system

        // Collect positional record params as fields
        var paramFields = node.ParameterList?.Parameters
            .Select(p => (
                csType: _ctx.ResolveAlias(p.Type?.ToString().Trim() ?? "int"),
                fieldName: p.Identifier.Text))
            .ToList() ?? new();

        // Also collect any additional properties/fields in the body
        foreach (var (csType, fieldName) in paramFields)
            _ctx.FieldTypes[fieldName] = csType;

        if (_mode == TranspileMode.HeaderOnly)
        {
            _ctx.Out.WriteLine($"struct {name}");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            if (!isRecordStruct)
                _ctx.WriteLine("int _rc;");
            foreach (var (csType, fieldName) in paramFields)
            {
                var cType = TypeRegistry.MapType(csType);
                _ctx.WriteLine($"{cType}{(NeedsPtr(csType) ? "*" : "")} f_{fieldName};");
            }
            // Also emit regular members from the record body
            foreach (var field in node.Members.OfType<FieldDeclarationSyntax>()
                .Where(f => !f.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))))
            {
                var csType = _ctx.ResolveAlias(field.Declaration.Type.ToString().Trim());
                var cType = TypeRegistry.MapType(csType);
                foreach (var v in field.Declaration.Variables)
                    _ctx.WriteLine($"{cType}{(NeedsPtr(csType) ? "*" : "")} f_{v.Identifier.Text.TrimStart('_')};");
            }
            foreach (var prop in node.Members.OfType<PropertyDeclarationSyntax>()
                .Where(p => !p.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                         && PropertyWriter.IsAutoProperty(p)))
            {
                var csType = _ctx.ResolveAlias(prop.Type.ToString().Trim());
                var cType = TypeRegistry.MapType(csType);
                _ctx.WriteLine($"{cType}{(NeedsPtr(csType) ? "*" : "")} f_{prop.Identifier.Text.TrimStart('_')};");
            }
            _ctx.Dedent();
            _ctx.Out.WriteLine("};");
            _ctx.Out.WriteLine();

            // Constructor signature
            if (isRecordStruct)
            {
                // record struct: stack-allocatable constructor (returns by value)
                var paramDecls = BuildRecordParamList(paramFields);
                _ctx.Out.WriteLine($"{name} {name}_Make({paramDecls});");
            }
            else
            {
                if (paramFields.Count > 0)
                {
                    var paramDecls = string.Join(", ",
                        paramFields.Select(pf =>
                        {
                            var ct = TypeRegistry.MapType(pf.csType);
                            var ptr = NeedsPtr(pf.csType) ? "*" : "";
                            return $"{ct}{ptr} {pf.fieldName}";
                        }));
                    _ctx.Out.WriteLine($"{name}* {name}_New({paramDecls});");
                }
                else
                {
                    _ctx.Out.WriteLine($"{name}* {name}_New();");
                }
                _ctx.Out.WriteLine($"void {name}_Free({name}* self);");
                _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self);");
                if (TypeRegistry.ArcRoot(name) != null)
                    _ctx.Out.WriteLine($"extern const CS2SX_ClassInfo {name}_ClassInfo;");
                _ctx.Out.WriteLine($"int {name}_Equals({name}* a, {name}* b);");
                if (!node.Members.OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.Text == "ToString" && m.ParameterList.Parameters.Count == 0))
                    _ctx.Out.WriteLine($"const char* {name}_ToString({name}* self);");
            }

            // Method signatures from body
            RegisterClassOverloads(node, name);
            foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
                WriteMethodSignature(method, name);

            _ctx.Out.WriteLine();
        }
        else if (isRecordStruct)
        {
            // record struct implementation: returns value (no heap)
            _ctx.Out.WriteLine($"{name} {name}_Make({BuildRecordParamList(paramFields)})");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            _ctx.WriteLine($"{name} self;");
            _ctx.WriteLine("memset(&self, 0, sizeof(self));");
            foreach (var (csType, fieldName) in paramFields)
                _ctx.WriteLine($"self.f_{fieldName} = {fieldName};");
            _ctx.Dedent();
            _ctx.Out.WriteLine("    return self;");
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();

            RegisterClassOverloads(node, name);
            foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
                VisitMethodDeclaration(method);
        }
        else
        {
            WriteRecordValueFunctions(node, name);
            // record class: heap-allocated, reference-counted
            _ctx.Out.WriteLine($"{name}* {name}_New({BuildRecordParamList(paramFields)})");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            _ctx.WriteLine($"{name}* self = ({name}*)calloc(1, sizeof({name}));");
            _ctx.WriteLine("if (!self) return NULL;");
            _ctx.WriteLine("self->_rc = 1;");
            foreach (var (csType, fieldName) in paramFields)
            {
                // The record's Free releases class-typed members, so it takes a reference.
                var arcRoot = TypeRegistry.ArcRoot(csType.TrimEnd('?'));
                var collPrefix = Arc.CollectionPrefix(csType);
                _ctx.WriteLine(csType.TrimEnd('?') == "string"
                    ? $"CS2SX_STR_STORE(self->f_{fieldName}, {fieldName});"   // its own copy, like a class field
                    : arcRoot != null
                    ? $"self->f_{fieldName} = CS2SX_RETAIN({arcRoot}, {fieldName});"
                    : collPrefix != null
                        ? $"self->f_{fieldName} = {collPrefix}_Retain({fieldName});"   // freed with the record
                        : Arc.RcValue(csType) is { } recRc
                            ? $"self->f_{fieldName} = {fieldName}; {recRc.retain}(self->f_{fieldName});"
                            : $"self->f_{fieldName} = {fieldName};");
            }
            // Initializers of the body's auto-properties and fields: `public bool Ready { get; init; } = true;`
            foreach (var member in node.Members)
            {
                (string csType, string field, ExpressionSyntax value)? init = member switch
                {
                    PropertyDeclarationSyntax { Initializer: { } pi } prop when PropertyWriter.IsAutoProperty(prop)
                        && !prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                        => (prop.Type.ToString().Trim(), prop.Identifier.Text.TrimStart('_'), pi.Value),
                    FieldDeclarationSyntax fd when !fd.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword) || m.IsKind(SyntaxKind.ConstKeyword))
                        && fd.Declaration.Variables.Count == 1 && fd.Declaration.Variables[0].Initializer is { } fi
                        => (fd.Declaration.Type.ToString().Trim(), fd.Declaration.Variables[0].Identifier.Text.TrimStart('_'), fi.Value),
                    _ => null,
                };
                if (init is not { } iv) continue;
                var value = _exprWriter.Write(iv.value);
                _ctx.WriteLine(iv.csType.TrimEnd('?') == "string"
                    ? $"CS2SX_STR_STORE(self->f_{iv.field}, {value});"
                    : $"self->f_{iv.field} = {value};");
            }
            // The initial reference belongs to the current frame (see T_New).
            if (TypeRegistry.ArcRoot(name) != null)
                _ctx.WriteLine($"CS2SX_ReleaseLater(self, (CS2SX_FreeFn){name}_Free);");
            _ctx.Dedent();
            _ctx.Out.WriteLine("    return self;");
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();

            // Free
            _ctx.Out.WriteLine($"void {name}_Free({name}* self)");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            _ctx.WriteLine("if (!self) return;");
            _ctx.WriteLine("if (--self->_rc > 0) return;");
            foreach (var (csType, fieldName) in paramFields)
            {
                var fieldExpr = $"self->f_{fieldName}";
                if (csType.TrimEnd('?') == "string")
                {
                    _ctx.WriteLine($"CS2SX_StrDrop({fieldExpr}); {fieldExpr} = NULL;");
                    continue;
                }
                if (Arc.RcValue(csType) is { } recFree)
                {
                    _ctx.WriteLine($"if ({fieldExpr}) {{ {recFree.free}({fieldExpr}); {fieldExpr} = NULL; }}");
                    continue;
                }
                if (TypeRegistry.IsList(csType))
                {
                    var inner = TypeRegistry.GetListInnerType(csType) ?? "int";
                    var cInner = inner == "string" ? "str" : TypeRegistry.MapType(inner);
                    _ctx.WriteLine($"if ({fieldExpr}) {{ List_{cInner}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                else if (TypeRegistry.IsDictionary(csType))
                {
                    var types = TypeRegistry.GetDictionaryTypes(csType);
                    if (types.HasValue)
                    {
                        var ck = types.Value.key == "string" ? "str" : TypeRegistry.MapType(types.Value.key);
                        var cv = types.Value.val == "string" ? "str" : TypeRegistry.MapType(types.Value.val);
                        _ctx.WriteLine($"if ({fieldExpr}) {{ Dict_{ck}_{cv}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                    }
                }
                else if (TypeRegistry.IsStringBuilder(csType))
                {
                    _ctx.WriteLine($"if ({fieldExpr}) {{ StringBuilder_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
                else if (TypeRegistry.NeedsPointerSuffix(csType)
                         && !TypeRegistry.IsPrimitive(csType)
                         && csType != "string"
                         && !TypeRegistry.IsLibNxStruct(csType))
                {
                    var cType = TypeRegistry.MapType(csType);
                    _ctx.WriteLine($"if ({fieldExpr}) {{ {cType}_Free({fieldExpr}); {fieldExpr} = NULL; }}");
                }
            }
            _ctx.WriteLine("free(self);");
            _ctx.Dedent();
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();

            _ctx.Out.WriteLine($"{name}* {name}_Retain({name}* self)");
            _ctx.Out.WriteLine("{");
            _ctx.Out.WriteLine($"    if (self) self->_rc++;");
            _ctx.Out.WriteLine($"    return self;");
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();
            // Records are leaves for the cycle collector (lists of records refer to this).
            if (TypeRegistry.ArcRoot(name) != null)
            {
                _ctx.Out.WriteLine($"const CS2SX_GcKind {name}_GcKind = {{ offsetof({name}, _rc), CS2SX_GcLeaf, (CS2SX_FreeFn){name}_Free }};");
                _ctx.Out.WriteLine($"const CS2SX_ClassInfo {name}_ClassInfo = {{ \"{name}\", NULL, (const char* (*)(void*)){name}_ToString }};");
                _ctx.Out.WriteLine();
            }

            // Method bodies
            RegisterClassOverloads(node, name);
            foreach (var method in node.Members.OfType<MethodDeclarationSyntax>())
                VisitMethodDeclaration(method);
        }

        _ctx.ClearClassContext();
    }

    private string BuildRecordParamList(List<(string csType, string fieldName)> paramFields)
    {
        if (paramFields.Count == 0) return "";
        return string.Join(", ", paramFields.Select(pf =>
        {
            var ct = TypeRegistry.MapType(pf.csType);
            var ptr = NeedsPtr(pf.csType) ? "*" : "";
            return $"{ct}{ptr} {pf.fieldName}";
        }));
    }

    // ── Indexer ───────────────────────────────────────────────────────────────

    public override void VisitIndexerDeclaration(IndexerDeclarationSyntax node)
    {
        var className = _ctx.CurrentClass;
        if (string.IsNullOrEmpty(className)) return;

        _ctx.IndexerClasses.Add(className);

        var retType = TypeRegistry.MapType(_ctx.ResolveAlias(node.Type.ToString().Trim()));
        var needsPtr = TypeRegistry.NeedsPointerSuffix(node.Type.ToString().Trim())
                    && !retType.EndsWith("*");
        var retDecl = retType + (needsPtr ? "*" : "");

        // Build index parameter declarations
        var indexParams = string.Join(", ",
            node.ParameterList.Parameters.Select(p => BuildParamDecl(p)));

        bool hasGet = node.AccessorList?.Accessors
            .Any(a => a.IsKind(SyntaxKind.GetAccessorDeclaration)) == true;
        bool hasSet = node.AccessorList?.Accessors
            .Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration)) == true;

        if (_mode == TranspileMode.HeaderOnly)
        {
            if (hasGet)
                _ctx.Out.WriteLine($"{retDecl} {className}_get({className}* self, {indexParams});");
            if (hasSet)
                _ctx.Out.WriteLine($"void {className}_set({className}* self, {indexParams}, {retDecl} value);");
            return;
        }

        // Implementation
        var getAccessor = node.AccessorList?.Accessors
            .FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
        if (getAccessor != null)
        {
            _ctx.ClearMethodContext();
            _ctx.CurrentReturnBuffer = null;
            foreach (var p in node.ParameterList.Parameters)
            {
                _ctx.LocalTypes[p.Identifier.Text] = p.Type?.ToString().Trim() ?? "int";
            }
            _ctx.Out.WriteLine($"{retDecl} {className}_get({className}* self, {indexParams})");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            if (getAccessor.Body != null)
                foreach (var stmt in getAccessor.Body.Statements)
                    _stmtWriter.Write(stmt);
            else if (getAccessor.ExpressionBody != null)
                _ctx.WriteLine($"return {_exprWriter.Write(getAccessor.ExpressionBody.Expression)};");
            _ctx.Dedent();
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();
        }

        var setAccessor = node.AccessorList?.Accessors
            .FirstOrDefault(a => a.IsKind(SyntaxKind.SetAccessorDeclaration));
        if (setAccessor != null)
        {
            _ctx.ClearMethodContext();
            foreach (var p in node.ParameterList.Parameters)
                _ctx.LocalTypes[p.Identifier.Text] = p.Type?.ToString().Trim() ?? "int";
            _ctx.LocalTypes["value"] = node.Type.ToString().Trim();
            _ctx.Out.WriteLine($"void {className}_set({className}* self, {indexParams}, {retDecl} value)");
            _ctx.Out.WriteLine("{");
            _ctx.Indent();
            if (setAccessor.Body != null)
                foreach (var stmt in setAccessor.Body.Statements)
                    _stmtWriter.Write(stmt);
            else if (setAccessor.ExpressionBody != null)
                _ctx.WriteLine($"{_exprWriter.Write(setAccessor.ExpressionBody.Expression)};");
            _ctx.Dedent();
            _ctx.Out.WriteLine("}");
            _ctx.Out.WriteLine();
        }
    }

    // ── Property ─────────────────────────────────────────────────────────────

    public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        var csType = ResolvePropertyType(node);
        _ctx.PropertyTypes[node.Identifier.Text] = csType;
        if (PropertyWriter.IsAutoProperty(node))
            _ctx.FieldTypes[node.Identifier.Text] = csType;
        else
            _ctx.ComputedPropertyNames.Add(node.Identifier.Text);
        base.VisitPropertyDeclaration(node);
    }

    // ── Utilities ─────────────────────────────────────────────────────────────

    internal void LoadBaseFields(string baseType)
    {
        if (baseType is "Control" or "Label" or "Button" or "ProgressBar")
        {
            foreach (var f in TypeRegistry.ControlFields)
                _ctx.BaseFieldTypes[f] = "int";
            // PascalCase aliases so C# property access (X, Y, Width, Height) also resolves
            _ctx.BaseFieldTypes["X"] = "int";
            _ctx.BaseFieldTypes["Y"] = "int";
            _ctx.BaseFieldTypes["Width"] = "int";
            _ctx.BaseFieldTypes["Height"] = "int";
            _ctx.BaseFieldTypes["Visible"] = "int";
            _ctx.BaseFieldTypes["Focusable"] = "int";
        }

        if (baseType is "Button")
        {
            _ctx.BaseFieldTypes["focused"] = "int";
            _ctx.BaseFieldTypes["OnClick"] = "Action";
            _ctx.BaseFieldTypes["text"] = "string";
        }
        if (baseType is "Label")
            _ctx.BaseFieldTypes["text"] = "string";
        if (baseType is "ProgressBar")
        {
            _ctx.BaseFieldTypes["value"] = "int";
            _ctx.BaseFieldTypes["width_chars"] = "int";
        }

        // Benutzerdefinierte Basisklassen: Felder über das SemanticModel auflösen.
        // Ohne diese Info würde der Transpiler z.B. "self->speed" emittieren statt
        // "self->base.speed" für ein Feld, das in der Elternklasse definiert ist.
        if (_ctx.SemanticModel == null) return;
        if (IsControlSubclass(baseType) || baseType is "SwitchApp") return;

        try
        {
            var compilation = _ctx.SemanticModel.Compilation;
            var baseSym = compilation.GetTypeByMetadataName(baseType)
                       ?? compilation.GlobalNamespace
                              .GetTypeMembers(baseType)
                              .FirstOrDefault();
            if (baseSym == null) return;

            foreach (var member in baseSym.GetMembers())
            {
                string? csType = null;
                string memberName;
                switch (member)
                {
                    case IFieldSymbol f when !f.IsStatic && !f.IsConst:
                        csType = TranspilerContext.FormatTypeSymbol(f.Type);
                        memberName = f.Name.TrimStart('_');
                        _ctx.BaseFieldTypes[memberName] = csType;
                        break;
                    case IPropertySymbol p when !p.IsStatic:
                        csType = TranspilerContext.FormatTypeSymbol(p.Type);
                        memberName = p.Name;
                        _ctx.BaseFieldTypes[memberName] = csType;
                        break;
                }
            }
        }
        catch { }
    }

    internal static bool IsControlSubclass(string baseType) =>
        baseType is "Control" or "Label" or "Button" or "ProgressBar";

    internal static bool NeedsPtr(string csType)
    {
        var cMapped = TypeRegistry.MapType(csType);
        if (cMapped.EndsWith("*")) return false; // MapType already added pointer
        if (TypeRegistry.IsTuple(csType)) return false;   // _TupleN_… is a value struct
        return TypeRegistry.NeedsPointerSuffix(csType)
            || TypeRegistry.IsStringBuilder(csType)
            || TypeRegistry.IsList(csType)
            || TypeRegistry.IsDictionary(csType)
            || TypeRegistry.IsControlType(csType);
    }

    internal string BuildParamDecl(ParameterSyntax p) =>
        BuildParamDecl(p, skipThis: false);

    internal string BuildParamDecl(ParameterSyntax p, bool skipThis)
    {
        if (p.Type == null) return p.Identifier.Text;

        var csType = _ctx.ResolveAlias(p.Type.ToString().Trim());

        if (_ctx.SemanticModel != null)
        {
            try
            {
                var typeInfo = _ctx.SemanticModel.GetTypeInfo(p.Type);
                if (typeInfo.Type != null && typeInfo.Type is not IErrorTypeSymbol)
                    csType = TranspilerContext.FormatTypeSymbol(typeInfo.Type);
            }
            catch { }
        }

        bool isRef = p.Modifiers.Any(m =>
            m.IsKind(SyntaxKind.RefKeyword) || m.IsKind(SyntaxKind.OutKeyword));

        if (_genericCollector != null && _genericCollector.GenericClasses.ContainsKey(csType))
            return csType + "* " + p.Identifier;

        // `params T[] xs` is an ordinary array parameter: arrays carry their length,
        // and call sites pack the expanded form (InvocationDispatcher.PackParamsArgs).
        if (p.Modifiers.Any(m => m.IsKind(SyntaxKind.ParamsKeyword)) && csType.EndsWith("[]"))
            return $"{ArrayModel.ElemCType(csType[..^2])}* {p.Identifier}";

        if (NullableHandler.IsNullable(csType))
        {
            var nullableC = TypeRegistry.MapType(csType); // Nullable_T value struct
            return isRef ? $"{nullableC}* {p.Identifier}" : $"{nullableC} {p.Identifier}";
        }

        if (csType.EndsWith("[]"))
        {
            var baseType = csType[..^2].Trim();
            var cBase = baseType == "string" ? "const char*" : TypeRegistry.MapType(baseType);
            var arrPtr = TypeRegistry.NeedsPointerSuffix(baseType) ? "**" : "*";
            return $"{cBase}{arrPtr} {p.Identifier}";
        }

        if (_genericCollector != null && _genericCollector.Interfaces.ContainsKey(csType))
            return csType + "* " + p.Identifier;

        var cType = TypeRegistry.MapType(csType);
        var isPrim = TypeRegistry.IsPrimitive(csType) && !TypeRegistry.IsStringBuilder(csType)   // a StringBuilder is a pointer
                  || csType == "string"
                  || _ctx.EnumDefs.ContainsKey(csType)
                  || TypeRegistry.IsUserDefinedEnum(csType) // enum from another file → value
                  || TypeRegistry.IsUserStruct(csType) || TypeRegistry.IsTuple(csType)   // value structs
                  || TypeRegistry.IsDelegate(csType); // function pointer typedefs — no extra *

        if (isRef)
        {
            if (csType == "string")
                return $"const char** {p.Identifier}";
            // ref/out of a class: the caller's variable (a pointer) is changed.
            if (!isPrim && !cType.EndsWith("*") && TypeRegistry.NeedsPointerSuffix(csType))
                return $"{cType}** {p.Identifier}";
            return $"{cType}* {p.Identifier}";
        }

        // MapType already appends '*' for List<T>, Dictionary<K,V> etc.
        // Do not add another '*' in that case to avoid double-pointer.
        var ptr = (!isPrim && !cType.EndsWith("*")) ? "*" : "";
        return $"{cType}{ptr} {p.Identifier}";
    }
}