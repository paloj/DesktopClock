# Desktop Clock

A Windows 11 x64 tray clock built with .NET 10, Windows Forms and GDI+. The application works offline and uses no third-party packages.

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
- The selected monitor is remembered by its device interface path. An unavailable or ambiguous selection leaves the clock hidden. It returns when the display is available and Show clock is checked. A changed port or driver may require selecting the display again.

Settings are saved under `%LOCALAPPDATA%\DesktopClock\settings.json` after a short delay. Missing or malformed files fall back to defaults. Use **Reset to defaults** in Settings to restore the initial configuration.

## Date styling and advanced placement

The **Date and weekday** panel controls both labels. **Text color** overrides the clock color until you click **Match clock**. Size runs from 1% to 400%, glow from 0% to 100%, and gap from 0 to 200 clock units. The default gap is 12 units. The clock's overall brightness also applies to the labels.

Open **Settings → Advanced placement** to adjust the layout. The preview uses the selected display's aspect ratio and outlines the selected element in blue. Enable optional elements in Settings first to include them in the list.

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
& $dotnet run -c Release
```

The smoke test briefly opens Settings with in-memory options, creates off-screen clock windows and writes a style preview to `Tests/bin/Release/net10.0-windows/win-x64/styles.png`. It checks timer boundaries, validation, display selection, window bounds, visibility and GDI object counts. Off-screen rendering can skip display work.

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
