# AutoMapper 16.3.0 cold-start regression: every member's `catch` now has an exception filter

A reproduction of a cold-start performance regression from AutoMapper **16.2.0** to **16.3.0**: the **first** `Map` of
each type pair got slower. Once a map has run, it is as fast as before.

**TL;DR:** 16.3.0 adds an exception filter to the `try/catch` that AutoMapper puts around every mapped member. For a
30-member type, the first `Map` makes the JIT compile **41 % more IL**, and compiling the map takes about 1.5 times as
long: a few milliseconds more per map on this machine, paid once. Removing only that filter from a 16.3.0 source build
brings the IL, plan-size and filter counts back to the 16.2.0 values exactly. Mapping after the first call, building the
configuration, and `ProjectTo` did not change.

**The question for AutoMapper:** the filter protects against stack overflow, and it is emitted on every member,
including plain property copies. Is there a cheaper way to keep that protection? AutoMapper's existing path for
runtimes without exception filters keeps it too, but makes the first `Map` slower still (below). If the cost is
accepted, this repo documents its size.

## When this matters

AutoMapper compiles a type map into a delegate the first time that type pair is mapped (or when `CompileMappings()` is
called), then reuses it for the life of the `MapperConfiguration`. The regression is in that one-time compile, so it is
paid **once per type pair per `MapperConfiguration`**, and grows with the number of mapped members.

**Affected**, wherever first-map cost is paid all at once or on a latency-sensitive path:

- Application start-up and the first requests after it, especially with many maps. The application where this was
  found has about 700 mapping profiles.
- Serverless and container cold starts, and new instances when scaling out.
- Start-up code that calls `CompileMappings()` to precompile every map.

**Not affected:** a warmed-up, long-running process; repeated `Map` calls for a type pair that has already been
mapped; `ProjectTo` (see [What 16.3.0 did not change](#4-what-1630-did-not-change)).

## Evidence

All numbers are from one set of runs on one machine ([`results/run-5/`](results/run-5/)): every sample is a fresh
process, the variants alternate one process at a time, and each cell is the median.

### 1. Removing only the filter undoes the regression

First `Map<OrderDto>(order)` in a fresh process, 15 processes per column
([raw output](results/run-5/cold.txt)):

| | 16.2.0 | 16.3.0 | 16.3.0 built from source | same, filter removed | same, AutoMapper's no-filter path |
|---|--:|--:|--:|--:|--:|
| IL bytes compiled by the JIT | 4,721 | **6,659** (+41 %) | 6,659 | 4,721 | 7,020 |
| Expression nodes in the execution plan | 1,168 | **1,339** (+15 %) | 1,339 | 1,168 | 2,308 |
| `catch` blocks with a filter | 0 | **57** | 57 | 0 | 0 |
| Wall time, median ms [min-max] | 8.3 [6.2-19] | **13.1** [8.8-35] | 12.2 [7.6-32] | 10.7 [6.8-25] | 31.6 [21-62] |

The counts were identical in every process; the times depend on machine load. The source-build column is a control:
its counts match the NuGet package exactly, so the "filter removed" column differs from 16.3.0 only by the removed
filter. That column removes the stack-overflow protection and is there to measure the filter's cost, not as a fix.
The last column is AutoMapper's own fallback for runtimes that cannot compile exception filters (.NET Framework). It
keeps the protection by storing the exception in each `catch` and throwing it after the `catch` returns.

### 2. The execution plans differ by one repeated change

Across all three test maps, every difference between the two versions' plans is this change, repeated at each `catch`
([`plans/`](plans/)):

```diff
- .Catch (System.Exception $ex) {
+ .Catch (System.Exception $ex) .If (!($ex .Is System.InsufficientExecutionStackException)) {
```

With that filter replaced in the 16.3.0 dump, the plans are identical ([`scripts/diff-plans.ps1`](scripts/diff-plans.ps1)).

### 3. Where it costs time

Medians ([raw output](results/run-5/)):

| | 16.2.0 | 16.3.0 | 16.3.0, filter removed | AutoMapper's no-filter path |
|---|--:|--:|--:|--:|
| Compile the `Order` plan (`plan.Compile()` + JIT), ms | 11.9 | 17.5 (+47 %) | 12.2 | 47.3 |
| Compile the `Include` test map's plan, ms | 9.6 | 12.0 (+25 %) | 10.2 | 37.1 |
| New `MapperConfiguration` + 3 first `Map`s, 1 thread, CPU ms per configuration | 38.0 | 44.6 (+17 %) | 38.3 | 108.5 |
| Same, 16 threads in parallel, CPU ms per configuration | 35.3 | 50.7 (+44 %) | 41.0 | 133.3 |

The size of the effect varies between runs. Across the earlier runs in [`results/`](results/README.md), the `Order`
plan compile ranged from +7 % to +52 % and the first `Map` from 1.15 to 1.7 times as long; the IL and node counts were
the same every time.

### 4. What 16.3.0 did not change

The same test maps through the paths that do not compile an execution plan. Values are for `Order` / the `Include` test
map / the `IncludeBase` test map, medians over 15 processes ([raw output](results/run-5/cold.txt)):

| | 16.2.0 | 16.3.0 | 16.3.0, filter removed |
|---|--:|--:|--:|
| Expression nodes in the `ProjectTo` projection | 158 / 129 / 129 | 158 / 129 / 129 | 158 / 129 / 129 |
| `try` blocks in the projection | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| In-memory `ProjectTo`, ms per call | 2.3 / 2.3 / 2.0 | 2.8 / 2.4 / 1.7 | 3.1 / 2.4 / 1.9 |
| `Map` after the first call, ns (fastest of 20 batches) | 433 / 214 / 135 | 412 / 225 / 131 | 439 / 244 / 150 |
| Building the `MapperConfiguration`: IL bytes, ms | 5,173, 12.5 | 5,228, 14.4 | 5,228, 15.8 |

The projections have no `catch` blocks, so the filter never appears in them, and their printed form has the same length
in both versions. The timing differences are within the spread between processes; the filter-removed column, which
should match 16.2.0, varies as much. Small effects cannot be ruled out.

`ProjectTo` is built for query providers such as Entity Framework, which translate the projection to SQL and cache the
result. An in-memory `AsQueryable()` (`EnumerableQuery`) instead compiles the whole query every time it is enumerated,
so `new[] { order }.AsQueryable().ProjectTo<OrderDto>(config).Single()` costs about 2 ms per call in both versions,
against under 1 µs for `Map` after its first call.

## Why 16.3.0 added the filter

16.3.0 is a [security release](https://github.com/LuckyPennySoftware/AutoMapper/releases/tag/v16.3.0): deeply nested
input could exhaust the stack. `Mapper.MapCore` now calls `RuntimeHelpers.EnsureSufficientExecutionStack()`, and
`ExpressionBuilder.TryWrapException` adds the filter so the resulting `InsufficientExecutionStackException` is not
wrapped in an `AutoMapperMappingException`. The stack check itself made no measurable difference here
([run-1](results/run-1/)).

The guard's exception has to pass every `catch` between `MapCore` and the caller without being rethrown, because a
rethrow starts a new exception dispatch on a stack that is already nearly exhausted (see the comment in
`ExpressionBuilder`). A filter is what lets it pass, and a single `catch` without it on that path would wrap and
rethrow at every level above it.

## Reproduce

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). `run.sh` also needs `python3`.

```powershell
.\run.ps1     # Windows
```

```bash
./run.sh      # Linux / macOS
```

This builds one console app against each version, runs 7 fresh processes per version and prints a table (about two
minutes). Compare `coldMap.Order.jitIL`, `Order.planNodes` and `Order.planFilters` with the tables above. The
`steady.*`, `coldProjectTo.*` and `projectTo.*` rows are the measurements that did not change.

To build the source variants yourself (Windows PowerShell, needs `git` and network access):

```powershell
.\scripts\build-patched.ps1   # clone v16.3.0 into src-checkout\, apply patches\bisect-toggles.patch, build
.\run.ps1 -Runs 15 -Variants "16.2.0:16.2.0:","16.3.0:16.3.0:","16.3.0-src:src:","16.3.0-nofilter:src:AM_NOFILTER=1","16.3.0-deferred:src:AM_DEFERRED=1"
```

## Caveats

- The models are synthetic (see [`Models.cs`](src/AmRepro/Models.cs)): flat types with many scalar members, where
  this cost is largest per map. In a real application's mapping tests, every type pair compared had a slower first
  `Map` on 16.3.0; its total start-up impact has not been measured.
- Measured only with .NET 10 on Windows x64, on a desktop in use rather than an idle benchmark machine. Other runtimes
  may JIT different amounts, but the plan diff does not depend on the runtime.
- I have not looked into why JIT time grows more than IL size for methods with many filtered `catch` blocks.

## More

- [How it's measured, run modes and test models](docs/methodology.md)
- [All raw results and how each was produced](results/README.md)
- [Code style for changes to this repo](CONTRIBUTING.md)

MIT licensed ([LICENSE](LICENSE)). The patch in `patches/` modifies AutoMapper, which has its own license.