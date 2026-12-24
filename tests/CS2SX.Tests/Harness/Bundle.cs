using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace CS2SX.Tests.Harness;

/// Runs many runtime cases in ONE emulator start: Ryujinx needs ~15 s to start, the
/// cases themselves well under a second each.
///
/// Every case is built as usual (CaseBuild). Its own objects (Program.o, main.o, …) are
/// linked into one relocatable object in which only its `main` (renamed
/// cs2sx_case_N) stays global; the runtime objects (rt_*.o, identical for every case)
/// are linked once. A generated main calls the cases one after another and writes a
/// marker line before and after each; SwitchApp_Run asks g_cs2sx_bundle_hook after
/// every frame whether the case is done (all expected lines printed, or its time is up).
///
/// Weak hooks the runtime calls into program code (CS2SX_Task_Tick for async) are
/// renamed per case and reached through a trampoline that jumps to the current case's.
///
/// The bundle only speeds things up: a case that crashes the bundle is run again on its
/// own, and so is a case whose bundle output differs — its own run decides the result.
public static partial class Bundle
{
    private const string Marker = "### cs2sx-bundle ";
    private static readonly Lazy<IReadOnlyDictionary<string, List<string>>> s_results =
        new(RunAll, LazyThreadSafetyMode.ExecutionAndPublication);

    /// Per-case limit inside the bundle. A case that prints all expected lines ends
    /// earlier (most after a few frames).
    private const int CaseTimeoutMs = 20000;

    /// The bundle output of a case, or null when the bundle could not run it.
    public static List<string>? OutputOf(string name) =>
        s_results.Value.TryGetValue(name, out var lines) ? lines : null;

    public static bool Enabled => Environment.GetEnvironmentVariable("CS2SX_NO_BUNDLE") != "1";

    private sealed record Entry(string Name, CaseBuild.Result Build, int Lines);

    private static IReadOnlyDictionary<string, List<string>> RunAll()
    {
        var results = new Dictionary<string, List<string>>();
        if (!Enabled || Toolchain.Root == null || !Emulator.Available) return results;

        var names = RuntimeTests.Cases.Select(c => (string)c[0]).ToList();
        var entries = names
            .Select(n => (n, b: CaseBuild.Get(n)))
            .Where(x => x.b.Succeeded)
            .Select(x => new Entry(x.n, x.b, ExpectedLines(x.n)))
            .Where(e => e.Lines > 0)
            .ToList();
        if (entries.Count == 0) return results;

        var dir = Path.Combine(Path.GetTempPath(), "cs2sx-tests", "bundle");
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);

        var tools = new Tools(Toolchain.Root!);
        var runtimeObjs = RuntimeObjects(entries);
        var weakHooks = WeakHooks(tools, runtimeObjs);
        var libs = entries.SelectMany(e => OptionalLibs(e.Build.Cli.Output)).Distinct().ToList();

        // One relocatable object per case (built once, reused by every bundle round).
        var caseObjs = new Dictionary<string, string>();
        for (int i = 0; i < entries.Count; i++)
        {
            var obj = Path.Combine(dir, $"case{i}.o");
            if (TryPartialLink(tools, entries[i], i, weakHooks, obj)) caseObjs[entries[i].Name] = obj;
        }

        // Rounds: a case that ends the bundle (crash, uncaught exception) loses its
        // result; the next round starts after it.
        var pending = entries.Where(e => caseObjs.ContainsKey(e.Name)).ToList();
        int round = 0;
        while (pending.Count > 0)
        {
            var nro = Path.Combine(dir, $"bundle{round}.nro");
            if (!LinkBundle(tools, dir, round, pending, caseObjs, entries, weakHooks, runtimeObjs, libs, nro))
                break;
            // A case ends after its expected lines or CaseTimeoutMs; no line for longer
            // means it hangs (or crashed the bundle).
            var lines = Emulator.RunUntil(nro, l => l.StartsWith(Marker + "done", StringComparison.Ordinal),
                TimeSpan.FromMilliseconds(CaseTimeoutMs + 10000));

            File.WriteAllLines(Path.ChangeExtension(nro, ".log"), lines);
            var (sections, last) = Split(lines);
            foreach (var (name, output) in sections) results[name] = output;
            if (lines.Any(l => l.StartsWith(Marker + "done", StringComparison.Ordinal))) break;

            // Started but not finished: that case crashed the bundle — skip it.
            int idx = last == null ? 0 : pending.FindIndex(e => e.Name == last) + 1;
            if (idx <= 0 && last != null) break;
            pending = pending.Skip(idx).ToList();
            round++;
        }
        return results;
    }

    private static int ExpectedLines(string name)
    {
        var f = Path.Combine(TestCase.Get(name).SourceDir, "expect-output.txt");
        return File.Exists(f) ? File.ReadAllLines(f).Length : 0;
    }

    /// (finished sections, name of the case that began but did not end)
    private static (List<(string, List<string>)>, string?) Split(List<string> lines)
    {
        var done = new List<(string, List<string>)>();
        string? cur = null;
        List<string>? buf = null;
        foreach (var l in lines)
        {
            if (l.StartsWith(Marker + "begin ", StringComparison.Ordinal))
            {
                cur = l[(Marker.Length + 6)..].Trim();
                buf = new List<string>();
            }
            else if (l.StartsWith(Marker + "end", StringComparison.Ordinal))
            {
                if (cur != null && buf != null) done.Add((cur, buf));
                cur = null; buf = null;
            }
            else if (buf != null) buf.Add(l);
        }
        return (done, cur);
    }

    // ── Toolchain ────────────────────────────────────────────────────────────

    private sealed class Tools(string root)
    {
        private static readonly string Exe = OperatingSystem.IsWindows() ? ".exe" : "";
        public string Bin(string tool) => Path.Combine(root, "devkitA64", "bin", "aarch64-none-elf-" + tool + Exe);
        public string Elf2Nro => Path.Combine(root, "tools", "bin", "elf2nro" + Exe);
        public string LibnxInclude => Path.Combine(root, "libnx", "include");
        public string LibnxLib => Path.Combine(root, "libnx", "lib");
        public string Specs => Path.Combine(root, "libnx", "switch.specs");
        public string PortlibsLib => Path.Combine(root, "portlibs", "switch", "lib");
    }

    private const string Arch = "-march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -fPIE";

    private static (int Code, string Output) Run(string exe, string args)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        return (p.ExitCode, o.Result + e.Result);
    }

    private static string Q(string path) => "\"" + path.Replace('\\', '/') + "\"";

    private static bool IsRuntimeObject(string file)
    {
        var n = Path.GetFileName(file);
        return n.StartsWith("rt_", StringComparison.Ordinal) || n == "switchforms.o";
    }

    /// rt_*.o of every case, one per file name (they are the same for every case),
    /// plus one switchforms.o (its globals differ only in the app name).
    private static List<string> RuntimeObjects(List<Entry> entries)
    {
        var byName = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var e in entries)
            foreach (var f in Directory.GetFiles(e.Build.ObjDir, "*.o"))
                if (IsRuntimeObject(f)) byName.TryAdd(Path.GetFileName(f), f);
        return byName.Values.OrderBy(f => f, StringComparer.Ordinal).ToList();
    }

    /// Symbols the runtime references weakly (program code may define them).
    private static List<string> WeakHooks(Tools t, List<string> runtimeObjs)
    {
        var (_, output) = Run(t.Bin("nm"), string.Join(" ", runtimeObjs.Select(Q)));
        return output.Split('\n')
            .Select(l => l.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length == 2 && p[0] == "w")
            .Select(p => p[1])
            .Distinct()
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
    }

    [GeneratedRegex(@"Optional runtime libs: (.+)")]
    private static partial Regex OptionalLibsLine();

    private static IEnumerable<string> OptionalLibs(string buildOutput)
    {
        var m = OptionalLibsLine().Match(buildOutput);
        return m.Success
            ? m.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : Enumerable.Empty<string>();
    }

    private static string HookName(int i, string sym) => $"cs2sx_c{i}__{sym}";

    private static bool TryPartialLink(Tools t, Entry e, int i, List<string> hooks, string obj)
    {
        var own = Directory.GetFiles(e.Build.ObjDir, "*.o").Where(f => !IsRuntimeObject(f))
            .OrderBy(f => f, StringComparer.Ordinal).ToList();
        if (own.Count == 0) return false;
        if (Run(t.Bin("ld"), "-r " + string.Join(" ", own.Select(Q)) + " -o " + Q(obj)).Code != 0) return false;
        var args = new StringBuilder($"--redefine-sym main=cs2sx_case_{i} --keep-global-symbol=cs2sx_case_{i}");
        foreach (var h in hooks)
            args.Append($" --redefine-sym {h}={HookName(i, h)} --keep-global-symbol={HookName(i, h)}");
        return Run(t.Bin("objcopy"), args + " " + Q(obj)).Code == 0;
    }

    private static bool LinkBundle(Tools t, string dir, int round, List<Entry> cases,
        Dictionary<string, string> caseObjs, List<Entry> all, List<string> hooks,
        List<string> runtimeObjs, List<string> libs, string nro)
    {
        var src = Path.Combine(dir, $"bundle{round}.c");
        File.WriteAllText(src, MainSource(cases, all, hooks));
        var mainObj = Path.ChangeExtension(src, ".o");
        if (Run(t.Bin("gcc"), $"-c -O2 {Arch} -D__SWITCH__ -I{Q(t.LibnxInclude)} {Q(src)} -o {Q(mainObj)}").Code != 0)
            return false;

        var elf = Path.ChangeExtension(nro, ".elf");
        var link = new StringBuilder();
        link.Append(Q(mainObj));
        foreach (var c in cases) link.Append(' ').Append(Q(caseObjs[c.Name]));
        foreach (var r in runtimeObjs) link.Append(' ').Append(Q(r));
        link.Append($" -o {Q(elf)} {Arch} -specs={Q(t.Specs)}");
        if (Directory.Exists(t.PortlibsLib)) link.Append($" -L{Q(t.PortlibsLib)}");
        foreach (var l in libs) link.Append(" -l").Append(l);
        link.Append($" -L{Q(t.LibnxLib)} -ldeko3d -lnx -lm -Wl,--gc-sections");

        var rsp = Path.Combine(dir, $"bundle{round}.rsp");
        File.WriteAllText(rsp, link.ToString());
        if (Run(t.Bin("gcc"), "@" + Q(rsp)).Code != 0) return false;

        var nacp = Directory.GetFiles(Path.Combine(cases[0].Build.ProjectDir, "cs2sx_out"), "*.nacp").FirstOrDefault();
        var nacpArg = nacp != null ? $" --nacp={Q(nacp)}" : "";
        return Run(t.Elf2Nro, $"{Q(elf)} {Q(nro)}{nacpArg}").Code == 0 && File.Exists(nro);
    }

    private static string MainSource(List<Entry> cases, List<Entry> all, List<string> hooks)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// Generated by tests/CS2SX.Tests/Harness/Bundle.cs — runs several cases in one .nro.");
        sb.AppendLine("#include <switch.h>");
        sb.AppendLine("#include <stdio.h>");
        sb.AppendLine("#include <stddef.h>");
        sb.AppendLine("extern int g_cs2sx_test_lines;");
        sb.AppendLine("extern int (*g_cs2sx_bundle_hook)(void);");
        sb.AppendLine("extern int g_cs2sx_want_exit;");
        sb.AppendLine("extern unsigned int _cs2sx_rand_state;");
        sb.AppendLine("extern size_t _cs2sx_arena_pos;");
        sb.AppendLine();

        // weak hooks: a pointer per hook and an assembly trampoline (any signature)
        foreach (var h in hooks)
        {
            sb.AppendLine($"void* g_bundle_{h} = 0;");
            sb.AppendLine($"__asm__(\".text\\n.global {h}\\n.type {h}, %function\\n{h}:\\n"
                + $"  adrp x16, g_bundle_{h}\\n  ldr x16, [x16, :lo12:g_bundle_{h}]\\n"
                + $"  cbz x16, 1f\\n  br x16\\n1: ret\\n.size {h}, .-{h}\\n\");");
        }

        var hookFields = string.Concat(hooks.Select(h => $" void* {h};"));
        sb.AppendLine($"typedef struct {{ const char* name; int (*run)(int, char**); int lines;{hookFields} }} Case;");
        foreach (var c in cases)
        {
            int i = all.IndexOf(c);
            sb.AppendLine($"int cs2sx_case_{i}(int, char**);");
            foreach (var h in hooks) sb.AppendLine($"void {HookName(i, h)}(void) __attribute__((weak));");
        }
        sb.AppendLine("static const Case s_cases[] = {");
        foreach (var c in cases)
        {
            int i = all.IndexOf(c);
            var hookInits = string.Concat(hooks.Select(h => $", (void*){HookName(i, h)}"));
            sb.AppendLine($"    {{ \"{c.Name}\", cs2sx_case_{i}, {c.Lines}{hookInits} }},");
        }
        sb.AppendLine("};");
        sb.AppendLine($$"""

            static const Case* s_cur;
            static u64 s_start, s_done_at;

            static u64 ms_since(u64 t) { return armTicksToNs(armGetSystemTick() - t) / 1000000ULL; }

            // After every frame: done once all expected lines are out (plus 300 ms, so
            // extra output shows up as a difference), or when the case's time is up.
            static int bundle_hook(void)
            {
                if (g_cs2sx_test_lines >= s_cur->lines)
                {
                    if (!s_done_at) s_done_at = armGetSystemTick();
                    if (ms_since(s_done_at) >= 300) return 1;
                }
                return ms_since(s_start) >= {{CaseTimeoutMs}};
            }

            static void marker(const char* what, const char* name)
            {
                char buf[200];
                int n = snprintf(buf, sizeof buf, "{{Marker}}%s %s", what, name);
                svcOutputDebugString(buf, n);
            }

            int main(int argc, char* argv[])
            {
                g_cs2sx_bundle_hook = bundle_hook;
                for (size_t i = 0; i < sizeof s_cases / sizeof s_cases[0]; i++)
                {
                    s_cur = &s_cases[i];
                    s_start = armGetSystemTick();
                    s_done_at = 0;
                    g_cs2sx_test_lines = 0;
                    g_cs2sx_want_exit = 0;
                    _cs2sx_rand_state = 12345u;
                    _cs2sx_arena_pos = 0;
            {{string.Concat(hooks.Select(h => $"        g_bundle_{h} = s_cur->{h};\n"))}}        marker("begin", s_cur->name);
                    s_cur->run(argc, argv);
                    char took[96];
                    snprintf(took, sizeof took, "%s %llums", s_cur->name, (unsigned long long)ms_since(s_start));
                    marker("end", took);
                }
                marker("done", "");
                return 0;
            }
            """);
        return sb.ToString();
    }
}
