# Desktop Clock

**Windows 11 x64** · **.NET 10** · **WinForms + GDI+** · **Zero third-party NuGet packages**

Give a spare monitor a seven-segment display, pipe your own telemetry into it, and put your most-used tools one hotkey away. On a single screen, keep the whole dashboard hidden until you need it.

![Desktop Clock rendering with red seven-segment digits, CPU and GPU telemetry, and four text-only launcher tiles](docs/images/dashboard.png)

*Rendered by Desktop Clock using [sample telemetry](Examples/hardware.json). The clock reads the file. Your hardware monitor supplies the readings.*

[Build and run](#build-and-run) · [Live data](#live-data) · [Layout editor](#layout-editor) · [Dashboard](#dashboard) · [Source map](#source-map) · [Manual](Help/Manual.md)

## Native task panels

Open **Settings → Tasks… → + Add** to show running windows on the clock, with or without Dashboard. Give each panel a title, choose a list, grid, dock or text layout, then drag and resize it in **Layout editor**. Try one panel filtered to `devenv,Code,WindowsTerminal` and another that excludes those processes.

Click a window to restore it, right-click for window commands, or select a grouped application to choose a window. Window tracking runs only while an enabled panel is displayed. See the [panel guide](Help/Manual.md#task-panels).

## Build and run

From the repository root on Windows with the **.NET 10 SDK** installed, run the following in PowerShell. A local SDK at `.tools/dotnet.exe` also works.

```powershell
$dotnet = if (Test-Path .tools/dotnet.exe) { '.tools/dotnet.exe' } else { 'dotnet' }
& $dotnet run --project DesktopClock.csproj -c Release
```

On first launch the clock uses the first secondary display, or the primary on a single-monitor setup. Right-click its tray icon for **Settings**, **Dashboard**, **Mods** and **Layout editor**. Double-click to toggle visibility. Launching the EXE again requests Settings from the running instance. <kbd>Esc</kbd> or <kbd>Alt</kbd> + <kbd>F4</kbd> hides the focused clock or dismisses a summon. Use **Exit** in the tray to quit.

To add another independent clock, choose **Add clock on display** from the tray and select an unused display. Each clock has its own tray icon, settings, dashboard and startup choice. When multiple clocks run, their tray icons show their display numbers; **Identify displays** shows the corresponding display labels on screen. Exiting one clock leaves its settings saved; choose its display again to reopen it. Each active clock needs a different visibility or dashboard hotkey.

| Setup | Configuration |
| --- | --- |
| Dedicated display | Leave Dashboard off. Pick a monitor, clock style and background opacity. |
| Desktop dashboard | Enable **Dashboard → Enable Dashboard in Desktop mode** and click **Apply**. Ordinary apps can cover it. |
| Hotkey-only launcher | Enable Dashboard first, then uncheck **Show clock**. Summon with <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>K</kbd>. Dismissing returns it to hidden. |

## Four renderers, one layout

| Seven Segment LED | Retro Flip Clock |
| :---: | :---: |
| ![Amber LED digits with weathered glass](docs/images/led.png) | ![Ivory digits on blue split-flap cards](docs/images/flip.png) |
| **Modern Minimal** | **Thin Minimal** |
| ![Blue minimal clock](docs/images/modern.png) | ![Violet thin clock](docs/images/thin.png) |

**LED** gives you separate rise and decay times from 0–800 ms. Fading segments dim quickly, with a subtle afterglow. Try a 100 ms rise and a 220 ms decay. Inactive segments get their own tint, transparency and glow. The lit halo spills across them. Adjust corner sharpness without bending the straight edges, and dial in random flicker, scratches on the bars and dust on the surrounding glass independently.

**Flip** animates only digits that change. The speed slider maps 50% to 450 ms and 100% to 100 ms. Set it to zero for static cards. Card color, transparency and glow are independent of the digits.

**Background opacity** controls what you see through the window. At 0%, the wallpaper or windows underneath show through. **Number background transparency** controls the inactive segments or flip cards. At 100%, those shapes disappear. Date and weekday share a font, color, size, glow and gap, with independent layout boxes.

<details>
<summary><strong>Recreate the header</strong> · colors, geometry and widget templates</summary>

The render uses a 1440 × 660 canvas at 100% Windows scaling. Start with these values in Settings. The JSON is a fragment for merging into an existing configuration.

```json
{
  "Style": "SevenSegment",
  "Size": 77,
  "Foreground": "#FF603D",
  "Background": "#080D14",
  "SegmentColor": "#A74C38",
  "SegmentTransparency": 86,
  "Glow": 68,
  "InsideWear": 18,
  "Wear": 12
}
```

Create two JSON widgets pointing at `Examples/hardware.json`. Use Consolas at size 13, color `#8CDAFA`, glow 12% and centered alignment. Turn off color matching.

| Template | Top left | Bottom right |
| --- | --- | --- |
| `CPU   {cpu.temperature:0.0} °C   /   {cpu.usage}%` | `-4, -52` | `196, -25` |
| `GPU   {gpu.temperature:0.0} °C   /   {gpu.usage}%` | `280, -52` | `480, -25` |

For the automatic row, use 175 × 54 tiles with a 22 px gap and 48 px bottom margin. Set the fill to `#11212F`, border to `#36647B` at 80%, radius to 16% and label color to `#B6E9FF`. Use Consolas at size 38, icon opacity 0% and hidden labels globally. Override the four shortcuts to use centered labels. That leaves the **+** symbol on its own.

</details>

## Live data

A mod can be as small as a process writing a single local file. Desktop Clock watches the directory, shares reads between widgets and formats the selected fields. The writer can be a sensor exporter, a build script, a render queue or anything else that can write UTF-8.

**Try it in the repo.** Open **Mods → + File widget**, browse to one of these files and paste a template. Save a change to the file to see the widget update. Use **+ Static text** for a literal label.

| Source | Template | Selection |
| --- | --- | --- |
| [hardware.json](Examples/hardware.json) | `CPU {cpu.temperature:0.0} °C` | Auto or JSON |
| [hardware.json](Examples/hardware.json) | `GPU {gpu.usage}%` | Same file, second widget |
| [headlines.txt](Examples/headlines.txt) | `News • {value}` | Line −1 for the last, 0 for all |
| [quotes.csv](Examples/quotes.csv) | `{Symbol}  {Price:0.00}  ({Change:0.00}%)` | Row 1 for the first data row |

### Put the clock's own RAM usage on the clock

Run this in **PowerShell 7** while Desktop Clock is running. It prints a unique file path and updates that file every two seconds. Point a JSON widget at the printed path with the template `CLOCK  {workingSetMiB:0.0} MiB`. Stop the writer with <kbd>Ctrl</kbd> + <kbd>C</kbd>.

```powershell
$feed = Join-Path $env:TEMP "desktop-clock-$([guid]::NewGuid()).json"
$feed
while ($clock = Get-Process -Name DesktopClock -ErrorAction SilentlyContinue | Select-Object -First 1) {
    $json = @{ workingSetMiB = $clock.WorkingSet64 / 1MB } | ConvertTo-Json -Compress
    [IO.File]::WriteAllText("$feed.tmp", $json)
    [IO.File]::Move("$feed.tmp", $feed, $true)
    Start-Sleep -Seconds 2
}
```

<details>
<summary><strong>File format, limits and failure behavior</strong></summary>

- Use local UTF-8 files up to **1 MiB**. Formatted output is limited to **4,096 characters** per widget. Write a temporary file in the same directory and replace the target in one operation.
- JSON paths are case-sensitive. Arrays use zero-based indexes such as `{items.0.title}`. Use `{$}` for the root. CSV supports quoted fields, header names and one-based column numbers. Choose the tab delimiter for TSV.
- Use `{filename}` and `{newline}` in file templates. Numeric input uses a decimal point. Formatted output follows the Windows locale. **Insert field** lists up to 100 fields.
- File events are grouped for about 100 ms. Failed reads or parses get three retries at 250 ms intervals. Widgets retain their last good value in memory or show their fallback. Check **Mods** for errors or use **Reload files**.
- Widget input is read-only. Files supply text and values. Launch targets live separately in the shortcut configuration.

</details>

## Layout editor

![Layout editor with a resized shortcut selected above the clock and a second shortcut in the automatic row](docs/images/layout-editor.png)

Every digit, separator, date label, widget, shortcut and the **+** tile has its own box. Maximize the editor, drag a handle or type the corners directly. Use the layer list for overlapping elements and shortcuts on other pages.

| Control | What it changes |
| --- | --- |
| Coordinates | First hour cell starts at `(0, 0)`. Digits occupy 70 × 100 units and separators 28 × 100. Negative coordinates are valid. |
| Global / element scale | 1–1000%. Global zoom multiplies clock size. Element zoom expands around the box center. |
| Snap to grid | 1–100 units. Hold <kbd>Ctrl</kbd> to bypass it during a drag. Numeric edits and arrow nudges stay independent. |
| <kbd>Ctrl</kbd> + <kbd>D</kbd> | Duplicate a widget. Right-click a layer for alignment and widget ordering. |
| <kbd>Ctrl</kbd> + <kbd>Z</kbd> / <kbd>Ctrl</kbd> + <kbd>Y</kbd> | Undo / redo. **Apply** saves the draft. **Cancel** discards it. |
| **Reset element** | Restore automatic placement. Manually positioned shortcuts stay visible across pages until reset. |

## Dashboard

**Summon** brings the dashboard above ordinary windows on the selected monitor. Click a shortcut to launch it. Click outside the tiles on that display, press <kbd>Esc</kbd> or repeat the hotkey to return. Right-click opens the context menu. Summoned background opacity has its own 1–100% range so the dismissal click stays on the dashboard.

- **Targets** — Add an application, Windows shortcut, file, folder or HTTP(S) URL. Use a `.lnk` for arguments and a working directory. Supply an ICO, PNG or JPEG to override the automatic icon.
- **Appearance** — Choose Glass, Minimal, OLED, Industrial, Retro LED or Windows. Double-click a shortcut in Layout editor to override the global style. **Use global appearance** restores inheritance.
- **Motion** — Tune fade-in, fade-out, background fade, zoom, stagger and easing under **Dashboard → Tile appearance and animations → Summon**. Try a 35 ms delay per tile and **Replay animation**.

<details>
<summary><strong>Tile designer</strong> · Retro LED preset</summary>

![Tile designer showing the Retro LED surface, border and shadow controls](docs/images/tile-editor.png)

</details>

Desktop mode puts the window behind other applications. Windows **Show Desktop** may hide it. Summon it again from the tray. Dashboard suspends the clock-only **Always on top** and visibility hotkey preferences. If another app owns the default hotkey, choose another combination.

## Configuration and offline help

The original clock's settings live in `%LOCALAPPDATA%\DesktopClock\settings.json`; additional clocks use separate `settings.<id>.json` files in the same folder. Exit the relevant clock before editing its file, back it up and preserve widget and shortcut IDs. They connect the objects to their placement boxes. Settings save after a short delay. Missing or malformed JSON falls back to defaults.

For a complete reset, exit **every** clock from its tray icon, then double-click `reset.cmd` beside the executable and confirm. Alternatively, run `Start-Process -FilePath '.\DesktopClock.exe' -ArgumentList '-reset' -Wait` from that folder; this command does not ask for confirmation. Both remove all clock settings and their Windows startup entries, but not widget source files or backups. A dialog reports success or failure. The next launch starts with defaults. Reset refuses to run while a clock is running.

- **Display identity** uses the monitor device interface path. An unavailable or ambiguous match leaves the clock hidden. A port or driver change may require selecting the display again.
- **Startup** is configured independently for each clock using the current user's Run registry key. Disable **Start with Windows** for each clock before moving the EXE and enable it again afterward.
- **Help** ships inside both builds. Press <kbd>F1</kbd> in an editor or browse the [manual](Help/Manual.md). The [AI assistant guide](Help/AI-ASSISTANTS.md) covers field names, limits and JSON examples. Copy or save it from Help without exporting live settings.

## Source map

| Subsystem | Entry points |
| --- | --- |
| Clock geometry, glow and timing | [ClockRenderer](Rendering/ClockRenderer.cs) · [GlowCache](Rendering/GlowCache.cs) · [ClockMotion](Rendering/ClockMotion.cs) |
| Per-pixel transparency and the render loop | [LayeredSurface](Rendering/LayeredSurface.cs) · [ClockForm](Forms/ClockForm.cs) |
| Hotkeys, focus and window state | [WindowsIntegration](Services/WindowsIntegration.cs) · [Dashboard](Forms/Dashboard.cs) · [SettingsForm](Forms/SettingsForm.cs) |
| Layout and tile hit testing | [PlacementMouse](Forms/PlacementMouse.cs) · [TileStrip](Rendering/TileStrip.cs) · [TilePainter](Rendering/TilePainter.cs) |
| File watching and template expansion | [WidgetSources](Services/WidgetSources.cs) · [WidgetData](Services/WidgetData.cs) |
| Persistence and validation | [ClockSettings](Models/ClockSettings.cs) · [TileStyle](Models/TileStyle.cs) · [Widget](Models/Widget.cs) |

With motion off, the clock schedules its next time update at the second or minute boundary. Fades, flips and flicker schedule extra frames as needed. Transparent rendering uses a reusable premultiplied BGRA buffer. At 3840 × 2160, that buffer alone takes about **31.6 MiB**. The project targets a working set under 100 MB for ordinary use. Display size, effects and open editors can push it higher.

<details>
<summary><strong>Tests and release checks</strong></summary>

Run these from the repository root using the SDK selected above. The tests open real Windows forms with in-memory settings.

```powershell
& $dotnet run --project Tests -c Release -- --interactive
& $dotnet run --project Tests -c Release -- --dashboard
& $dotnet run --project Tests -c Release -- --focus
```

The interactive run starts with a foreground prompt, exercises Settings activation and then runs the full suite. Leave focus with the test process. The other two commands isolate dashboard and focus checks. Running without flags skips the interactive prompt. Background test processes can lack Windows foreground permission.

Before release, check mixed DPI, portrait and 4K monitors, negative coordinates, display reconnect, sleep/resume, midnight rollover and hotkey conflicts. Measure CPU, working set, private bytes and GDI handles outside the debugger with editors closed. Check idle CPU with seconds on, off and the clock hidden. Repeat over a 24-hour session to catch resource growth.

</details>

<details>
<summary><strong>Publish single-file Windows x64 builds</strong></summary>

```powershell
& $dotnet publish DesktopClock.csproj -c Release --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o publish/framework
& $dotnet publish DesktopClock.csproj -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o publish/standalone
```

| Output | Runtime |
| --- | --- |
| `publish/framework/DesktopClock.exe` | Requires the x64 .NET 10 Desktop Runtime |
| `publish/standalone/DesktopClock.exe` | Includes .NET and extracts native runtime components on launch |

</details>
