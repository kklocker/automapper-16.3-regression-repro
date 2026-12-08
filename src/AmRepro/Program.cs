using System.Collections;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AutoMapper;
using AutoMapper.Internal;
using AutoMapper.QueryableExtensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AmRepro;

public static class Program
{
    private const string Usage = """
        Measures what AutoMapper's compiled execution plans cost. One mode per process; the last stdout line is JSON.

        usage: AmRepro [mode] [args]
          cold [nowarm]               config build, first Map, plan stats, steady-state Map and in-memory ProjectTo per type pair (default)
          compile <reps>              plan.Compile() + JIT, repeated in-process
          multi <configs> <threads>   new MapperConfiguration + first Maps, per config
          scale <members>             emitted types with N members
          plan <file>                 dump plan DebugViews to <file>
        """;

    private static readonly Dictionary<string, object> s_results = [];

    public static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "cold";
        int requiredArgs = mode switch
        {
            "cold" => 0,
            "compile" or "scale" or "plan" => 1,
            "multi" => 2,
            _ => -1,
        };
        int modeArgs = Math.Max(args.Length - 1, 0);
        if (requiredArgs < 0 || modeArgs < requiredArgs)
        {
            Console.Error.WriteLine(Usage);
            return 1;
        }

        s_results["amVersion"] = typeof(MapperConfiguration).Assembly.GetName().Version.ToString();
        s_results["amInformational"] = typeof(MapperConfiguration).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _ = Jit.Now(); // JIT the counters' own code before anything is measured
        switch (mode)
        {
            case "cold":
                Cold(args.Length > 1 && args[1] == "nowarm");
                break;
            case "plan":
                Plan(args[1]);
                break;
            case "multi":
                Multi(int.Parse(args[1]), int.Parse(args[2]));
                break;
            case "compile":
                CompilePlans(int.Parse(args[1]));
                break;
            case "scale":
                Scale(int.Parse(args[1]));
                break;
            default:
                throw new UnreachableException(mode);
        }

        Console.WriteLine(JsonSerializer.Serialize(s_results));
        return 0;
    }

    // ---------- config ----------
    public static MapperConfiguration Cfg(Action<IMapperConfigurationExpression> a) => new(a, NullLoggerFactory.Instance);

    public static MapperConfiguration NewConfig() => Cfg(cfg =>
    {
        _ = cfg.CreateMap<Address, AddressDto>();
        _ = cfg.CreateMap<Child, ChildDto>();
        _ = cfg.CreateMap<Order, OrderDto>();
        _ = cfg.CreateMap<BaseEntity, BaseDto>().Include<DerivedEntity, DerivedDto>();
        _ = cfg.CreateMap<DerivedEntity, DerivedDto>();
        _ = cfg.CreateMap<Derived2Entity, Derived2Dto>().IncludeBase<BaseEntity, BaseDto>();
    });

    // ---------- JIT helper ----------
    private readonly record struct Jit(long Methods, long IlBytes, double Ms, double GcPauseMs)
    {
        public static Jit Now() => new(JitInfo.GetCompiledMethodCount(), JitInfo.GetCompiledILBytes(), JitInfo.GetCompilationTime().TotalMilliseconds, GC.GetTotalPauseDuration().TotalMilliseconds);
        public static Jit operator -(Jit a, Jit b) => new(a.Methods - b.Methods, a.IlBytes - b.IlBytes, a.Ms - b.Ms, a.GcPauseMs - b.GcPauseMs);
    }

    private static (double ms, Jit jit) Measure(Action a)
    {
        var j0 = Jit.Now();
        var sw = Stopwatch.StartNew();
        a();
        sw.Stop();
        return (sw.Elapsed.TotalMilliseconds, Jit.Now() - j0);
    }

    private static void Put(string key, (double ms, Jit jit) m)
    {
        s_results[key + ".ms"] = Math.Round(m.ms, 2);
        s_results[key + ".jitMethods"] = m.jit.Methods;
        s_results[key + ".jitIL"] = m.jit.IlBytes;
        s_results[key + ".jitMs"] = Math.Round(m.jit.Ms, 2);
        s_results[key + ".gcPauseMs"] = Math.Round(m.jit.GcPauseMs, 2);
    }

    // ---------- plan stats ----------
    private sealed class Counter : ExpressionVisitor
    {
        public int Nodes;
        public int Try;
        public int Filters;
        public int Catches;
        public int Lambdas;

        public override Expression Visit(Expression node)
        {
            if (node != null)
            {
                Nodes++;
            }

            return base.Visit(node);
        }

        protected override Expression VisitTry(TryExpression node)
        {
            Try++;
            Catches += node.Handlers.Count;
            Filters += node.Handlers.Count(h => h.Filter != null);
            return base.VisitTry(node);
        }

        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            Lambdas++;
            return base.VisitLambda(node);
        }
    }

    public static string DebugText(Expression e) => (string)typeof(Expression).GetProperty("DebugView", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(e);

    private static Expression PlanOf(MapperConfiguration cfg, Type s, Type d) => cfg.BuildExecutionPlan(s, d);

    private static void PlanStats(string key, MapperConfiguration cfg, Type s, Type d)
    {
        Expression plan = PlanOf(cfg, s, d);
        var c = new Counter();
        _ = c.Visit(plan);
        s_results[key + ".planNodes"] = c.Nodes;
        s_results[key + ".planTry"] = c.Try;
        s_results[key + ".planFilters"] = c.Filters;
        s_results[key + ".planTextLen"] = DebugText(plan).Length;
    }

    // ---------- modes ----------
    private static void Cold(bool noWarm)
    {
        if (!noWarm)
        {
            // pay AutoMapper/System.Linq.Expressions one-time start-up outside the measurement, on an unrelated config
            MapperConfiguration w = Cfg(c => c.CreateMap<Child, ChildDto>());
            _ = w.CreateMapper().Map<ChildDto>(new Child { I1 = 1 });
        }

        MapperConfiguration cfg = null;
        Put("cfgBuild", Measure(() => cfg = NewConfig()));
        IMapper mapper = cfg.CreateMapper();
        Order order = Data.MakeOrder();
        DerivedEntity derived = Data.MakeDerived();
        Derived2Entity derived2 = Data.MakeDerived2();
        Put("coldMap.Order", Measure(() => mapper.Map<OrderDto>(order)));
        Put("coldMap.Derived(Include)", Measure(() => mapper.Map<DerivedDto>(derived)));
        Put("coldMap.Derived2(IncludeBase)", Measure(() => mapper.Map<Derived2Dto>(derived2)));
        PlanStats("Order", cfg, typeof(Order), typeof(OrderDto));
        PlanStats("Derived", cfg, typeof(DerivedEntity), typeof(DerivedDto));
        PlanStats("Derived2", cfg, typeof(Derived2Entity), typeof(Derived2Dto));

        Steady<OrderDto>("Order", mapper, order);
        Steady<DerivedDto>("Derived", mapper, derived);
        Steady<Derived2Dto>("Derived2", mapper, derived2);
        if (!noWarm)
        {
            // pay ProjectTo/EnumerableQuery one-time start-up outside the measurement, on an unrelated config
            MapperConfiguration w = Cfg(c => c.CreateProjection<Child, ChildDto>());
            _ = new List<Child> { new() }.AsQueryable().ProjectTo<ChildDto>(w).Single();
        }

        ProjectToInMemory<Order, OrderDto>("Order", cfg, order);
        ProjectToInMemory<DerivedEntity, DerivedDto>("Derived", cfg, derived);
        ProjectToInMemory<Derived2Entity, Derived2Dto>("Derived2", cfg, derived2);

        // per-call config.Internal() and CompileMappings() on an already-compiled config
        var sw = Stopwatch.StartNew();
        object o = null;
        for (int i = 0; i < 1_000_000; i++)
        {
            o = cfg.Internal();
        }

        s_results["internal.nsPerCall"] = Math.Round(sw.Elapsed.TotalMilliseconds * 1e6 / 1_000_000, 1);
        sw.Restart();
        for (int i = 0; i < 100; i++)
        {
            cfg.Internal().CompileMappings();
        }

        s_results["compileMappingsAgain.msPerCall"] = Math.Round(sw.Elapsed.TotalMilliseconds / 100, 3);
        GC.KeepAlive(o);
    }

    // Map after the plan has been compiled: per-op time of the median and the fastest of 20 batches, since the fastest
    // batch is the least disturbed by other load on the machine
    private static void Steady<TDest>(string key, IMapper mapper, object source)
    {
        const int Batches = 20, N = 20_000;
        for (int i = 0; i < N; i++)
        {
            _ = mapper.Map<TDest>(source);
        }

        double[] nsPerOp = new double[Batches];
        var sw = new Stopwatch();
        for (int b = 0; b < Batches; b++)
        {
            sw.Restart();
            for (int i = 0; i < N; i++)
            {
                _ = mapper.Map<TDest>(source);
            }

            nsPerOp[b] = sw.Elapsed.TotalMilliseconds * 1e6 / N;
        }

        Array.Sort(nsPerOp);
        s_results["steady." + key + ".nsPerOp"] = Math.Round(nsPerOp[(Batches - 1) / 2]);
        s_results["steady." + key + ".nsPerOpFastest"] = Math.Round(nsPerOp[0]);
    }

    // ProjectTo over a one-item in-memory list: EnumerableQuery compiles the whole query on every enumeration
    private static void ProjectToInMemory<TSource, TDest>(string key, MapperConfiguration cfg, TSource source)
    {
        var list = new List<TSource> { source };
        // start with an empty gen0, so a collection due to earlier allocations does not land in this measurement
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Put("coldProjectTo." + key, Measure(() => list.AsQueryable().ProjectTo<TDest>(cfg).Single()));

        Expression projection = list.AsQueryable().ProjectTo<TDest>(cfg).Expression;
        var c = new Counter();
        _ = c.Visit(projection);
        s_results["projectTo." + key + ".nodes"] = c.Nodes;
        s_results["projectTo." + key + ".try"] = c.Try;
        s_results["projectTo." + key + ".filters"] = c.Filters;
        s_results["projectTo." + key + ".textLen"] = DebugText(projection).Length;

        const int P = 300;
        var j0 = Jit.Now();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < P; i++)
        {
            _ = list.AsQueryable().ProjectTo<TDest>(cfg).Single();
        }

        sw.Stop();
        Jit j = Jit.Now() - j0;
        s_results["projectTo." + key + ".msPerCall"] = Math.Round(sw.Elapsed.TotalMilliseconds / P, 3);
        s_results["projectTo." + key + ".jitMethodsPerCall"] = Math.Round((double)j.Methods / P, 2);
        s_results["projectTo." + key + ".jitILPerCall"] = j.IlBytes / P;
        s_results["projectTo." + key + ".jitMsPerCall"] = Math.Round(j.Ms / P, 3);
    }

    private static void Plan(string file)
    {
        MapperConfiguration cfg = NewConfig();
        // LF on every OS so regenerated dumps match the committed ones byte for byte
        using var w = new StreamWriter(file) { NewLine = "\n" };
        foreach ((Type s, Type d) in new[] { (typeof(Order), typeof(OrderDto)), (typeof(DerivedEntity), typeof(DerivedDto)), (typeof(Derived2Entity), typeof(Derived2Dto)) })
        {
            Expression plan = PlanOf(cfg, s, d);
            var c = new Counter();
            _ = c.Visit(plan);
            w.WriteLine($"##### {s.Name}->{d.Name} nodes={c.Nodes} try={c.Try} catches={c.Catches} filters={c.Filters}");
            w.WriteLine(DebugText(plan).ReplaceLineEndings("\n"));
        }
    }

    // repeated new MapperConfiguration + first Map, optionally on many threads
    private static void Multi(int iterations, int threads)
    {
        // warm unrelated
        _ = Cfg(c => c.CreateMap<Child, ChildDto>()).CreateMapper().Map<ChildDto>(new Child());
        var proc = Process.GetCurrentProcess();
        TimeSpan cpu0 = proc.TotalProcessorTime;
        var j0 = Jit.Now();
        var sw = Stopwatch.StartNew();
        static void One()
        {
            MapperConfiguration cfg = NewConfig();
            IMapper m = cfg.CreateMapper();
            _ = m.Map<OrderDto>(Data.MakeOrder());
            _ = m.Map<DerivedDto>(Data.MakeDerived());
            _ = m.Map<Derived2Dto>(Data.MakeDerived2());
        }

        if (threads <= 1)
        {
            for (int i = 0; i < iterations; i++)
            {
                One();
            }
        }
        else
        {
            int per = iterations / threads;
            var ts = Enumerable.Range(0, threads).Select(_ => new Thread(() =>
            {
                for (int i = 0; i < per; i++)
                {
                    One();
                }
            })).ToList();
            ts.ForEach(t => t.Start());
            ts.ForEach(t => t.Join());
            iterations = per * threads;
        }

        sw.Stop();
        Jit j = Jit.Now() - j0;
        proc.Refresh();
        s_results["multi.iterations"] = iterations;
        s_results["multi.threads"] = threads;
        s_results["multi.wallMsPerConfig"] = Math.Round(sw.Elapsed.TotalMilliseconds / iterations, 2);
        s_results["multi.cpuMsPerConfig"] = Math.Round((proc.TotalProcessorTime - cpu0).TotalMilliseconds / iterations, 2);
        s_results["multi.jitMsPerConfig"] = Math.Round(j.Ms / iterations, 2);
        s_results["multi.jitMethodsPerConfig"] = Math.Round((double)j.Methods / iterations, 1);
    }

    // Isolates plan compile (LambdaCompiler) + JIT of the resulting DynamicMethod, repeated in-process
    private static void CompilePlans(int reps)
    {
        MapperConfiguration cfg = NewConfig();
        foreach ((string name, Type s, Type d) in new[] { ("Order", typeof(Order), typeof(OrderDto)), ("Derived", typeof(DerivedEntity), typeof(DerivedDto)) })
        {
            var plan = (LambdaExpression)PlanOf(cfg, s, d);
            for (int i = 0; i < 5; i++)
            {
                RuntimeHelpers.PrepareDelegate(plan.Compile());
            }

            double compileMs = 0, jitMs = 0;
            long il = 0, methods = 0;
            var sw = new Stopwatch();
            for (int i = 0; i < reps; i++)
            {
                var j0 = Jit.Now();
                sw.Restart();
                Delegate del = plan.Compile();
                RuntimeHelpers.PrepareDelegate(del);
                sw.Stop();
                Jit j = Jit.Now() - j0;
                compileMs += sw.Elapsed.TotalMilliseconds;
                jitMs += j.Ms;
                il += j.IlBytes;
                methods += j.Methods;
            }

            s_results["compile." + name + ".msPerRep"] = Math.Round(compileMs / reps, 3);
            s_results["compile." + name + ".jitMsPerRep"] = Math.Round(jitMs / reps, 3);
            s_results["compile." + name + ".jitILPerRep"] = il / reps;
            s_results["compile." + name + ".jitMethodsPerRep"] = Math.Round((double)methods / reps, 2);
        }
    }

    // synthetic types with N members (emitted) to test scaling with member count
    private static void Scale(int n)
    {
        var asm = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Emitted"), AssemblyBuilderAccess.Run);
        ModuleBuilder mod = asm.DefineDynamicModule("Emitted");
        Type[] srcT = [typeof(int), typeof(string), typeof(decimal), typeof(DateTime), typeof(int?)];
        Type[] dstT = [typeof(int), typeof(string), typeof(decimal), typeof(DateTime), typeof(int)];
        Type Make(string name, Type[] types, int count, (string, Type)[] extra)
        {
            TypeBuilder tb = mod.DefineType(name, TypeAttributes.Public | TypeAttributes.Class);
            _ = tb.DefineDefaultConstructor(MethodAttributes.Public);
            void Prop(string pn, Type pt)
            {
                FieldBuilder f = tb.DefineField("_" + pn, pt, FieldAttributes.Private);
                PropertyBuilder p = tb.DefineProperty(pn, PropertyAttributes.None, pt, null);
                MethodBuilder g = tb.DefineMethod("get_" + pn, MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig, pt, Type.EmptyTypes);
                ILGenerator gi = g.GetILGenerator();
                gi.Emit(OpCodes.Ldarg_0);
                gi.Emit(OpCodes.Ldfld, f);
                gi.Emit(OpCodes.Ret);
                MethodBuilder s = tb.DefineMethod("set_" + pn, MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig, null, [pt]);
                ILGenerator si = s.GetILGenerator();
                si.Emit(OpCodes.Ldarg_0);
                si.Emit(OpCodes.Ldarg_1);
                si.Emit(OpCodes.Stfld, f);
                si.Emit(OpCodes.Ret);
                p.SetGetMethod(g);
                p.SetSetMethod(s);
            }

            for (int i = 0; i < count; i++)
            {
                Prop("P" + i, types[i % types.Length]);
            }

            foreach ((string pn, Type pt) in extra)
            {
                Prop(pn, pt);
            }

            return tb.CreateType();
        }

        Type nSrc = Make("NSrc", srcT, n, []);
        Type nDst = Make("NDst", dstT, n, []);
        Type cSrc = Make("CSrc", srcT, n, []);
        Type cDst = Make("CDst", dstT, n, []);
        Type lSrc = typeof(List<>).MakeGenericType(cSrc);
        Type lDst = typeof(List<>).MakeGenericType(cDst);
        Type src = Make("Src", srcT, n, [("Nested", nSrc), ("Kids", lSrc)]);
        Type dst = Make("Dst", dstT, n, [("Nested", nDst), ("Kids", lDst)]);
        s_results["scale.members"] = n;

        _ = Cfg(c => c.CreateMap<Child, ChildDto>()).CreateMapper().Map<ChildDto>(new Child());
        MapperConfiguration cfg = null;
        Put("cfgBuild", Measure(() => cfg = Cfg(c =>
        {
            _ = c.CreateMap(nSrc, nDst);
            _ = c.CreateMap(cSrc, cDst);
            _ = c.CreateMap(src, dst);
        })));
        object s = Activator.CreateInstance(src);
        object kid = Activator.CreateInstance(cSrc);
        src.GetProperty("Nested").SetValue(s, Activator.CreateInstance(nSrc));
        var l = (IList)Activator.CreateInstance(lSrc);
        _ = l.Add(kid);
        _ = l.Add(Activator.CreateInstance(cSrc));
        src.GetProperty("Kids").SetValue(s, l);
        IMapper mapper = cfg.CreateMapper();
        Put("coldMap", Measure(() => mapper.Map(s, src, dst)));
        PlanStats("plan", cfg, src, dst);
        var plan = (LambdaExpression)PlanOf(cfg, src, dst);
        for (int i = 0; i < 3; i++)
        {
            RuntimeHelpers.PrepareDelegate(plan.Compile());
        }

        const int Reps = 15;
        double ms = 0, jms = 0;
        long il = 0;
        for (int i = 0; i < Reps; i++)
        {
            var j0 = Jit.Now();
            var sw = Stopwatch.StartNew();
            RuntimeHelpers.PrepareDelegate(plan.Compile());
            ms += sw.Elapsed.TotalMilliseconds;
            Jit j = Jit.Now() - j0;
            jms += j.Ms;
            il += j.IlBytes;
        }

        s_results["recompile.msPerRep"] = Math.Round(ms / Reps, 2);
        s_results["recompile.jitMsPerRep"] = Math.Round(jms / Reps, 2);
        s_results["recompile.jitILPerRep"] = il / Reps;
    }
}
