# Windows performance checks

Run from the repository root in PowerShell 7 on an interactive Windows desktop. Keep focus-sensitive tests separate. The script uses the repository SDK, isolated artifacts and in-memory profiles. Each scenario starts a fresh process. Reports land in `.tools/measure/<timestamp>`.

```powershell
# Quick release gate
& .\Tests\Measure-Performance.ps1 -Scenarios basic,basic4k,factory,factory4k,multi -CheckBudgets
# Full retention suite
& .\Tests\Measure-Performance.ps1 -Rounds 16 -CheckBudgets
# Natural GC and separate 60-second timer measurements
& .\Tests\Measure-Performance.ps1 -Scenarios basic,basic4k,factory,factory4k -Natural -Rounds 10 -IdleSeconds 60 -CheckBudgets
```

## Baseline on Windows x64

Decimal MB per process. Forced renders use offscreen buffers. The compact path measures rasterization without the final window blit. Occluded windows can skip paints, so these numbers do not predict every visible desktop or GPU workload.

| Profile | Peak working set at 1080p | Peak at 3840 × 2160 |
| --- | ---: | ---: |
| Modern Minimal, size 64, seconds, no effects | 68.4 MB | 72.9 MB |
| Factory seven-segment with glow, wear and fades | 86.9 MB | 92.5 MB |

These runs used 100 warm-up renders and 1,000 measured renders with natural GC. The earlier factory 4K full-buffer probe reached 110.2 MB in 400 renders. A full 32-bit 4K frame costs 33.2 MB. The new factory buffer covers roughly 7.2 MB including halo padding. Desktop Clock still draws the margins when exposed. Custom placements, dashboard, date, weekday, widgets, transparency and zoom above 100% retain full rendering.

Pixel checks compare four display sizes and six configurations. They reject any difference outside the band. Inside, Modern Minimal requires exact equality. Thin Minimal allows at most 0.001% changed pixels with channel deltas up to 12, and LED allows 0.05% up to 3 for translated GDI+ rasterization.

## Retention and limits

The 16-round stress run covered 1,600 renders each of LED with date and wear, flip, thin, minute and dashboard, 400 transparent 4K updates, 480 widget renders, 128 watcher restarts, 320 summons, 48 animations, 80 Settings openings, 64 editor cycles, 240 opacity/visibility cycles and 240 landscape/portrait disconnect and return cycles. The latter uses synthetic display bounds. Hidden mode only samples idle use.

From midpoint to end, retained GDI counts stayed flat, handles grew by at most two, and managed growth stayed under 3 KB per scenario. Transparent 4K peaked at 132.6 MB. The editor run showed the largest private-memory increase (+6.9 MB). A repeat with 160 editor cycles showed +0.48 MB from cycle 80 to 160, six fewer handles and unchanged GDI and USER counts.

The gate uses peak working set under 100 MB for basic, minute, thin and factory, 180 MB for transparent 4K and 140 MB elsewhere. It flags late increases above 4 GDI or USER objects, 12 handles, 8 MB private memory or 512 KB retained managed memory. Natural runs skip the managed retention check. These thresholds are regression signals. Repeat failures and inspect the series for persistent growth before diagnosing leaks. For release testing, also monitor a full day on physical displays including sleep, reconnection, DPI changes and editor use.
