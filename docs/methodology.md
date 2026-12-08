# Methodology

## Test models

Synthetic types in [`src/AmRepro/Models.cs`](../src/AmRepro/Models.cs):

- `Order` → `OrderDto`: 30 scalar members, a nested object and a collection.
- `DerivedEntity` → `DerivedDto`: an inheritance map using `Include`.
- `Derived2Entity` → `Derived2Dto`: an inheritance map using `IncludeBase`.

## What is measured

- **Plan size:** `MapperConfiguration.BuildExecutionPlan(source, destination)` returns the execution plan as an
  expression tree. An `ExpressionVisitor` counts its nodes, `try` blocks, and `catch` handlers that have a `Filter`.
- **JIT cost:** `System.Runtime.JitInfo` counters (compiled methods, IL bytes, JIT time) are read before and after the
  measured call, for example the first `mapper.Map<OrderDto>(order)`. They count all JIT work in the process during that
  call, not only the generated plan. JIT time includes background compilation on other threads, so it can exceed the
  wall time of the call.
- **Paths without an execution plan:** for each test map, `Map` after its first call, timed as 20 batches of 20,000
  calls (the median batch and the fastest batch, which is the least disturbed by other load), and `ProjectTo` on a
  one-item in-memory list (`new List<T> { item }.AsQueryable().ProjectTo<TDto>(config).Single()`): the first call, then
  the average of 300 calls. The projection expression is counted like a plan. A full garbage collection runs before
  each first `ProjectTo`, so a collection caused by earlier allocations does not land inside it; `gcPauseMs` shows any
  collection that did.
- **Isolation:** every sample is a fresh process, and the variants run alternately, one process at a time. In `cold`
  mode an unrelated map is built and run first, so the one-time start-up cost of AutoMapper and `System.Linq.Expressions`
  is not counted. An unrelated projection does the same for `ProjectTo` (`cold nowarm` skips both).
- **Summary:** each cell is `median [min-max]` over the processes. For an even number of samples, the lower of the two
  middle values is shown.

## Run modes

The console app takes a mode as its first argument (`cold` if omitted). Run it with `help` to see the usage.

```powershell
.\run.ps1                                         # cold (default): config build, first Map, plan stats, steady state and ProjectTo per type pair
.\run.ps1 -Mode compile -Runs 6 -Extra "150"      # plan.Compile() + JIT, repeated 150 times in one process
.\run.ps1 -Mode multi   -Runs 4 -Extra "128 1"    # 128 x (new config + first Maps), 1 thread
.\run.ps1 -Mode multi   -Runs 4 -Extra "128 16"   # same, 16 threads
.\run.ps1 -Mode scale   -Runs 3 -Extra "30"       # types emitted at runtime with 30 members
```

`./run.sh <mode> <runs> [args...]` takes the same modes, for example `./run.sh multi 4 128 16`. To run a single
process by hand, use `dotnet out/16.3.0/AmRepro.dll cold`. The last line of its output is JSON.

## Choosing the AutoMapper build

`-p:AmVersion=16.2.0` selects the NuGet version ([`Directory.Packages.props`](../Directory.Packages.props)); `run.ps1`
builds `out/16.2.0` and `out/16.3.0`. [`scripts/build-patched.ps1`](../scripts/build-patched.ps1) builds `out/src`
against AutoMapper v16.3.0 source with [`patches/bisect-toggles.patch`](../patches/bisect-toggles.patch) applied. The
patch adds three environment switches and changes nothing while they are unset:

- `AM_NOFILTER=1`: emit the 16.2.0-style `catch` without the filter. This removes the stack-overflow protection; it
  is there to measure the filter's cost, not as a fix.
- `AM_DEFERRED=1`: use AutoMapper's own path for runtimes that cannot compile exception filters (.NET Framework). It
  keeps the protection without filters: each `catch` stores the exception, and it is thrown after the `catch` returns.
- `AM_NOSTACK=1`: skip `RuntimeHelpers.EnsureSufficientExecutionStack()` in `Mapper.MapCore`.

`run.ps1 -Variants` takes `label:outDir:ENV=1;ENV=1` entries, for example `"16.3.0-nofilter:src:AM_NOFILTER=1"`.

## Environment

.NET SDK 10.0.404, `net10.0`, Release, Windows, AMD Ryzen AI 7 350 (16 logical CPUs), workstation GC. Not measured on
Linux, arm64, other .NET versions or .NET Framework. `TieredPGO=false` keeps profile-guided recompilation from adding
JIT work at random points; the compiled plans are dynamic methods, which are not tiered either way.
`InvariantGlobalization=true` avoids loading ICU. The machine was a desktop in use, not an idle benchmark machine:
single samples varied up to 2x between runs, which is why each result is the median over fresh processes.

Each `MapperConfiguration` in 16.3.0 also starts license validation; it does so in both versions measured, so it is
part of the `cfgBuild` and `multi` numbers on both sides.
