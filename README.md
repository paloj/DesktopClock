# Desktop Clock

A Windows 11 x64 tray clock built with .NET 10, Windows Forms and GDI+. The application works offline and uses no third-party packages.

## Offline help

Press **F1** or click **Help** in Settings, Layout editor, Mod manager or Widget editor. The **[?]** links open help for individual effects and date controls. Use the tray menu for general help or **Help for AI assistants**. The manual ships inside both EXEs.

Browse [the user manual](Help/Manual.md) or [the AI assistant guide](Help/AI-ASSISTANTS.md) directly. **Copy AI guide** and **Save AI guide** provide portable instructions, field names, limits, sample JSON, and prompts. They contain no live configuration or personal data. Desktop Clock does not connect to an AI service.

## Run

Open `publish/standalone/DesktopClock.exe` to run without installing .NET. The single file extracts native runtime components on launch. Alternatively, `publish/framework/DesktopClock.exe` requires the x64 .NET 10 Desktop Runtime.

The clock opens on the first secondary display, or the primary display if it is the only one. Right-click the clock icon in the notification area (possibly under hidden icons) to select a display, change the style, open Settings or exit. Double-click the icon to toggle visibility. Launching the executable again opens Settings.

- Escape and Alt+F4 hide the focused clock. Use **Exit** in the tray menu to quit.
- Settings apply immediately. Enable **Toggle with Ctrl+Alt+K** for a global shortcut. Registration can fail if another application uses it.
- **Dim segment color** and **Flip card color** set the color of each style's background shapes and their glow. Both follow the clock color until customized. Use the **Match … to clock** link to restore that behavior for the selected style.
- **Number background transparency** adjusts inactive LED segments (default 97%) and flip cards (default 86%) independently. At 100% they disappear. At 0% they use the full selected color.
- **Digit glow** adds a halo to the time digits and colons in all styles. **Number background glow** is saved separately for inactive LED segments and flip cards. Both sliders run from 0% (off by default) to 100%. A fully transparent background also hides its glow.
- Select **Seven Segment LED** to see the LED effects panel. **Fade in** and **Fade out** set independent transition times from 0 to 800 ms. Try 100 ms in and 220 ms out. **Random flicker** makes an occasional lit segment dip in brightness. Higher values increase the frequency and depth of the dips.
- **Outside aging** controls the glass around the LED bars and inherits the old dust and scratches value. **Inside aging** adds marks on the bars and colons. Higher values make the marks wider and darker. Try 40–60% for visible wear.
- **Date and weekday** lets you choose one installed font for the line below the clock in any style. Select **Clock style default** to reset it. In LED mode, **Apply aging to date and weekday** extends both aging settings to that line. It starts unchecked.
- Select **Retro Flip Clock** to adjust **Flip speed**. Only changing digits flip. At 50% the movement takes 450 ms, and at 100% it takes 100 ms.
- All effects default to off. Move a slider to zero to disable that effect. With seconds hidden, digit transitions happen on minute changes. Animation redraws stop between transitions. Flicker schedules its own brief dips while enabled.
- **Start with Windows** adds the quoted executable path to the current user's Run registry key. Disable it before moving the EXE, then enable it again from the new location.
- The clock uses local time and Windows regional date and weekday formats. The interface is English.
- Brightness blends the foreground toward the background color. Burn-in protection shifts the layout by up to ten pixels every five minutes. It cannot guarantee protection from uneven wear.
- **Background opacity** controls the full-screen background without fading digits, date or widgets. At 0% the wallpaper or windows behind the clock show through. Try 35% with a black background to improve contrast. At 100% the background is solid (the default). Checkerboards appear only in previews. Fully clear pixels let clicks through, while tinted areas can receive clicks.
- The selected monitor is remembered by its device interface path. An unavailable or ambiguous selection leaves the clock hidden. It returns when the display is available and Show clock is checked. A changed port or driver may require selecting the display again.

Settings are saved under `%LOCALAPPDATA%\DesktopClock\settings.json` after a short delay. Missing or malformed files fall back to defaults. Use **Reset to defaults** in Settings to restore the initial configuration.

## Dashboard

Choose **Dashboard…** from Settings or the tray, enable Desktop mode and click Apply. Click **+** to add an application, Windows shortcut, folder, file or HTTP(S) address. Right-click a tile to edit or remove it. Shortcuts stay separate from read-only mod data.

Open **Layout editor** to move or resize shortcuts and the + tile. Custom tiles remain visible across pages. **Reset element** returns a tile to the automatic row. Double-click a shortcut to style it independently. Edit shortcut also supports PNG, JPEG and ICO icons.

Use **Dashboard → Tile appearance and animations** to set a preset, colors, labels, glow, hover and press effects or automatic row sizing. The Summon tab controls tile and background fades, zoom, stagger and easing. Try Replay animation, then click OK and Apply.

Use **Ctrl+Alt+K** or your chosen hotkey to bring the dashboard over ordinary windows on the selected monitor. Click a shortcut to open it. Click outside the tiles, press Escape or repeat the hotkey to return. Right-click for the dashboard menu. The summoned background has independent opacity from 1–100% so an outside click is consumed even over a transparent desktop.

Desktop mode uses a low window position behind other apps. It does not replace the Windows shell. Show Desktop may hide it. The tray menu can summon it again. The clock-only Always on top and visibility hotkey preferences are suspended until you disable Dashboard.

## Mods and live text

Open **Mods** in the tray or Settings. Choose **+ Static text** for a label that needs no file, or **+ File widget** to display data from another app. Name the widget, browse to a file, and check its preview. For JSON and CSV, **Insert field** lists up to 100 fields. Double-click a widget to edit it later.

Try these sample files from the project's `Examples` folder. They contain fictional data. Save a change in a text editor to see it on the clock.

| File | Template | Selection |
|---|---|---|
| [hardware.json](Examples/hardware.json) | `CPU {cpu.temperature:0.0} °C` | Select Auto or JSON |
| [hardware.json](Examples/hardware.json) | `GPU {gpu.temperature:0} °C  •  {gpu.usage}%` | Duplicate the CPU widget and change its template |
| [headlines.txt](Examples/headlines.txt) | `News • {value}` | Line −1 for the last line, 0 for all, 1 for the first |
| [quotes.csv](Examples/quotes.csv) | `{Symbol}  {Price:0.00}  ({Change:0.00}%)` | First row is the header. Choose 1 for the first data row or −1 for the last |

Static text is literal. In file templates, use `{filename}` or `{newline}` to insert a file name or line break. JSON paths are case-sensitive. Use `{items.0.title}` for the first array item or `{$}` for the entire document. CSV accepts named columns or one-based indexes such as `{2}`, including quoted values. Choose comma, semicolon, tab or pipe. Numbers in the source use a decimal point. Numeric formats like `0.0`, `N2` and `P1` use the computer's regional settings for display.

Choose a font and text size in clock units, set alignment and padding, or use **Shrink to fit** to reduce oversized text. With fitting off, the box clips overflow. Text follows the clock color and brightness by default. Pick a custom color for independent styling. The panel is transparent by default. Glow is skipped for text paths larger than 1024 × 256 logical units to bound the graphics cache.

**Mod manager** saves changes immediately, including disabling a widget. Removing a widget never removes its source. Use **Reload files** to refresh manually. Clock settings reset preserves widget definitions and their custom positions.

### External data writers

Write a local UTF-8 file up to 1 MiB. Output is limited to 4096 characters per widget. Prefer writing to a temporary file in the same folder and replacing the target in one operation. Desktop Clock reads data only. It never launches scripts or fetches news, prices or sensor readings itself. Keep your data writer running independently.

Widgets sharing a path use the same read. File events are grouped for about 100 ms. Invalid or locked data is retried three times at 250 ms intervals. On failure, the last successful text stays visible, or the fallback is shown if no previous value exists. Check **Mods** for the error. The last successful value is held only in memory. Watching pauses when the clock and its editors are hidden. Opening them reloads current data. Missing folders are retried every five seconds.

## Date styling and Layout editor

The **Date and weekday** panel controls both labels. **Text color** overrides the clock color until you click **Match clock**. Size runs from 1% to 400%, glow from 0% to 100%, and gap from 0 to 200 clock units. The default gap is 12 units. The clock's overall brightness also applies to the labels.

Open **Layout editor** from Settings, the tray, or Mods. The preview uses the selected display's aspect ratio and outlines the selected element in blue. Enable optional elements in Settings first to include them in the list.

Use **+ Text** or **+ File** to create a widget directly in the layout. Double-click a widget to edit it. Right-click a layer to align it to the display, change widget order or remove a widget. Widgets draw above the clock. Use Ctrl+D to duplicate a widget and Ctrl+Z / Ctrl+Y to undo or redo edits. Grid preferences are independent of undo. **Apply** commits layout and widget edits together. **Cancel** discards the draft.

Resize or maximize the placement window for finer mouse control. The preview grows to fit the available space while preserving the display aspect ratio. Resizing the editor leaves the clock's scale and positions unchanged.

- Global scale multiplies the existing Clock size setting. 100% preserves the original scale. Use the slider or type a value from 1% to 1000%. Zooming is centered and can crop the clock.
- Select any of six digits, either separator, AM/PM, weekday or date. The automatic first hour cell starts at (0, 0). Standard digits are 70 units wide by 100 high. Separators are 28 units wide. Positive X moves right, positive Y moves down. Negative coordinates are allowed.
- Drag inside an element to move it. Drag a blue corner handle to resize both dimensions or an edge handle to change only width or height. Use the list to select overlapping or very small elements.
- **Snap to grid** aligns the visible top-left corner when moving and the dragged edges when resizing. Spacing is 1–100 clock units (default 10). Hold **Ctrl** to temporarily bypass snapping. The grid appears only in the preview. At small scales, some grid lines are hidden for clarity. Numeric edits and arrow nudges remain independent of snapping. **Apply** saves grid preferences with the layout.
- Set the top-left and bottom-right corners independently to stretch the selected element. The arrows move both corners by one unit. Element scale zooms around the box center, from 1% to 1000%.
- A custom box overrides automatic placement for that element, including the date size and gap. **Reset element** restores automatic layout. **Reset all positions and zoom** clears even hidden elements' overrides and restores global scale to 100%.
- Changes preview on the clock immediately. **Apply** saves them. **Cancel** or closing the window discards the placement edits.

## Build and test

Use the .NET 10 SDK on Windows x64. From the project root in PowerShell, use the local SDK if present.

```powershell
$dotnet = if (Test-Path .tools/dotnet.exe) { '.tools/dotnet.exe' } else { 'dotnet' }
& $dotnet build -c Release
& $dotnet run --project Tests -c Release
& $dotnet run --project Tests -c Release -- --interactive
& $dotnet run -c Release
```

The smoke test briefly opens Settings with in-memory options, creates off-screen clock windows and writes a style preview to `Tests/bin/Release/net10.0-windows/win-x64/styles.png`. It checks timer boundaries, validation, display selection, window bounds, visibility and GDI object counts. Off-screen rendering can skip display work.

Use the interactive variant for foreground testing. Click OK to give the test process input focus and let it run without switching applications. It repeats Settings openings and restores, checks native keyboard focus, simulates menu activation returning to the previous window and verifies that a different window can take focus. The full suite follows. A synthetic menu click from a background process alone may lack Windows foreground permission.

## Publish

```powershell
& $dotnet publish -c Release --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o publish/framework
& $dotnet publish -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o publish/standalone
```

## Manual release checks

- Measure working set and private bytes outside the debugger with Settings closed. The normal working set target is under 100 MB. Check CPU averages over several minutes with seconds on, seconds off and the clock hidden. Aim for under 0.1% visible and near zero hidden.
- Check visible 4K rendering, portrait displays, mixed DPI, negative coordinates and monitor rotation. Confirm the foreground application keeps focus when toggling the clock.
- Disconnect and reconnect the selected display with the clock enabled and disabled. Test sleep, resume, time changes and midnight rollover.
- Check startup, a second launch, shortcut conflicts and exit cleanup. Run a 24-hour session and compare memory, GDI handles, GPU and disk activity over time.
