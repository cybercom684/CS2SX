using System.Collections.Concurrent;

namespace CS2SX.Tests.Harness;

/// The cs2sx runs of the test cases, each done once per test run and started for all
/// cases in parallel in the background: xUnit runs the tests of one class one after
/// another, but every run is its own process, so they need not wait for each other.
///
///   Build      `cs2sx build` with GCC and .nro — compile tests, runtime tests, bundle.
///              Built with CS2SX_TEST_OUTPUT=1 (stdout also goes to the emulator's
///              debug log); that changes nothing else.
///   Transpile  `cs2sx build --transpile-only` — snapshot tests.
///   Check      `cs2sx check` — diagnostics tests.
public static class CaseBuild
{
    public sealed record Result(string Name, string ProjectDir, CliResult Cli)
    {
        public string Nro => Path.Combine(ProjectDir, Name + ".nro");
        public string ObjDir => Path.Combine(ProjectDir, "cs2sx_out", "obj");
        public string OutDir => Path.Combine(ProjectDir, "cs2sx_out");
        public bool Succeeded => Cli.ExitCode == 0 && File.Exists(Nro);
    }

    public enum Kind { Build, Transpile, Check }

    private static readonly ConcurrentDictionary<(Kind, string), Lazy<Result>> s_runs = new();
    private static readonly ConcurrentDictionary<Kind, Lazy<Task>> s_started = new();

    /// Parallel runs per kind. A full build runs GCC on all cores itself.
    private static int Parallelism(Kind k) => k == Kind.Build ? 3 : Math.Max(2, Environment.ProcessorCount / 2);

    public static Result Get(string name) => Get(Kind.Build, name);

    public static Result Get(Kind kind, string name)
    {
        StartAll(kind);
        return s_runs.GetOrAdd((kind, name),
            k => new Lazy<Result>(() => Run(k.Item1, k.Item2), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    /// Starts the runs of every case of this kind in the background (once). Builds
    /// start with the cases the runtime tests need, so the bundle can begin early.
    public static void StartAll(Kind kind)
    {
        _ = s_started.GetOrAdd(kind, k => new Lazy<Task>(() => Task.Run(() =>
        {
            var names = TestCase.All().Select(c => (string)c[0]).ToList();
            if (k == Kind.Build)
            {
                var runtime = RuntimeTests.Cases.Select(c => (string)c[0]).ToHashSet();
                names = names.OrderBy(n => runtime.Contains(n) ? 0 : 1).ToList();
            }
            else if (k == Kind.Check)
                names = DiagnosticsTests.Cases.Concat(DiagnosticsTests.ErrorCases)
                    .Select(c => (string)c[0]).Distinct().ToList();
            Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = Parallelism(k) },
                n => { _ = s_runs.GetOrAdd((k, n),
                    key => new Lazy<Result>(() => Run(key.Item1, key.Item2), LazyThreadSafetyMode.ExecutionAndPublication)).Value; });
        }), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private static Result Run(Kind kind, string name)
    {
        var tc = TestCase.Get(name);
        var flavor = kind switch { Kind.Build => "build", Kind.Transpile => "transpile", _ => "check" };
        var csproj = tc.CreateProject(flavor);
        var projectDir = Path.GetDirectoryName(csproj)!;
        var cli = kind switch
        {
            Kind.Build => Cs2sxCli.RunWithEnv(projectDir,
                new Dictionary<string, string> { ["CS2SX_TEST_OUTPUT"] = "1" }, "build", csproj),
            Kind.Transpile => Cs2sxCli.Run(projectDir, "build", csproj, "--transpile-only"),
            _ => Cs2sxCli.Run(projectDir, "check", csproj),
        };
        return new Result(name, projectDir, cli);
    }
}
