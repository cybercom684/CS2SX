// ============================================================================
// CS2SX — Transpiler/GenericInstantiationCollector.cs  (FIXED)
//
// Fixes:
//   1. CName für Multi-Typ-Parameter korrekt: Pair<string,float> → Pair_str_float
//      (vorher: Pair_str_float war schon korrekt, aber verschachtelte Generics
//       wie Stack<List<int>> → Stack_List_int_ptr wurden nicht flach gemacht)
//   2. MapToCSuffix kennt jetzt alle primitiven Typen aus TypeRegistry
//   3. Deduplizierung von CName-Kollisionen (zwei verschiedene Instantiierungen
//      die zufällig denselben CName erzeugen würden → Warnung + Skip)
// ============================================================================

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using CS2SX.Core;
using CS2SX.Logging;

namespace CS2SX.Transpiler;

/// <summary>
/// Repräsentiert eine konkrete Instantiierung eines generischen Typs.
/// Stack&lt;int&gt;  →  GenericInstantiation("Stack", ["int"])
/// </summary>
public sealed record GenericInstantiation(
    string BaseName,
    IReadOnlyList<string> TypeArguments)
{
    /// <summary>
    /// Eindeutiger C-Bezeichner: Stack_int, Pair_str_float, Map_str_List_int
    ///
    /// FIX: Verschachtelte Generics werden flach gemacht:
    ///   Stack<List<int>> → Stack_List_int  (nicht Stack_List_int_ptr)
    ///   Pair<string,float> → Pair_str_float
    /// </summary>
    public string CName => BaseName + "_" + string.Join("_", TypeArguments.Select(MapToCSuffix));

    public override string ToString() =>
        BaseName + "<" + string.Join(", ", TypeArguments) + ">";

    /// <summary>
    /// Mappt einen C#-Typ auf einen C-Namens-Suffix.
    /// Verschachtelte Generics werden rekursiv aufgelöst.
    /// </summary>
    internal static string MapToCSuffix(string csType)
    {
        csType = csType.Trim();

        // Direkte Primitive
        var primitive = csType switch
        {
            "string" => "str",
            "int" => "int",
            "uint" => "uint",
            "long" => "long",
            "ulong" => "ulong",
            "short" => "short",
            "ushort" => "ushort",
            "byte" => "byte",
            "sbyte" => "sbyte",
            "float" => "float",
            "double" => "double",
            "bool" => "bool",
            "char" => "char",
            "object" => "obj",
            "void" => "void",
            "u8" => "u8",
            "u16" => "u16",
            "u32" => "u32",
            "u64" => "u64",
            "s8" => "s8",
            "s16" => "s16",
            "s32" => "s32",
            "s64" => "s64",
            _ => null,
        };
        if (primitive != null) return primitive;

        // Array: T[] → T_arr
        if (csType.EndsWith("[]"))
            return MapToCSuffix(csType[..^2]) + "_arr";

        // Nullable: T? → T
        if (csType.EndsWith("?"))
            return MapToCSuffix(csType[..^1]);

        // Generischer Typ: List<T> → List_T, Pair<K,V> → Pair_K_V
        var angleIdx = csType.IndexOf('<');
        if (angleIdx > 0 && csType.EndsWith(">"))
        {
            var outerName = csType[..angleIdx];
            var innerPart = csType[(angleIdx + 1)..^1];
            var innerArgs = SplitTypeArgs(innerPart);
            var suffix = string.Join("_", innerArgs.Select(MapToCSuffix));
            return outerName + "_" + suffix;
        }

        // Unbekannter Typ → direkt verwenden (bereinigt)
        return csType.Replace(".", "_").Replace(" ", "");
    }

    /// <summary>
    /// Teilt Typ-Argumente korrekt auf — respektiert verschachtelte &lt;&gt;.
    /// "string, float" → ["string", "float"]
    /// "int, List&lt;string&gt;" → ["int", "List&lt;string&gt;"]
    /// </summary>
    private static List<string> SplitTypeArgs(string s)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        int depth = 0;

        foreach (char c in s)
        {
            if (c == '<') { depth++; current.Append(c); }
            else if (c == '>') { depth--; current.Append(c); }
            else if (c == ',' && depth == 0)
            {
                result.Add(current.ToString().Trim());
                current.Clear();
            }
            else current.Append(c);
        }

        if (current.Length > 0)
            result.Add(current.ToString().Trim());

        return result;
    }
}

/// <summary>
/// Sammelt alle konkreten Generic-Instantiierungen aus einer Menge von Quelldateien.
/// </summary>
public sealed class GenericInstantiationCollector
{
    private readonly Dictionary<string, HashSet<string>> _seen =
        new(StringComparer.Ordinal);

    // FIX: CName-Deduplizierung — verhindert Kollisionen
    private readonly HashSet<string> _usedCNames =
        new(StringComparer.Ordinal);

    private readonly List<GenericInstantiation> _instantiations = new();

    public Dictionary<string, ClassDeclarationSyntax> GenericClasses
    {
        get;
    } =
        new(StringComparer.Ordinal);

    public Dictionary<string, MethodDeclarationSyntax> GenericMethods
    {
        get;
    } =
        new(StringComparer.Ordinal);

    public Dictionary<string, InterfaceDeclarationSyntax> Interfaces
    {
        get;
    } =
        new(StringComparer.Ordinal);

    public Dictionary<string, List<(string className, MethodDeclarationSyntax method)>> ExtensionMethods
    {
        get;
    } =
        new(StringComparer.Ordinal);

    public IReadOnlyList<GenericInstantiation> Instantiations => _instantiations;

    /// <summary>
    /// Alle List&lt;T&gt;-Nutzungen wo T ein User-Typ ist (kein Primitiv, kein string).
    /// Für jedes T wird CS2SX_LIST_DEFINE_PTR(T) in _generics.h emittiert.
    /// </summary>
    public IReadOnlySet<string> ListOfUserClassInstantiations => _listUserClasses;
    /// List<List<X>>: the C names of the inner lists (List_int), each a list of lists.
    public IReadOnlySet<string> ListOfListInstantiations => _listOfLists;
    private readonly HashSet<string> _listOfLists = new(StringComparer.Ordinal);
    private readonly HashSet<string> _listUserClasses = new(StringComparer.Ordinal);

    /// C typedefs of delegate element types of List&lt;Func&lt;int&gt;&gt; etc. — the elements are
    /// CS2SX_Delegate* values, so these get CS2SX_LIST_DEFINE(Func_int_t).
    public IReadOnlySet<string> ListOfDelegateInstantiations => _listDelegates;
    private readonly HashSet<string> _listDelegates = new(StringComparer.Ordinal);

    // ── Öffentliche API ───────────────────────────────────────────────────────

    public void Collect(IReadOnlyList<string> sourceFiles, IReadOnlyList<string>? stubFiles = null)
    {
        var allFiles = sourceFiles.ToList();
        if (stubFiles != null) allFiles.AddRange(stubFiles);

        // Pass 1: Definitionen sammeln
        foreach (var file in allFiles)
        {
            try
            {
                var source = File.ReadAllText(file);
                var tree = CSharpSyntaxTree.ParseText(source,
                    new CSharpParseOptions(LanguageVersion.CSharp12),
                    path: file);
                CollectDefinitions(tree, file);
            }
            catch (Exception ex)
            {
                Log.Warning($"GenericCollector: Datei nicht lesbar: {file} ({ex.Message})");
            }
        }

        // Pass 2: Instantiierungen (nur Projektdateien)
        foreach (var file in sourceFiles)
        {
            try
            {
                var source = File.ReadAllText(file);
                var tree = CSharpSyntaxTree.ParseText(source,
                    new CSharpParseOptions(LanguageVersion.CSharp12),
                    path: file);
                CollectInstantiations(tree);
            }
            catch (Exception ex)
            {
                Log.Warning($"GenericCollector: Instantiierung-Scan fehlgeschlagen: {file} ({ex.Message})");
            }
        }

        // Pass 3: Transitive instantiation — if Container<T> uses List<T> internally,
        // and Container<int> was registered, also register List<int>.
        int before = _instantiations.Count;
        CollectTransitiveInstantiations();
        int added = _instantiations.Count - before;

        Log.Info($"GenericCollector: {GenericClasses.Count} generische Klasse(n), "
               + $"{Interfaces.Count} Interface(s), "
               + $"{_instantiations.Count} Instantiierung(en)"
               + (added > 0 ? $" ({added} transitiv)" : "")
               + $", {ExtensionMethods.Values.SelectMany(v => v).Count()} Extension-Methode(n)");
    }

    // ── Pass 3: Transitive instantiation ─────────────────────────────────────

    private void CollectTransitiveInstantiations()
    {
        bool changed;
        do
        {
            changed = false;
            // Snapshot so we can safely add to _instantiations while iterating
            var snapshot = _instantiations.ToList();

            foreach (var inst in snapshot)
            {
                if (!GenericClasses.TryGetValue(inst.BaseName, out var cls)) continue;

                // Build T→concrete map for this instantiation
                var typeMap = BuildTransitiveTypeMap(cls, inst);

                // Scan every generic name usage in the class body
                foreach (var gn in cls.DescendantNodes().OfType<GenericNameSyntax>())
                {
                    var nestedBase = gn.Identifier.Text;
                    if (!GenericClasses.ContainsKey(nestedBase)) continue;

                    var args = gn.TypeArgumentList.Arguments
                        .Select(a =>
                        {
                            var t = NormalizeTypeName(a.ToString().Trim());
                            return typeMap.TryGetValue(t, out var mapped) ? mapped : t;
                        })
                        .ToList();

                    if (args.Any(a => a.Contains('<'))) continue; // skip still-unresolved

                    int countBefore = _instantiations.Count;
                    RegisterInstantiation(nestedBase, args);
                    if (_instantiations.Count > countBefore) changed = true;
                }
            }
        } while (changed);
    }

    private static Dictionary<string, string> BuildTransitiveTypeMap(
        ClassDeclarationSyntax cls, GenericInstantiation inst)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var typeParams = cls.TypeParameterList?.Parameters.ToList()
                         ?? new List<TypeParameterSyntax>();
        for (int i = 0; i < typeParams.Count && i < inst.TypeArguments.Count; i++)
            map[typeParams[i].Identifier.Text] = inst.TypeArguments[i];
        return map;
    }

    // ── Pass 1: Definitionen ──────────────────────────────────────────────────

    private void CollectDefinitions(SyntaxTree tree, string filePath)
    {
        var root = tree.GetRoot();

        foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            if (cls.TypeParameterList?.Parameters.Count > 0)
            {
                var name = cls.Identifier.Text;
                GenericClasses[name] = cls;
                Log.Debug($"GenericCollector: Generische Klasse '{name}' in {Path.GetFileName(filePath)}");
            }

            bool isStaticClass = cls.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
            if (isStaticClass)
            {
                foreach (var method in cls.Members.OfType<MethodDeclarationSyntax>())
                {
                    bool isStatic = method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
                    if (!isStatic) continue;

                    var firstParam = method.ParameterList.Parameters.FirstOrDefault();
                    if (firstParam == null) continue;

                    bool hasThis = firstParam.Modifiers.Any(m => m.IsKind(SyntaxKind.ThisKeyword));
                    if (!hasThis) continue;

                    var extendedType = firstParam.Type?.ToString().Trim() ?? "";
                    var baseExtType = StripGenericSuffix(extendedType);

                    if (!ExtensionMethods.TryGetValue(baseExtType, out var list))
                    {
                        list = new List<(string, MethodDeclarationSyntax)>();
                        ExtensionMethods[baseExtType] = list;
                    }
                    list.Add((cls.Identifier.Text, method));

                    Log.Debug($"GenericCollector: Extension '{cls.Identifier.Text}.{method.Identifier.Text}' für '{baseExtType}'");
                }
            }

            foreach (var method in cls.Members.OfType<MethodDeclarationSyntax>())
            {
                if (method.TypeParameterList?.Parameters.Count > 0)
                {
                    var key = cls.Identifier.Text + "." + method.Identifier.Text;
                    GenericMethods[key] = method;
                }
            }
        }

        foreach (var iface in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
        {
            Interfaces[iface.Identifier.Text] = iface;
            TypeRegistry.RegisterInterfaceType(iface.Identifier.Text);
            Log.Debug($"GenericCollector: Interface '{iface.Identifier.Text}' gefunden");
        }
    }

    // ── Pass 2: Instantiierungen ──────────────────────────────────────────────

    private void CollectInstantiations(SyntaxTree tree)
    {
        var root = tree.GetRoot();

        foreach (var obj in root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            if (obj.Type is GenericNameSyntax gn) TryRegister(gn);

        foreach (var local in root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>())
            if (local.Declaration.Type is GenericNameSyntax gn) TryRegister(gn);

        foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
            if (field.Declaration.Type is GenericNameSyntax gn) TryRegister(gn);

        foreach (var prop in root.DescendantNodes().OfType<PropertyDeclarationSyntax>())
            if (prop.Type is GenericNameSyntax gn) TryRegister(gn);

        foreach (var param in root.DescendantNodes().OfType<ParameterSyntax>())
            if (param.Type is GenericNameSyntax gn) TryRegister(gn);

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            if (method.ReturnType is GenericNameSyntax gn) TryRegister(gn);

        foreach (var inv in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (inv.Expression is MemberAccessExpressionSyntax mem
                && mem.Name is GenericNameSyntax gm)
                TryRegister(gm);
            else if (inv.Expression is GenericNameSyntax gn2)
                TryRegister(gn2);
        }

        foreach (var cast in root.DescendantNodes().OfType<CastExpressionSyntax>())
            if (cast.Type is GenericNameSyntax gn) TryRegister(gn);

        // List<UserClass>-Instantiierungen sammeln (für CS2SX_LIST_DEFINE_PTR)
        foreach (var gn in root.DescendantNodes().OfType<GenericNameSyntax>())
        {
            TryRegisterListUserClass(gn);
            TryRegisterUserCollection(gn);
        }
    }

    /// Stack/Queue/HashSet/Dictionary with a user type (class, struct, enum) as an
    /// argument: their C types are not predefined in switchforms.h — _generics.h
    /// defines them (GenericExpander).
    public IReadOnlySet<(string Kind, string? Key, string Elem)> UserCollectionInstantiations => _userCollections;
    private readonly HashSet<(string Kind, string? Key, string Elem)> _userCollections = new();

    private void TryRegisterUserCollection(GenericNameSyntax gn)
    {
        var kind = gn.Identifier.Text;
        var args = gn.TypeArgumentList.Arguments.Select(a => a.ToString().Trim()).ToList();
        // A list as a dictionary value (Dictionary<string, List<int>>) is fine; other
        // nested generics, tuples and nullables are not.
        static bool SimpleList(string a) =>
            a.StartsWith("List<", StringComparison.Ordinal) && a.EndsWith('>') && a.IndexOf('<', 5) < 0;
        if (args.Any(a => (a.Contains('<') && !SimpleList(a)) || a.Contains('(') || a.EndsWith('?'))) return;
        static bool IsUserType(string t) =>
            t == "object" || !TypeRegistry.IsPrimitive(t) && t != "string";   // object: counted values
        // switchforms.h predefines Stack/Queue/HashSet only for int, float and double.
        static bool Predefined(string t) => t is "int" or "float" or "double";
        switch (kind)
        {
            case "Stack" or "Queue" or "HashSet" when args.Count == 1 && (IsUserType(args[0]) || args[0] == "string")
                                                     && !Predefined(args[0]) && !SimpleList(args[0]):
                _userCollections.Add((kind, null, args[0]));
                break;
            case "Dictionary" when args.Count == 2 && (IsUserType(args[0]) || IsUserType(args[1])):
                _userCollections.Add((kind, args[0], args[1]));
                break;
        }
    }

    private void TryRegisterListUserClass(GenericNameSyntax gn)
    {
        if (gn.Identifier.Text != "List") return;
        if (gn.TypeArgumentList.Arguments.Count != 1) return;

        var arg = gn.TypeArgumentList.Arguments[0].ToString().Trim();

        // Primitiv oder string → bereits via CS2SX_LIST_DEFINE in switchforms.h abgedeckt
        if (TypeRegistry.IsPrimitive(arg) || arg == "string") return;
        if (arg is "DateTime" or "TimeSpan") return;   // predefined next to their typedefs

        if (TypeRegistry.IsDelegate(arg))
        {
            _listDelegates.Add(TypeRegistry.MapType(arg));
            return;
        }

        // List<List<X>>: a list holding references to lists (one level of nesting).
        if (arg.StartsWith("List<", StringComparison.Ordinal) && arg.EndsWith('>') && arg.IndexOf('<', 5) < 0)
        {
            _listOfLists.Add("List_" + TypeRegistry.ListElementName(arg[5..^1].Trim()));
            return;
        }

        // Verschachtelte Generics / Nullable vorerst überspringen
        if (arg.Contains('<') || arg.EndsWith('?')) return;

        // Tuple types → handled as _Tuple2_* struct via CS2SX_LIST_DEFINE_PTR
        if (arg.StartsWith('('))
        {
            var structName = TypeRegistry.GetTupleStructName(arg);
            if (!string.IsNullOrEmpty(structName) && _listUserClasses.Add(structName))
                Log.Debug($"GenericCollector: List<{arg}> → CS2SX_LIST_DEFINE_PTR({structName}) vorgemerkt");
            return;
        }

        // Enum types are value types — skip pointer-list macro (they need plain list, not PTR variant)
        if (TypeRegistry.IsUserDefinedEnum(arg)) return;

        if (_listUserClasses.Add(arg))
            Log.Debug($"GenericCollector: List<{arg}> → CS2SX_LIST_DEFINE_PTR({arg}) vorgemerkt");
    }

    // ── Registrierung ──────────────────────────────────────────────────────────

    private void TryRegister(GenericNameSyntax genericName)
    {
        var baseName = genericName.Identifier.Text;
        if (!GenericClasses.ContainsKey(baseName)) return;

        var typeArgs = genericName.TypeArgumentList.Arguments
            .Select(a => NormalizeTypeName(a.ToString().Trim()))
            .ToList();

        if (typeArgs.Count == 0) return;

        // Verschachtelte Generics rekursiv registrieren
        foreach (var arg in genericName.TypeArgumentList.Arguments)
            if (arg is GenericNameSyntax nested) TryRegister(nested);

        RegisterInstantiation(baseName, typeArgs);
    }

    private void RegisterInstantiation(string baseName, List<string> typeArgs)
    {
        if (!_seen.TryGetValue(baseName, out var seenSet))
        {
            seenSet = new HashSet<string>(StringComparer.Ordinal);
            _seen[baseName] = seenSet;
        }

        var key = string.Join(",", typeArgs);
        if (!seenSet.Add(key)) return;

        var inst = new GenericInstantiation(baseName, typeArgs);

        // FIX: CName-Kollision prüfen
        if (!_usedCNames.Add(inst.CName))
        {
            Log.Warning($"GenericCollector: CName-Kollision für '{inst.CName}' — Instantiierung '{inst}' wird übersprungen");
            return;
        }

        _instantiations.Add(inst);
        Log.Debug($"GenericCollector: Neue Instantiierung: {inst} → {inst.CName}");
    }

    // ── Hilfsmethoden ──────────────────────────────────────────────────────────

    private static string NormalizeTypeName(string csType)
    {
        if (csType.EndsWith("?")) return csType[..^1];
        return csType;
    }

    private static string StripGenericSuffix(string typeName)
    {
        var idx = typeName.IndexOf('<');
        return idx >= 0 ? typeName[..idx] : typeName;
    }

    public IEnumerable<GenericInstantiation> GetInstantiations(string baseName) =>
        _instantiations.Where(i => i.BaseName == baseName);

    public bool IsInstantiated(string baseName) =>
        _seen.ContainsKey(baseName);
}