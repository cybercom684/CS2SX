namespace CS2SX.Core;

/// <summary>
/// Zentrale Typ-Registry — einzige Quelle der Wahrheit für alle C#→C Typ-Mappings.
/// PHASE 2: Tuple-Support, params-Support, erweiterte Dictionary/List Typen.
/// </summary>
public static class TypeRegistry
{
    // ── Primitive C#→C Typ-Mappings ──────────────────────────────────────────

    private static readonly Dictionary<string, string> s_primitives = new(StringComparer.Ordinal)
    {
        ["int"] = "int",
        ["uint"] = "unsigned int",
        ["long"] = "long long",
        ["ulong"] = "unsigned long long",
        ["short"] = "short",
        ["ushort"] = "unsigned short",
        ["byte"] = "unsigned char",
        ["sbyte"] = "signed char",
        ["float"] = "float",
        ["double"] = "double",
        ["bool"] = "int",
        ["char"] = "u16",   // a UTF-16 code unit, like .NET (strings are UTF-8, see rt_str16.c)
        ["void"] = "void",
        ["string"] = "const char*",
        ["object"] = "void*",
        ["Action"] = "Action",
        ["StringBuilder"] = "StringBuilder",
        ["u8"] = "u8",
        ["u16"] = "u16",
        ["u32"] = "u32",
        ["u64"] = "u64",
        ["s8"] = "s8",
        ["s16"] = "s16",
        ["s32"] = "s32",
        ["s64"] = "s64",
        ["Result"] = "Result",
        ["Handle"] = "Handle",
        ["FsDir"] = "FsDir",
        ["FsFile"] = "FsFile",
        ["FsFileSystem"] = "FsFileSystem",
        ["FsDirectoryEntry"] = "FsDirectoryEntry",
        ["PadState"] = "PadState",
        ["HidTouchScreenState"] = "HidTouchScreenState",
        ["AccountUid"] = "AccountUid",
        ["PsmChargerType"] = "PsmChargerType",
        ["StickPos"] = "CS2SX_StickPos",
        ["TouchState"] = "CS2SX_TouchState",
        ["BatteryInfo"] = "CS2SX_BatteryInfo",
        ["TimeInfo"] = "CS2SX_TimeInfo",
        ["MotionState"] = "CS2SX_MotionState",
        ["Stopwatch"] = "CS2SX_Stopwatch",
        ["TimeSpan"] = "CS2SX_TimeSpan",
        ["DateTime"] = "CS2SX_DateTime",
        ["DayOfWeek"] = "int",
        ["Regex"] = "CS2SX_Regex",
        ["Random"] = "void*",  // opaque handle; methods dispatched by RandomHandler to CS2SX_Rand_* globals
        ["IntPtr"]  = "intptr_t",
        ["UIntPtr"] = "uintptr_t",
        ["nint"]    = "intptr_t",
        ["nuint"]   = "uintptr_t",
        // libnx enum types used as parameter/field types (not as access targets)
        ["NpadButton"] = "HidNpadButton",
        ["HidNpadButton"] = "HidNpadButton",
        ["HidTouchState"] = "HidTouchState",
        ["PadState"] = "PadState",
        ["ValueTuple"] = "void*",  // fallback for unresolved ValueTuple (without type args)
    };

    // ── SwitchForms Control-Typen ─────────────────────────────────────────────

    public static bool IsControlType(string csType) =>
        s_controlTypes.Contains(csType.Trim());

    private static readonly HashSet<string> s_controlTypes = new(StringComparer.Ordinal)
    {
        "Control", "Label", "Button", "ProgressBar", "Form", "SwitchApp",
    };

    // ── libnx Stack-Structs ───────────────────────────────────────────────────

    private static readonly HashSet<string> s_libNxStructs = new(StringComparer.Ordinal)
    {
        "FsDir", "FsFile", "FsFileSystem", "FsDirectoryEntry",
        "PadState", "HidTouchScreenState", "AccountUid", "PsmChargerType",
        "CS2SX_StickPos", "CS2SX_TouchState", "CS2SX_BatteryInfo", "CS2SX_TimeInfo", "CS2SX_MotionState",
        // libnx enum types (value types — no pointer suffix)
        "NpadButton", "HidNpadButton", "HidTouchState",
        // .NET value types with a C value representation (Writers/DateTimeModel)
        "DateTime", "TimeSpan", "DayOfWeek",
    };

    // ── Pointer-Typen ─────────────────────────────────────────────────────────

    private static readonly HashSet<string> s_nativePointerTypes = new(StringComparer.Ordinal)
    {
        "StringBuilder", "Action",
    };

    // ── printf Format-Specifier ───────────────────────────────────────────────

    private static readonly Dictionary<string, string> s_formatSpecifiers = new(StringComparer.Ordinal)
    {
        ["int"] = "%d",
        ["short"] = "%d",
        ["signed char"] = "%d",
        ["s8"] = "%d",
        ["s16"] = "%d",
        ["s32"] = "%d",
        ["unsigned int"] = "%u",
        ["unsigned short"] = "%u",
        ["unsigned char"] = "%u",
        ["u8"] = "%u",
        ["u16"] = "%u",
        ["u32"] = "%u",
        ["long long"] = "%lld",
        ["s64"] = "%ld",
        ["unsigned long long"] = "%llu",
        ["u64"] = "%lu",
        ["float"] = "%f",
        ["double"] = "%lf",
        ["bool"] = "%d",
        ["char"] = "%c",
        ["const char*"] = "%s",
        ["intptr_t"]  = "%zd",
        ["uintptr_t"] = "%zu",
    };

    // ── Property-Name Mappings ────────────────────────────────────────────────

    private static readonly Dictionary<string, string> s_propertyNames = new(StringComparer.Ordinal)
    {
        ["X"] = "base.x",
        ["Y"] = "base.y",
        ["Width"] = "base.width",
        ["Height"] = "base.height",
        ["Visible"] = "base.visible",
        ["Text"] = "text",
        ["Focused"] = "focused",
        ["OnClick"] = "OnClick",
        ["Value"] = "value",
        ["value"] = "value",
        ["WidthChars"] = "width_chars",
        ["width_chars"] = "width_chars",
    };

    // ── Control-Felder ────────────────────────────────────────────────────────

    public static readonly HashSet<string> ControlFields = new(StringComparer.Ordinal)
    {
        "x", "y", "width", "height", "visible", "focusable",
    };

    public static bool IsBuiltinControlType(string typeName) =>
        typeName is "Control" or "Label" or "Button" or "ProgressBar";

    // ── NoPrefix-Felder ───────────────────────────────────────────────────────

    public static readonly HashSet<string> NoPrefixFields = new(StringComparer.Ordinal)
    {
        "x", "y", "width", "height", "visible", "focusable",
        "focused", "OnClick", "value", "width_chars", "text",
        "kDown", "kHeld", "Form",
    };

    // ── User-defined enum registry ────────────────────────────────────────────
    private static readonly HashSet<string> s_userEnumTypes = new(StringComparer.Ordinal);
    public static void RegisterUserEnum(string name) => s_userEnumTypes.Add(name);
    public static bool IsUserDefinedEnum(string csType) => s_userEnumTypes.Contains(csType);
    public static void ClearUserEnums() => s_userEnumTypes.Clear();

    // ── Exceptions ────────────────────────────────────────────────────────────
    // System exception types are all the runtime's `Exception` struct (cs2sx_exc.h)
    // with their own CS2SX_TypeInfo (CS2SX_TI_<Name>) for `catch (T)` matching.
    // Keep in sync with CS2SX_EXCEPTION_TYPES in the runtime header.
    public static readonly IReadOnlyList<(string Name, string Base)> BuiltinExceptions = new[]
    {
        ("Exception", ""),
        ("SystemException", "Exception"),
        ("ApplicationException", "Exception"),
        ("ArgumentException", "SystemException"),
        ("ArgumentNullException", "ArgumentException"),
        ("ArgumentOutOfRangeException", "ArgumentException"),
        ("ArithmeticException", "SystemException"),
        ("DivideByZeroException", "ArithmeticException"),
        ("OverflowException", "ArithmeticException"),
        ("FormatException", "SystemException"),
        ("IndexOutOfRangeException", "SystemException"),
        ("InvalidCastException", "SystemException"),
        ("InvalidOperationException", "SystemException"),
        ("ObjectDisposedException", "InvalidOperationException"),
        ("NotSupportedException", "SystemException"),
        ("NotImplementedException", "SystemException"),
        ("NullReferenceException", "SystemException"),
        ("OutOfMemoryException", "SystemException"),
        ("TimeoutException", "SystemException"),
        ("KeyNotFoundException", "SystemException"),
        ("IOException", "SystemException"),
        ("FileNotFoundException", "IOException"),
        ("DirectoryNotFoundException", "IOException"),
        ("EndOfStreamException", "IOException"),
        ("JsonException", "Exception"),
    };

    private static readonly HashSet<string> s_builtinExceptions =
        new(BuiltinExceptions.Select(e => e.Name), StringComparer.Ordinal);

    public static bool IsBuiltinException(string name) => s_builtinExceptions.Contains(name);

    /// True for System.Exception and everything deriving from it (user classes included).
    public static bool IsExceptionType(Microsoft.CodeAnalysis.ITypeSymbol? type)
    {
        for (var t = type; t != null; t = t.BaseType)
            if (t.Name == "Exception" && t.ContainingNamespace?.ToDisplayString() == "System")
                return true;
        return false;
    }

    /// The runtime type-info symbol of an exception class: CS2SX_TI_ArgumentException.
    public static string ExceptionTypeInfo(string name) => "CS2SX_TI_" + name;

    /// C name of a user enum constant: <c>Mode.None</c> → <c>Mode_None</c>. C enumerators
    /// share one global namespace, so unprefixed members of two enums would collide.
    public static string EnumMemberCName(string enumName, string member) => enumName + "_" + member;

    /// Rewrites references to sibling members inside an enum member's value expression
    /// (<c>B = A | 2</c>, <c>C = Mode.B</c>) to their prefixed C names.
    public static string PrefixEnumValueExpr(string enumName, string valueExpr, IEnumerable<string> members)
    {
        var set = new HashSet<string>(members, StringComparer.Ordinal);
        valueExpr = System.Text.RegularExpressions.Regex.Replace(valueExpr,
            @"\b" + System.Text.RegularExpressions.Regex.Escape(enumName) + @"\.(\w+)\b",
            m => set.Contains(m.Groups[1].Value) ? EnumMemberCName(enumName, m.Groups[1].Value) : m.Value);
        return System.Text.RegularExpressions.Regex.Replace(valueExpr, @"(?<![\w.])([A-Za-z_]\w*)\b",
            m => set.Contains(m.Groups[1].Value) ? EnumMemberCName(enumName, m.Groups[1].Value) : m.Value);
    }

    // ── User-defined struct registry ──────────────────────────────────────────
    // C# structs (incl. `record struct`) are C value structs: stored inline, passed
    // by value, accessed with '.', never freed. Registered project-wide before any
    // file is transpiled so every file agrees, regardless of transpile order.
    private static readonly HashSet<string> s_userStructTypes = new(StringComparer.Ordinal);
    private static readonly HashSet<string> s_userStructsWithCtor = new(StringComparer.Ordinal);
    public static void RegisterUserStruct(string name, bool hasConstructor = false)
    {
        s_userStructTypes.Add(name);
        if (hasConstructor) s_userStructsWithCtor.Add(name);
    }
    public static bool IsUserStruct(string csType) => s_userStructTypes.Contains(csType.Trim());
    // Structs that override ToString(): "" + s, $"{s}" call S_ToString(&s).
    private static readonly HashSet<string> s_structsWithToString = new(StringComparer.Ordinal);
    public static void RegisterStructToString(string name) => s_structsWithToString.Add(name);
    public static bool StructHasToString(string csType) => s_structsWithToString.Contains(csType.Trim().TrimEnd('?'));

    // `record` classes: value equality (T_Equals) and "T { A = 1 }" (T_ToString).
    private static readonly HashSet<string> s_recordClasses = new(StringComparer.Ordinal);
    public static void RegisterRecordClass(string name) => s_recordClasses.Add(name);
    public static bool IsRecordClass(string csType) => s_recordClasses.Contains(csType.Trim().TrimEnd('?'));

    // User classes, including nested ones. A nested class is emitted under its simple
    // name, so `Outer.Inner` (in syntax-derived type strings) maps to `Inner`.
    private static HashSet<string> s_userClassNames = new(StringComparer.Ordinal);
    public static void SetUserClassNames(IEnumerable<string> names) =>
        s_userClassNames = new HashSet<string>(names, StringComparer.Ordinal);

    public static string NestedToSimple(string csType)
    {
        if (!csType.Contains('.') || csType.Contains('<') || csType.Contains('(')) return csType;
        var suffix = csType.EndsWith('?') ? "?" : "";
        var bare = csType.TrimEnd('?');
        var last = bare[(bare.LastIndexOf('.') + 1)..];
        var outer = bare[..bare.LastIndexOf('.')];
        var outerLast = outer[(outer.LastIndexOf('.') + 1)..];
        return s_userClassNames.Contains(last) && s_userClassNames.Contains(outerLast)
            ? last + suffix : csType;
    }

    // Reference-counted user class → root class of its hierarchy (Transpiler.Arc).
    private static Dictionary<string, string> s_arcRoots = new(StringComparer.Ordinal);
    public static void SetArcRoots(Dictionary<string, string> roots) => s_arcRoots = roots;
    public static string? ArcRoot(string className) =>
        s_arcRoots.TryGetValue(className.Trim(), out var r) ? r : null;
    /// True when the struct declares an explicit constructor → `new T(..)` calls T_New(..).
    public static bool UserStructHasConstructor(string csType) => s_userStructsWithCtor.Contains(csType.Trim());

    // ── Interface type registry ───────────────────────────────────────────────
    // Interfaces in C are value structs {vtable*, obj*} — NOT heap-allocated pointers.
    // NeedsPointerSuffix must return false for interface types so they're passed by value.
    private static readonly HashSet<string> s_interfaceTypes = new(StringComparer.Ordinal);
    public static void RegisterInterfaceType(string name) => s_interfaceTypes.Add(name);
    public static bool IsRegisteredInterface(string csType) => s_interfaceTypes.Contains(csType);

    // ── Enum-Mappings ─────────────────────────────────────────────────────────

    private static readonly Dictionary<string, string> s_enums = new(StringComparer.Ordinal)
    {
        ["NpadButton.A"] = "HidNpadButton_A",
        ["NpadButton.B"] = "HidNpadButton_B",
        ["NpadButton.X"] = "HidNpadButton_X",
        ["NpadButton.Y"] = "HidNpadButton_Y",
        ["NpadButton.L"] = "HidNpadButton_L",
        ["NpadButton.R"] = "HidNpadButton_R",
        ["NpadButton.ZL"] = "HidNpadButton_ZL",
        ["NpadButton.ZR"] = "HidNpadButton_ZR",
        ["NpadButton.Plus"] = "HidNpadButton_Plus",
        ["NpadButton.Minus"] = "HidNpadButton_Minus",
        ["NpadButton.Up"] = "HidNpadButton_Up",
        ["NpadButton.Down"] = "HidNpadButton_Down",
        ["NpadButton.Left"] = "HidNpadButton_Left",
        ["NpadButton.Right"] = "HidNpadButton_Right",
        ["NpadButton.StickL"] = "HidNpadButton_StickL",
        ["NpadButton.StickR"] = "HidNpadButton_StickR",
        ["NpadButton.StickLUp"] = "HidNpadButton_StickLUp",
        ["NpadButton.StickLDown"] = "HidNpadButton_StickLDown",
        ["NpadButton.StickLLeft"] = "HidNpadButton_StickLLeft",
        ["NpadButton.StickLRight"] = "HidNpadButton_StickLRight",
        ["NpadButton.StickRUp"] = "HidNpadButton_StickRUp",
        ["NpadButton.StickRDown"] = "HidNpadButton_StickRDown",
        ["NpadButton.StickRLeft"] = "HidNpadButton_StickRLeft",
        ["NpadButton.StickRRight"] = "HidNpadButton_StickRRight",
        ["true"] = "1",
        ["false"] = "0",
        ["null"] = "NULL",
        ["Color.Black"] = "COLOR_BLACK",
        ["Color.White"] = "COLOR_WHITE",
        ["Color.Red"] = "COLOR_RED",
        ["Color.Green"] = "COLOR_GREEN",
        ["Color.Blue"] = "COLOR_BLUE",
        ["Color.Yellow"] = "COLOR_YELLOW",
        ["Color.Cyan"] = "COLOR_CYAN",
        ["Color.Magenta"] = "COLOR_MAGENTA",
        ["Color.Gray"] = "COLOR_GRAY",
        ["Color.Orange"] = "COLOR_ORANGE",
        ["Color.Pink"] = "COLOR_PINK",
        ["Color.Purple"] = "COLOR_PURPLE",
        ["Color.Brown"] = "COLOR_BROWN",
        ["Color.Teal"] = "COLOR_TEAL",
        ["Color.Lime"] = "COLOR_LIME",
        ["Color.Navy"] = "COLOR_NAVY",
        ["Color.Silver"] = "COLOR_SILVER",
        ["Color.DarkGray"] = "COLOR_DGRAY",
        ["Color.LightGray"] = "COLOR_LGRAY",
        ["Color.Maroon"] = "COLOR_MAROON",
        ["Color.Olive"] = "COLOR_OLIVE",
    };

    private static readonly HashSet<string> s_disposableTypes = new(StringComparer.Ordinal)
    {
        "Texture",
        "Font",
    };

    public static bool IsDisposable(string csType) => s_disposableTypes.Contains(csType);

    // ── Öffentliche API ───────────────────────────────────────────────────────

    // decimal types are silently mapped to double (precision loss).
    // Callers that can emit a warning should check this first.
    public static bool IsDecimalType(string csType)
    {
        var t = csType.Trim().TrimEnd('?');
        return t is "decimal" or "Decimal" or "System.Decimal";
    }

    public static string MapType(string csType)
    {
        csType = NestedToSimple(csType.Trim());

        // decimal → double (precision loss — warn at call sites)
        if (IsDecimalType(csType)) return "double";

        // T? : a nullable VALUE type is a C value struct { T value; int has; };
        // on reference types `?` is only an annotation — the C type is unchanged.
        if (csType.EndsWith('?') || (csType.StartsWith("Nullable<") && csType.EndsWith(">")))
        {
            var inner = NullableInner(csType);
            if (IsNullableValueInner(inner)) return NullableCName(inner);
            csType = inner;
        }

        if (csType.EndsWith("[]"))
        {
            var elemType = csType[..^2].Trim();
            var mapped = MapType(elemType);
            // Reference types (classes): T[] → T** (array of pointers to heap objects)
            if (NeedsPointerSuffix(elemType))
                return mapped + "**";
            return mapped + "*";
        }

        // FIX: Verschachtelte List<List<T>> → List_List_T_ptr*
        if (csType.StartsWith("List<") && csType.EndsWith(">"))
        {
            var inner = csType[5..^1].Trim();
            var cInner = MapListInnerType(inner);
            return $"List_{cInner}*";
        }

        // FIX: Verschachtelte Dictionary<K, List<V>> etc.
        if (csType.StartsWith("Dictionary<") && csType.EndsWith(">"))
        {
            var inner = csType[11..^1].Trim();
            var comma = FindTopLevelComma(inner);
            if (comma >= 0)
            {
                var kType = inner[..comma].Trim();
                var vType = inner[(comma + 1)..].Trim();
                // A list value is List_X in the name (Dict_str_List_int), as the
                // dictionary functions and _generics.h name it.
                static string Part(string t) => t.StartsWith("List<", StringComparison.Ordinal) && t.EndsWith('>')
                                                && t.IndexOf('<', 5) < 0
                    ? "List_" + MapListInnerType(t[5..^1].Trim())
                    : MapListInnerType(t);
                var cKey = Part(kType);
                var cVal = Part(vType);
                return $"Dict_{cKey}_{cVal}*";
            }
        }

        if (csType.StartsWith("(") && csType.EndsWith(")") && csType.Contains(","))
        {
            // Tuple → proper C struct name (_Tuple2_str_str etc.)
            var structName = GetTupleStructName(csType);
            if (!string.IsNullOrEmpty(structName)) return structName;
            return "void*";
        }

        if (csType.StartsWith("IEnumerable<") && csType.EndsWith(">"))
        {
            var inner = csType[12..^1].Trim();
            var cInner = MapListInnerType(inner);
            return $"List_{cInner}*";
        }

        if (csType.StartsWith("IReadOnlyList<") && csType.EndsWith(">"))
        {
            var inner = csType[14..^1].Trim();
            var cInner = MapListInnerType(inner);
            return $"List_{cInner}*";
        }

        // Task / Task<T> / ValueTask / ValueTask<T> → async is simulated synchronously.
        // Task<T> maps to T (the return value); plain Task maps to void.
        if (csType == "Task" || csType == "ValueTask")
            return "void";
        if (csType.StartsWith("Task<") && csType.EndsWith(">"))
            return MapType(csType[5..^1].Trim());
        if (csType.StartsWith("ValueTask<") && csType.EndsWith(">"))
            return MapType(csType[10..^1].Trim());

        if (csType.StartsWith("Stack<") && csType.EndsWith(">"))
        {
            var inner = csType[6..^1].Trim();
            // Interface types use pointer-based stack (Stack_IFace_ptr) since interfaces are IFace*
            if (s_interfaceTypes.Contains(inner))
                return $"Stack_{inner}_ptr*";
            var cInner = inner == "string" ? "str" : MapListInnerType(inner);
            return $"Stack_{cInner}*";
        }

        if (csType.StartsWith("Queue<") && csType.EndsWith(">"))
        {
            var inner = csType[6..^1].Trim();
            var cInner = inner == "string" ? "str" : MapListInnerType(inner);
            return $"Queue_{cInner}*";
        }

        if (csType.StartsWith("HashSet<") && csType.EndsWith(">"))
        {
            var inner = csType[8..^1].Trim();
            var cInner = inner == "string" ? "str" : MapListInnerType(inner);
            return $"HashSet_{cInner}*";
        }

        // Delegate types → C function pointer typedef names
        if (csType == "Action") return "Action_t";
        if (csType.StartsWith("Action<") && csType.EndsWith(">"))
        {
            var inner = csType[7..^1].Trim();
            var args = SplitGenericArgs(inner);
            var suffix = string.Join("_", args.Select(a => MapListInnerType(a.Trim())));
            return $"Action_{suffix}_t";
        }
        if (csType.StartsWith("Func<") && csType.EndsWith(">"))
        {
            var inner = csType[5..^1].Trim();
            var args = SplitGenericArgs(inner);
            var suffix = string.Join("_", args.Select(a => MapListInnerType(a.Trim())));
            return $"Func_{suffix}_t";
        }
        if (csType == "EventHandler" || csType.StartsWith("EventHandler<"))
            return "Action_t";

        // Any other closed generic type is a user generic class/struct instantiation:
        // Box<int> → Box_int, Pair<string, float> → Pair_str_float — the same name the
        // GenericExpander emits (single source of truth: GenericInstantiation.CName).
        var lt = csType.IndexOf('<');
        if (lt > 0 && csType.EndsWith(">"))
        {
            var typeArgs = SplitGenericArgs(csType[(lt + 1)..^1]).Select(a => a.Trim()).ToList();
            return new CS2SX.Transpiler.GenericInstantiation(csType[..lt].Trim(), typeArgs).CName;
        }

        return s_primitives.TryGetValue(csType, out var c) ? c : csType;
    }

    private static List<string> SplitGenericArgs(string s)
    {
        var result = new List<string>();
        var cur = new System.Text.StringBuilder();
        int depth = 0;
        foreach (char c in s)
        {
            if (c == '<' || c == '(') { depth++; cur.Append(c); }
            else if (c == '>' || c == ')') { depth--; cur.Append(c); }
            else if (c == ',' && depth == 0) { result.Add(cur.ToString()); cur.Clear(); }
            else cur.Append(c);
        }
        if (cur.Length > 0) result.Add(cur.ToString());
        return result;
    }

    /// <summary>
    /// Mappt den inneren Typ einer generischen Collection auf einen C-Suffix.
    /// Behandelt verschachtelte Generics rekursiv.
    /// </summary>
    /// The element part of a list's C name: List_int, List_str, List_Item, List_voidptr (object).
    public static string ListElementName(string inner)
    {
        inner = inner.Trim();
        if (inner is "object" or "object?" or "Object") return "voidptr";
        if (inner == "string") return "str";
        return MapType(inner).TrimEnd('*').Trim().Replace(" ", "_");
    }

    private static string MapListInnerType(string csType)
    {
        csType = csType.Trim();

        if (csType == "string") return "str";

        // Verschachtelter generischer Typ → rekursiv auflösen
        if (csType.StartsWith("List<") && csType.EndsWith(">"))
        {
            var inner = csType[5..^1].Trim();
            // The inner list's C name (List_int): as the list functions and _generics.h name it.
            return "List_" + MapListInnerType(inner);
        }

        if (csType.StartsWith("Dictionary<") && csType.EndsWith(">"))
        {
            var inner = csType[11..^1].Trim();
            var comma = FindTopLevelComma(inner);
            if (comma >= 0)
            {
                var k = MapListInnerType(inner[..comma].Trim());
                var v = MapListInnerType(inner[(comma + 1)..].Trim());
                return $"Dict_{k}_{v}_ptr";
            }
        }

        return MapType(csType).Replace(" ", "_").Replace("*", "ptr");
    }

    /// <summary>
    /// Findet das erste Komma auf der obersten Ebene (nicht in &lt;&gt; verschachtelt).
    /// </summary>
    internal static int FindTopLevelComma(string s)
    {
        int depth = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<' || s[i] == '(') depth++;
            else if (s[i] == '>' || s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) return i;
        }
        return -1;
    }

    public static string MapEnum(string csEnum) =>
        s_enums.TryGetValue(csEnum, out var c) ? c : csEnum;

    public static string MapProperty(string prop) =>
        s_propertyNames.TryGetValue(prop, out var c) ? c : "f_" + prop;

    public static string FormatSpecifier(string cType)
    {
        if (s_formatSpecifiers.TryGetValue(cType, out var s)) return s;
        // String-like C types keep %s; everything else (enums, unknown scalars)
        // defaults to %d — safer than %s, which would dereference a non-pointer.
        if (cType != null && cType.Contains("char*")) return "%s";
        return "%d";
    }

    public static bool IsPrimitive(string csType) => s_primitives.ContainsKey(csType);
    public static bool IsLibNxStruct(string csType) => s_libNxStructs.Contains(csType);

    // List-like generic types whose single type argument is the element type.
    // Includes the enumerable interfaces LINQ operators return (e.g. OrderBy →
    // IOrderedEnumerable) so chained LINQ resolves correctly.
    private static readonly string[] s_listPrefixes =
    {
        "List<", "IEnumerable<", "IReadOnlyList<", "IList<",
        "ICollection<", "IReadOnlyCollection<", "IOrderedEnumerable<",
    };

    public static bool IsList(string csType)
    {
        csType = csType.Trim();
        if (!csType.EndsWith(">")) return false;
        foreach (var p in s_listPrefixes)
            if (csType.StartsWith(p, StringComparison.Ordinal)) return true;
        return false;
    }

    public static bool IsDictionary(string csType) =>
        csType.Trim().StartsWith("Dictionary<") && csType.Trim().EndsWith(">");

    public static (string key, string val)? GetDictionaryTypes(string csType)
    {
        if (!IsDictionary(csType)) return null;
        var inner = csType.Trim()[11..^1].Trim();
        var comma = FindTopLevelComma(inner);
        if (comma < 0) return null;
        return (inner[..comma].Trim(), inner[(comma + 1)..].Trim());
    }

    public static bool IsStringBuilder(string csType) => csType.Trim() == "StringBuilder";

    public static bool IsStack(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("Stack<") && csType.EndsWith(">");
    }

    public static bool IsQueue(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("Queue<") && csType.EndsWith(">");
    }

    public static bool IsHashSet(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("HashSet<") && csType.EndsWith(">");
    }

    public static string? GetStackInnerType(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("Stack<") && csType.EndsWith(">") ? csType[6..^1].Trim() : null;
    }

    public static string? GetQueueInnerType(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("Queue<") && csType.EndsWith(">") ? csType[6..^1].Trim() : null;
    }

    public static string? GetHashSetInnerType(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("HashSet<") && csType.EndsWith(">") ? csType[8..^1].Trim() : null;
    }

    public static bool IsNativePointerType(string csType) =>
        s_nativePointerTypes.Contains(csType) || IsList(csType) || IsStack(csType)
        || IsQueue(csType) || IsHashSet(csType);

    public static string? GetListInnerType(string csType)
    {
        csType = csType.Trim();
        if (!csType.EndsWith(">")) return null;
        foreach (var p in s_listPrefixes)
            if (csType.StartsWith(p, StringComparison.Ordinal))
                return csType[p.Length..^1].Trim();
        return null;
    }

    public static bool HasNoPrefix(string fieldName) =>
        NoPrefixFields.Contains(fieldName);

    public static bool IsValueType(string csType) =>
        IsPrimitive(csType) || IsLibNxStruct(csType) || IsUserStruct(csType)
        || IsUserDefinedEnum(csType);

    public static bool IsDelegate(string csType)
    {
        csType = csType.Trim();
        return csType == "Action" || csType == "EventHandler"
            || csType.StartsWith("Action<") || csType.StartsWith("Func<")
            || csType.StartsWith("EventHandler<");
    }

    // ── Nullable<T> ───────────────────────────────────────────────────────────
    // int? → Nullable_int (value struct, see _forward.h). Only value types: for
    // string?/Enemy? the `?` is a nullable-reference annotation and changes nothing.

    public static string NullableInner(string csType)
    {
        csType = csType.Trim();
        if (csType.EndsWith('?')) return csType[..^1].Trim();
        if (csType.StartsWith("Nullable<") && csType.EndsWith(">")) return csType[9..^1].Trim();
        return csType;
    }

    public static bool IsNullableValueInner(string inner) =>
        (IsPrimitive(inner) && inner is not ("string" or "object" or "void" or "Action" or "StringBuilder"))
        || IsUserDefinedEnum(inner) || IsUserStruct(inner) || IsLibNxStruct(inner);

    public static bool IsNullableValueType(string csType)
    {
        csType = csType.Trim();
        if (!csType.EndsWith('?') && !(csType.StartsWith("Nullable<") && csType.EndsWith(">")))
            return false;
        return IsNullableValueInner(NullableInner(csType));
    }

    public static string NullableCName(string inner) =>
        "Nullable_" + CS2SX.Transpiler.GenericInstantiation.MapToCSuffix(inner);

    /// C typedef for Nullable&lt;inner&gt;, e.g. <c>typedef struct { int value; int has; } Nullable_int;</c>
    public static string NullableTypedef(string inner)
    {
        var name = NullableCName(inner);
        return $"#ifndef CS2SX_{name}_DEFINED\n#define CS2SX_{name}_DEFINED\n"
             + $"typedef struct {name} {{ {MapType(inner)} value; int has; }} {name};\n#endif";
    }

    /// Primitive inner types that get a Nullable typedef in every project.
    public static readonly string[] NullablePrimitives =
    {
        "int", "uint", "long", "ulong", "short", "ushort", "byte", "sbyte",
        "float", "double", "bool", "char", "DateTime", "TimeSpan",
    };

    public static bool NeedsPointerSuffix(string csType)
    {
        if (csType.EndsWith('?') || csType.StartsWith("Nullable<"))
            return !IsNullableValueType(csType) && NeedsPointerSuffixCore(NullableInner(csType));
        return NeedsPointerSuffixCore(csType);
    }

    private static bool NeedsPointerSuffixCore(string csType) =>
        !IsPrimitive(csType)
        && !IsLibNxStruct(csType)
        && !IsNativePointerType(csType)
        && !IsDictionary(csType)
        && !IsStack(csType)
        && !IsQueue(csType)
        && !IsHashSet(csType)
        && !IsDelegate(csType)
        && !IsUserDefinedEnum(csType)
        && !IsUserStruct(csType)
        && !IsTuple(csType)          // tuples are value structs (_Tuple2_int_str)
        && csType != "string"
        && !csType.EndsWith("[]");

    // PHASE 2: Tuple-Erkennung
    public static bool IsTuple(string csType)
    {
        csType = csType.Trim();
        return csType.StartsWith("(") && csType.EndsWith(")") && csType.Contains(",");
    }

    /// <summary>
    /// Generiert den C-Struct-Namen für einen Tuple-Typ.
    /// (int, string) → _Tuple2_int_str
    /// </summary>
    public static string GetTupleStructName(string csType)
    {
        if (!IsTuple(csType)) return "void*";
        var inner = csType.Trim()[1..^1];
        var elements = SplitTupleArgs(inner);
        var suffix = string.Join("_", elements.Select(e =>
        {
            var clean = e.Trim();
            // Optionaler Name: "(int x, string y)" → nur Typ nehmen
            var spaceIdx = clean.LastIndexOf(' ');
            if (spaceIdx >= 0) clean = clean[..spaceIdx].Trim();
            return clean == "string" ? "str" : MapType(clean).Replace(" ", "_");
        }));
        return $"_Tuple{elements.Count}_{suffix}";
    }

    /// <summary>
    /// Generiert die C-Struct-Definition für einen Tuple-Typ.
    /// </summary>
    public static string GenerateTupleStruct(string csType)
    {
        if (!IsTuple(csType)) return "";
        var inner = csType.Trim()[1..^1];
        var elements = SplitTupleArgs(inner);
        var name = GetTupleStructName(csType);
        var fields = new[] { "item1", "item2", "item3", "item4", "item5", "item6", "item7" };

        var sb = new System.Text.StringBuilder();
        // Guarded: the same tuple type is defined in _forward.h and may appear again in
        // a header or _generics.h.
        sb.AppendLine($"#ifndef CS2SX_TUPLE_{name}_DEFINED");
        sb.AppendLine($"#define CS2SX_TUPLE_{name}_DEFINED");
        sb.AppendLine($"typedef struct {name} {{");
        for (int i = 0; i < elements.Count; i++)
        {
            var elem = elements[i].Trim();
            // Named tuple: "(int score, string name)" → only the type part counts
            var spaceIdx = elem.LastIndexOf(' ');
            var typePart = spaceIdx >= 0 ? elem[..spaceIdx].Trim() : elem;
            var cType = typePart == "string" ? "const char*" : MapType(typePart);
            var needPtr = cType != "const char*" && !cType.EndsWith("*") && NeedsPointerSuffix(typePart);
            sb.AppendLine($"    {cType}{(needPtr ? "*" : "")} {fields[i]};");
        }
        sb.AppendLine($"}} {name};");
        sb.AppendLine("#endif");
        return sb.ToString();
    }

    /// <summary>
    /// Returns the struct definition for a tuple struct by name (e.g. _Tuple2_str_str).
    /// Used by GenericExpander to emit struct typedef before the list macro.
    /// </summary>
    public static string GetTupleStructDefinition(string structName)
    {
        // Parse _TupleN_t1_t2_... back to a fake CS tuple type and generate
        if (!structName.StartsWith("_Tuple")) return "";
        try
        {
            // e.g. _Tuple2_str_str → 2 elements: str, str
            var body = structName["_Tuple".Length..];
            var countEnd = body.IndexOf('_');
            if (countEnd < 0) return "";
            if (!int.TryParse(body[..countEnd], out var count)) return "";
            var typesPart = body[(countEnd + 1)..];
            // Reconstruct fields: str→const char*, int→int etc.
            var fields = new[] { "item1", "item2", "item3", "item4" };
            // Split by _ but rejoin compound names (e.g. const_char might appear)
            // Simple: split assuming single-word type tokens
            var parts = typesPart.Split('_');
            if (parts.Length < count) return "";
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"typedef struct {structName} {{");
            for (int i = 0; i < count && i < parts.Length && i < fields.Length; i++)
            {
                var cType = parts[i] == "str" ? "const char*" : parts[i];
                sb.AppendLine($"    {cType} {fields[i]};");
            }
            sb.AppendLine($"}} {structName};");
            return sb.ToString();
        }
        catch { return ""; }
    }

    private static List<string> SplitTupleArgs(string s)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        int depth = 0;
        foreach (char c in s)
        {
            if (c == '(' || c == '<') { depth++; current.Append(c); }
            else if (c == ')' || c == '>') { depth--; current.Append(c); }
            else if (c == ',' && depth == 0) { result.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        if (current.Length > 0) result.Add(current.ToString());
        return result;
    }

    // PHASE 2: params-Array-Erkennung
    public static bool IsParamsArray(string csType) =>
        csType.EndsWith("[]");
}