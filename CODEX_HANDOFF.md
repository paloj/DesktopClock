# Desktop Clock: addon and performance investigation handoff

Date: 2026-12-26. Workspace: `D:\git_projects\DesktopClock`, branch
`feature/dashboard`. The user wants Codex to continue the investigation and
turn the findings into practical improvements. They are concerned about model
usage: prefer targeted work and avoid repeating the whole investigation unless
needed.

## Executive summary

- **No production performance fixes were made during this investigation.**
- Added 21 fictional sample feeds and templates, plus an automated stress
  harness. They exercise the application's actual local-file widget interface.
- The clearest measured issue: a 488 KiB CSV row flood was correctly rejected
  after allocating about **152 MiB cumulatively** and taking **177 ms** in one
  run. Cumulative allocation is not peak or retained memory.
- A deliberately extreme scenario with 128 custom-positioned tiles and visual
  effects rendered 12 frames in **835 ms** in one isolated run. This includes
  clock rendering and is not a measured real-world display frame rate.
- The last addon stress run and isolated dashboard test passed. The full suite
  passed earlier, but the **last two full-suite attempts failed** at the
  Settings foreground-activation assertion. This might be a background-process
  foreground-permission limitation, as documented in the README; it is not
  proven to be harmless. A foreground interactive run is still needed.
- The change set is **uncommitted**, including earlier work from Codex. Do not
  discard, reset, or overwrite pre-existing changes.

## What was added in this investigation

1. [`Examples/AddonZoo/`](Examples/AddonZoo/) contains 21 fictional sample data
   files plus a [guide](Examples/AddonZoo/README.md) with format, row,
   delimiter, and template instructions. Examples cover weather, system
   telemetry, graphics, music, builds, calendar, focus timers, queues, network,
   alerts, tasks, markets, expenses, inventory, sensors, status, logs, headlines,
   and multiline text.
2. [`Tests/AddonStress.cs`](Tests/AddonStress.cs) checks the examples using
   `WidgetData`; loads them using the real `WidgetSources` watcher service;
   exercises malformed/boundary data; and renders large widget and shortcut
   configurations. Generated files are confined to the ignored test build
   output, not the user's saved settings.
3. [`Tests/Program.cs`](Tests/Program.cs) gained `--addon-stress` and invokes
   `TestAddonZoo()` during the default full suite. Its separate `--perf`
   addition was already present from earlier work. The stress harness makes the
   default suite heavier and temporarily allocates substantial memory; consider
   whether it should remain in the default suite or become an explicit
   opt-in, but preserve focused functional regression coverage.

The sample files are **static fixtures**, not running collectors, executable
plugins, installed addons, or live integrations. The application reads local
TXT, JSON and delimited files; external producers must supply live data. The
stress tests do not invoke shortcut targets or execute code from feeds.

## Current workspace and provenance

At handoff, `git status --short --branch` reports:

```text
## feature/dashboard...origin/feature/dashboard
 M Forms/ClockForm.cs
 M Forms/LayoutTools.cs
 M Forms/SettingsForm.cs
 M Forms/WidgetEditor.cs
 M README.md
 M Rendering/ClockRenderer.cs
 M Tests/DashboardTests.cs
 M Tests/Program.cs
?? CODEX_HANDOFF.md
?? Examples/AddonZoo/
?? Rendering/ClockBand.cs
?? Tests/AddonStress.cs
?? Tests/Measure-Performance.ps1
?? Tests/Performance.cs
?? docs/
```

Other than the three additions described above and this handoff, these changes
were present before the investigation. In particular, the performance runner,
the clock-band optimization, documentation and most application changes were
earlier work. Inspect actual diffs before editing. Existing local changes are
not evidence of a clean or finished release.

## Reproduce the checks

PowerShell from the workspace root on Windows; the local .NET 10 SDK is in
`.tools\dotnet.exe`. The system `dotnet` seen during this session was 8.0.204,
which is not the selected SDK for this project.

```powershell
# Build the test runner and app into ignored .tools/check output.
& .tools\dotnet.exe build Tests\ClockTests.csproj -c Release --artifacts-path .tools\check
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

# Focused addon stress.
& .tools\dotnet.exe .tools\check\bin\ClockTests\release_win-x64\ClockTests.dll --addon-stress

# Isolated dashboard checks.
& .tools\dotnet.exe .tools\check\bin\ClockTests\release_win-x64\ClockTests.dll --dashboard

# Complete non-interactive suite; may fail foreground-activation checks when
# the process is not allowed to take foreground focus.
& .tools\dotnet.exe .tools\check\bin\ClockTests\release_win-x64\ClockTests.dll

# Full Windows performance matrix (PowerShell 7).
& pwsh -NoProfile -File Tests\Measure-Performance.ps1 -Rounds 8 -CheckBudgets
```

For the focus-sensitive checks, use the README's interactive procedure in a
foreground terminal and leave focus with the test process:

```powershell
& .tools\dotnet.exe run --project Tests -c Release -- --interactive
```

Tests create actual WinForms windows; do not run disruptive UI tests while the
user is relying on desktop focus. Existing debug build outputs are not a
published single-file release. As of the investigation, the runnable app was
`.tools\check\bin\DesktopClock\release_win-x64\DesktopClock.exe` with its
accompanying files. Build the current source again before relying on it.

## Focused addon stress: results

Last isolated run, after a successful Release build with zero warnings and zero
errors:

```text
CSV row flood (488 KiB): 177 ms; 156035 KiB allocated.
1024 widgets: feed load 92 ms; first render 207 ms; 12 warm frames 122 ms.
Addon zoo: 21 feed examples; 64 live widgets loaded in 115 ms;
100 atomic updates recovered in 249 ms.
128 distinct watched feeds loaded in 128 ms and reloaded in 268 ms
after an atomic update burst.
Render stress: 1024 widgets x 13 frames allocated 8143 KiB; GDI handle delta 0.
Dashboard stress: 128 custom URL tiles rendered x 12 frames in 835 ms;
GDI handle delta 0; launch targets were not invoked.
Addon boundary checks passed: malformed fields/formats, 4096-char output,
>1 MiB input, invalid UTF-8 and 100k-row CSV.
```

Method and limitations:

- The 64 widgets referenced 21 sample files; many widgets shared a file.
- The 128 distinct files were **in one directory**, so this did not test 128
  separate directory watchers. They were atomically replaced sequentially,
  then the harness waited until all final values arrived.
- The 100 replacements were applied to one file. The check validates eventual
  latest value, not that every intermediate event/value was observed.
- The 1,024-widget test first loads one shared JSON feed, then directly renders
  to a 1920x1080 bitmap. Many automatic widget placements may be off-screen; it
  does **not** show that 1,024 visibly arranged widgets run at those timings.
- The 128-tile test uses custom placements, 18% glow and 15% shadow, renders to
  a 1920x1080 bitmap, and includes clock drawing. It does not measure a real
  desktop compositor, user input, or all possible tile styles.
- GDI deltas are short-test snapshots, not proof of no native, managed or
  long-duration leaks. Numbers vary with machine load, desktop state and
  timings; multiple runs in the full test process measured approximately
  1,278-1,289 ms for the 12-tile-frame workload.
- Invalid UTF-8 means a specific invalid non-BOM byte sequence; the reader's
  BOM detection behavior was not comprehensively tested.

## Performance matrix

The existing [`Tests/Measure-Performance.ps1`](Tests/Measure-Performance.ps1)
run passed `-CheckBudgets` on all 16 scenarios. Compact-band pixel comparisons
passed. Raw reports from that run, if the ignored files still exist, are in
`.tools\measure\20261226-020636-590\`; `summary.csv` uses a semicolon separator
and locale-specific decimal commas.

| Scenario | Steps | End working set MB | Peak MB | Late private delta MB | GDI / USER / handle delta |
|---|---:|---:|---:|---:|---|
| basic | 800 | 70.35 | 70.39 | -0.69 | 0 / 0 / 0 |
| basic4k | 800 | 78.14 | 78.14 | 0.07 | 0 / 0 / 0 |
| minute | 800 | 71.53 | 71.53 | 0.14 | 0 / 0 / 0 |
| thin | 800 | 70.30 | 70.37 | -0.09 | 0 / 0 / 0 |
| led | 800 | 74.62 | 83.29 | -0.38 | 0 / 0 / 0 |
| flip | 800 | 73.65 | 80.84 | 0.04 | 0 / 0 / 0 |
| alpha4k | 200 | 134.28 | 134.28 | 0.10 | 0 / 0 / 0 |
| dashboard | 800 | 79.18 | 82.40 | 0.04 | 0 / 0 / 0 |
| summon | 160 | 80.78 | 104.70 | 3.42 | 0 / 0 / 0 |
| animation | 24 | 73.19 | 97.21 | -0.21 | 0 / 0 / 0 |
| widgets | 240 | 73.54 | 80.18 | -6.20 | 0 / 0 / 0 |
| watch | 64 | 78.91 | 78.94 | 1.54 | 0 / 0 / 0 |
| cycle | 120 | 68.27 | 79.77 | -6.19 | 0 / 0 / 0 |
| editors | 32 | 94.90 | 96.30 | -1.25 | 0 / 0 / 0 |
| settings | 40 | 89.71 | 89.92 | 0.40 | 0 / 0 / 0 |
| hidden | 0 | 61.78 | 61.93 | 0.00 | 0 / 0 / 0 |

These are decimal MB as calculated by the script. Its thresholds apply the
100,000,000-byte working-set budget only to `basic`, `basic4k` and `minute`;
all other scenarios are checked for late resource growth, not a 100 MB cap.
Results were taken after forced collections at retention snapshots. No idle CPU
measurement was requested (`-IdleSeconds` defaulted to zero), and no 24-hour
run was done.

Earlier calculations from the retained sample intervals gave roughly 0.78 ms
CPU/step basic, 1.79 ms basic4k, 21.32 ms LED and 15.11 ms flip. Those interval
measurements include sampling/forced-GC overhead and should **not** be treated
as clean per-frame benchmarks or direct comparisons of equivalent workloads.
Repeat with a profiler and an appropriate real-window workload before drawing
firm conclusions.

## Findings and proposed continuation

### 1. CSV allocation amplification — measured, not fixed

[`WidgetData.Parse`](Services/WidgetData.cs) parses each CSV row into an array
and retains it in `rows`. The guard is checked before the next row is read:
`rows.Count > 100000`. The test generates a header plus 100,002 short records
inside 1 MiB, provoking the documented error only after many rows have already
been parsed and retained. The observed 156,035 KiB is **total managed
allocation**, not the retained or peak size. `TextFieldParser` itself may
account for much of the churn; do not assume storage alone is the whole cause.

Recommended next step: benchmark both allocations and time, isolate parser and
storage costs, and consider streaming rows while retaining only the header,
requested rows, and final row for widgets that use the last row. Preserve
shared-file/group behavior, error reporting, existing row semantics, quoted
fields, delimiter handling, missing/short rows, and row-limit behavior unless
an intentional behavior change is approved. Verify multiple widgets requesting
different rows against the same source, and include rows at/around the limit.
Do not silently reduce supported limits as a performance shortcut.

### 2. Dense custom tiles — measured extreme, not fixed

[`TileStrip.Arrange`](Rendering/TileStrip.cs) keeps custom-positioned tiles
visible on every page. [`TilePainter.Draw`](Rendering/TilePainter.cs) creates
GDI+ drawing objects and may paint up to eight glow/shadow layers per tile per
draw. This is a plausible contributor, not a profiler-confirmed root cause.
Reproduce and profile first; compare default tiles, effects off/on, custom
vs paged layouts, and warm/cold frames. Consider caching suitable static tile
assets or reducing avoidable allocations only if visuals, animation, DPI,
transparency, hit testing and resource lifetime remain correct.

### 3. Widget scaling and file update concurrency — stress passed, limits open

[`ClockRenderer.Draw`](Rendering/ClockRenderer.cs) visits enabled widgets on
each render. [`WidgetSources`](Services/WidgetSources.cs) queues per-path
worker operations and scans pending work on scheduling. Tests passed for the
bounded cases above; no claim was established about behavior under continuous
high-rate updates, slow/unavailable directories, many separate directories,
reconfiguration during active reads, watcher buffer overflow, or long-running
resource retention. Test the specific relevant workload before optimizing.

### 4. Focus regression status — unresolved

After an earlier full-suite pass, the last two non-interactive full runs failed
at `First tray request`: Settings was visible and the menu was closed, but the
test process did not own foreground focus. The README specifically warns that
background processes may lack Windows foreground permission. The isolated
dashboard suite passed. Re-run the full interactive test with foreground
ownership, and investigate a reproducible failure rather than assuming this is
only environmental. The user had requested a practical manual test of the app;
foreground behavior remains worth verifying.

## Test harness quality and remaining coverage

- `TestAddonZoo()` writes copies and adversarial files only below
  `AppContext.BaseDirectory\addon-zoo-stress`; it does not clean that folder
  afterward. Outputs live in ignored build directories.
- It finds the repository root by walking upward from the runner output, so a
  copied/published standalone test runner outside the project tree will not find
  the fixture pack.
- The watcher `WaitFor` timeout is 4.5 seconds and timing results are printed,
  not asserted; slow or heavily loaded systems may flake.
- The test fixture generation temporarily creates a 1 MiB file and a 100k-row
  CSV, and the CSV allocation test stresses the GC. Consider separating
  performance-heavy cases from normal functional tests.
- Existing widget tests cover incomplete JSON, retention of the last good
  value, atomic recovery, missing-file creation and shared JSON fields.
  Additional adversarial checks cover missing fields, invalid numeric format,
  4,096/4,097 output length, >1 MiB input, invalid UTF-8 and the CSV flood.
  This is not exhaustive fuzzing.
- No live external telemetry collectors, app installations, network lookups,
  arbitrary code, or real shortcut launches were performed.
- No 24-hour soak, sleep/resume, monitor disconnect, mixed-DPI verification,
  permission-denial matrix, independent multi-directory stress, or production
  runtime profiler session was completed.

## Suggested order of work

1. Inspect the dirty worktree and rerun the focused addon stress plus the
   foreground full suite as appropriate; preserve the user's existing changes.
2. Profile and address CSV allocation amplification without changing accepted
   semantics; add focused edge-case tests and measure before/after.
3. Profile dense shortcut rendering separately; optimize only demonstrated hot
   spots, with rendering/hit-testing regression checks.
4. Decide whether the heavy stress suite belongs in the default test path.
5. Re-run relevant focused tests, the performance matrix as needed, and a
   foreground manual smoke test. Report measured deltas, limitations and any
   remaining failures. Do not claim a packaged release without publishing and
   checking one.
