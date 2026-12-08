# Raw results

Output of `run.ps1`, as printed. Each cell is `median [min-max]` over fresh processes, with the variants alternating
one process at a time. For an even number of samples, the median shown is the lower of the two middle values.

| Folder | What |
|---|---|
| [`run-5/`](run-5/) | `cold`, `compile` and `multi` modes with five columns, including AutoMapper's no-filter path (`16.3.0-deferred`). All tables in the main README come from here. |
| [`run-4/`](run-4/) | `cold` mode with the source-build control, 9 processes per column, measuring steady-state `Map` and in-memory `ProjectTo` for every test map. |
| [`run-3/`](run-3/) | `cold` mode with the source-build control, 9 processes per column. The command, SDK and OS are on the first line of the file. The machine was busy, so timings are noisier than in run-2; the counts are the same as in every other run. |
| [`run-2/`](run-2/) | `cold`, `compile` and `multi` modes. |
| [`run-1/`](run-1/) | The first investigation, including the `AM_NOSTACK` variants. The machine was busier, so timings are noisier. `run-1/cold.txt` uses comma decimal separators (locale formatting). |

The run-1 and run-2 files do not record their command line. They used the commands in
[`docs/methodology.md`](../docs/methodology.md) with 3 to 9 processes per variant.

Before run-4, `cold` mode measured steady-state `Map` and `ProjectTo` for `Order` only, and its `projectTo.*` rows have
no type name in them. Before run-5, steady-state `Map` was one loop of 200,000 calls, the first `ProjectTo` was not preceded by a
garbage collection, there were no `gcPauseMs` rows, and
`cfgBuild.jitIL` included 22 bytes of the measurement code itself (5,195 / 5,250 instead of 5,173 / 5,228).

The plan-compile cost varies between runs: +7 % in run-1, +52 % in run-2, +47 % in run-5. The IL, node and filter
counts are the same in every run.

Column labels:

- `16.2.0`, `16.3.0`: the NuGet packages.
- `16.3.0-src`: v16.3.0 built from source with the patch applied and no switch set. It matches the NuGet package.
- `16.3.0-nofilter` / `src-nofilter`: the same source build with the exception filter removed (`AM_NOFILTER=1`).
- `16.3.0-deferred`: the same source build using AutoMapper's no-filter path for .NET Framework (`AM_DEFERRED=1`).
- `src-nostack`, `src-nofilter-nostack`: also skips `EnsureSufficientExecutionStack()` in `Mapper.MapCore` (`AM_NOSTACK=1`).
