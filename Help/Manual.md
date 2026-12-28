# Welcome

## Getting started

Desktop Clock shows your computer’s local time on one Windows display. You can place labels and live information around it. The clock runs from the notification area even when its window is hidden.

### Your first five minutes

1. Find the clock icon at the right of the Windows taskbar. Open the hidden icons arrow if necessary.
2. Right-click it and choose Settings. Pick a display and turn on Show clock. On a new installation, the first secondary display is preferred. A single display works too.
3. Pick a clock style. The preview changes as you work. Try 85% size and 100% brightness before adjusting the details.
4. Choose Done. Double-click the tray icon once to hide the clock and again to restore it.
5. To quit completely, right-click the icon and choose Exit.

### Using this book

Press F1 in an editor or choose Help. Leave this window beside the editor while following a procedure. Contents groups topics by task. Index lists topics and keywords alphabetically. Ctrl+F finds topics containing all your search words. Press Enter to open the first result.

Use Back and Forward or Alt+Left and Alt+Right to retrace your steps. Home returns here. Copy topic takes the whole current article. Select text and use Ctrl+C for a shorter excerpt. Esc closes Help.

For help writing a configuration with an assistant, open AI assistant guide. You can copy or save the complete reference without sharing your configuration.

## Tray menu and shortcuts

### What the icon does

Double-click toggles Show clock. A check mark means that you want the clock displayed. The selected display must also be available. Right-click for display and style choices, colors, seconds, date, Always on top, Settings, Mods, Layout editor, Help, startup and Exit.

Launching the same app again requests Settings in the original running instance. For another clock, use Add clock on display and choose an unused display. Each clock has its own process, icon, settings, dashboard and Exit command. If you exit a clock, choose its display again to reopen its saved settings.

When multiple clocks are running, the tray icons show display numbers. Identify displays briefly shows the matching display labels on screen. These labels are Windows display device names and may not match the numbers in Windows Settings. If a display is disconnected, its clock stays in the tray and returns when that display reconnects.

### Keyboard reference

    F1                 Help for the current editor
    Esc or Alt+F4      Dismiss a summon or hide the focused clock
    Ctrl+Alt+K         Clock visibility or the default Dashboard summon key
    Ctrl+D             Duplicate selected widget in layout
    Ctrl+Z / Ctrl+Y    Undo / redo in layout
    Ctrl + drag        Temporarily ignore grid snapping
    Ctrl+F             Search Help
    Alt+Left / Right   Help history

If a shortcut is already registered by another clock or application, Windows refuses it. Choose a different visibility hotkey in Settings or from the tray menu; choose the dashboard hotkey in Dashboard settings.

## When changes are saved

Settings and tray commands affect the clock immediately. Changes are written after a short pause. Done closes Settings. Closing Settings does not undo a slider movement.

In Mod manager, Save widget commits the widget. Disable keeps its definition. Remove deletes the widget and its placement after confirmation. The source file stays on disk.

In Layout editor, edits are a draft, including widgets created from its toolbar. Save widget returns your changes to that draft. Apply accepts the whole draft. Cancel or closing Layout editor abandons it. Watch the full-screen preview while editing.

### Reset choices

Reset element restores automatic positioning for one selected item. Reset all positions and zoom clears all custom boxes, including hidden ones, and sets global scale to 100%.

Reset to defaults in Settings resets the clock's appearance and behavior, including the startup and hotkey choices. It preserves widgets and their custom boxes. Back up the settings file first if you want to compare configurations.

For a complete reset of every clock, first exit all clocks using their tray icons. From PowerShell in the executable's folder, run `Start-Process -FilePath '.\DesktopClock.exe' -ArgumentList '-reset' -Wait`. The command immediately deletes all clock settings and their Windows startup entries, then displays the result. It refuses to run while a clock is active. Widget source files and backups are not deleted. The next launch starts with defaults.

# Clock settings

## Clock settings

### Select what to show

Display selects one monitor. Show clock controls visibility. Always on top keeps the clock above ordinary windows. Leave it off to let other applications cover the clock.

24-hour format displays 00 through 23. Clear it for 01 through 12 plus AM or PM. Show seconds adds the last separator and two digits. With seconds off, time changes once per minute. Show date and Show weekday work independently.

### Size, light and color

Clock size runs from 10% to 100% of the fitted clock area. It starts at 85%. For further zoom use Layout editor. Large values there can crop the image.

Clock color controls digits, separators and linked labels. Background color fills the screen. Choose presets in the tray or open a color picker. Brightness blends the clock color toward the background from 1% to 100%. It leaves the physical monitor controls alone.

Background opacity controls how much of the chosen background color covers the desktop. At 100% it is solid. At 0% your wallpaper or any open windows behind the clock show through. Try black at 35% for a gentle dark tint. The digits, date and widgets keep their own brightness and opacity. The checkerboard in Settings and Layout editor represents transparency and appears only in the previews.

To see only wallpaper, minimize other windows on the clock display. At 0%, completely clear areas pass mouse clicks to the window underneath. With a tint, the clock receives clicks. Double-click the tray icon to hide the clock when you need the full desktop.

Digit glow adds a halo to digits and colons. Start around 20%. If numbers merge, lower glow before increasing brightness. Date and widget glow have separate controls.

### Where to go next

Choose a style to reveal its controls. LED and Flip have separate background layers. Mods manages additional text. Layout editor controls positions. Start with Windows and the configurable visibility hotkey are optional. Burn-in protection makes small periodic shifts.

## Displays and startup

The display list identifies connected monitors by Windows display name, model and resolution when available. Choose the visible entry matching the desired screen. The application remembers its monitor interface path.

If the saved display disconnects or cannot be uniquely identified, the clock hides. It returns when the display is available and Show clock is still enabled. Changing docks, ports or drivers can change the identity. Select the monitor again if necessary.

### Start with Windows

1. Put the executable in a folder where it will stay.
2. Open Settings and enable Start with Windows.
3. To move it later, disable startup, exit, move the executable and re-enable startup from its new location.

Startup is per clock and Windows user. Enable it separately for each clock you want to restore at sign-in. No service is installed. Portable copies share the same per-user clock settings. Each clock follows Windows sleep and display power policies. It refreshes after resume.

### Burn-in protection

The layout moves by up to ten pixels every five minutes. Leave margins around custom positions. Small shifts cannot eliminate the risk of long-term wear. Reduce brightness or hide the clock when it is not needed.

## Modern Minimal

Modern Minimal uses solid sans-serif digits in fixed-width cells. Each digit stays in its own place as the time changes. Start with white on black, Clock size 85%, and Digit glow 0%.

For a quiet desk clock, turn off seconds, show the weekday and choose a low-contrast date color. For a distant display, try a high-contrast color and leave space around the edges.

The LED and Flip effect controls appear only for those styles. Switching back preserves their individual settings.

## Thin Minimal

Thin Minimal uses a lighter font with the same digit positions as Modern Minimal. Thin strokes can disappear at low brightness or long viewing distances. Increase brightness or size first. A small glow softens the edges.

The date line follows the style unless you choose a separate font. To keep the clock light but make the date easier to read, choose a regular-weight date font and increase Date size.

## Seven Segment LED

Each digit has seven bars. Unlit bars and their halo are drawn first. The lit halo spreads over them, then the active bars are filled. This lets you keep faint outlines without cutting sharp holes in the glow.

### A readable starting point

1. Select Seven Segment LED. Choose a black background and an amber, red or cyan clock color.
2. Set Number background transparency to 97%. At 100% the inactive bars and their glow disappear. At 0% their full color is visible.
3. Try Digit glow 30% and Number background glow 0%. Raise the second value slowly to light the inactive outlines.
4. Choose Dim segment color for a separate hue. Its glow follows that hue. Match dim segments to clock restores the link.
5. Adjust Corner sharpness to round only the segment corners. At 100% the original sharp corners remain; at 0% they are most rounded.

### Transitions and aging

Fade in and Fade out independently control how long bars take to light and dim, from 0 to 800 milliseconds. Fading bars dim quickly, then leave a subtle afterglow until the fade-out time ends. Try 100 ms in and 220 ms out. At zero the change is immediate. Long fades can temporarily make two digits look superimposed.

Random flicker occasionally dims one lit bar. Higher values increase frequency and depth. Set zero for steady light.

Outside aging marks the glass around the bars. Inside aging affects the bars and colon dots. Higher values make the marks wider and darker. Begin around 40% inside. Dust stays in the same position while digits change. Apply aging to date and weekday extends the effect to that line.

## Retro Flip Clock

Each digit occupies one card with a center seam. Only changing digits flip. The old upper half folds toward the seam, then the next lower half unfolds.

Flip speed at zero shows instant changes. At 50% the movement takes 450 milliseconds. At 100% it takes 100 milliseconds. Enable seconds while choosing a speed so you can watch several changes.

Flip card color controls the cards and their glow. Match cards to clock restores the linked color. Number background transparency starts at 86%. Lower values strengthen the cards. At 100% both the card fill and its glow disappear.

Digit glow and Number background glow are independent. If the digits get lost, increase card transparency, reduce background glow, or choose a darker card color.

## Date and weekday

Show date and Show weekday can be switched on separately. Windows regional settings determine the weekday language and short date format. Both labels share the font, color, size and glow controls.

### Adjust the line

Font lists installed families. Clock style default follows the selected style. A saved font that is unavailable falls back to the style font.

Text color overrides the clock color. Match clock restores the link. Clock brightness still applies. Size runs from 1% to 400%, starting at 100%. Glow runs from 0% to 100%. Gap is 0–200 clock units from the automatic time row, with a default of 12. A standard digit is 100 units high.

### Move just one label

In Layout editor select Weekday or Date, then drag or resize it. Custom boxes take precedence over automatic placement. If a slider seems to have no effect, select that label and choose Reset element, then Apply.

In Seven Segment LED, Apply aging to date and weekday uses the two LED aging sliders. Turn this off if small text gets hard to read.

# Layout editor

## Layout editor

The preview shows the selected display's proportions. The blue outline marks the selected element. Guides appear only in the editor. Resize or maximize the window for finer mouse movement.

### Move something in five steps

1. Show the element in Settings first. Disabled widgets are omitted from the list.
2. Click the element in the preview or select its name in the list. Use the list for overlapping or off-screen elements.
3. Drag inside the blue outline to move. Drag a corner to resize both dimensions. Side handles change one dimension.
4. Use the four arrow buttons to nudge by one logical unit. Try Undo and Redo to compare.
5. Choose Apply to keep the draft. Cancel leaves the previous layout in place.

### Add a label

Choose + Text, name the widget and type your message. Save widget, drag the new box to a clear space, then Apply. Use + File for a live value. Double-click a widget to edit it.

Right-click the canvas or a list item for alignment and widget ordering. See Coordinates and scale for exact dimensions or Snapping and layers for grid behavior.

## Coordinates and scale

Coordinates are in logical clock units. The automatic first hour cell begins at (0, 0). X increases to the right. Y increases downward. Negative values are allowed. The screen edge is usually outside this origin.

    Item                     Left    Top    Right    Bottom
    First hour digit            0      0       70       100
    Second hour digit          70      0      140       100
    First separator           140      0      168       100
    First minute digit        168      0      238       100

A digit is 70 × 100 and a separator is 28 × 100. To move a box ten units right without resizing it, add ten to both X values. To widen the box to the right, change only its right edge. Each field accepts tenths from −5000 to 5000. Right must exceed left and bottom must exceed top.

### Three size controls

Clock size in Settings determines the initial fit. Global scale multiplies it around the layout center, from 1% to 1000%. The 100% button restores normal zoom.

Element scale multiplies the selected box about its center, also from 1% to 1000%. A 70-unit box at 150% looks 105 units wide. The coordinate fields describe the box before element zoom. Widget box dimensions affect text fitting. Element scale magnifies the whole widget.

Large zoom values can move content beyond the display. Start recovery with global 100%, then Reset element. Saving custom coordinates fixes that element's box even when another option changes the automatic layout.

## Snapping and layers

### Snap to grid

Enable Snap to grid and choose 1–100 units. Ten is the default. Moving snaps the visible upper-left corner. Resizing snaps the dragged edges. Hold Ctrl while dragging for a free adjustment. Arrow buttons and typed coordinates ignore snapping.

Fine grids can omit lines in the preview at low zoom. All grid points remain available. Grid preferences are committed with Apply and stay independent of Undo.

### Order and alignment

Right-click a layer and choose Align to display. Left, center, right, top and bottom place the visible box relative to the current display. This is a one-time alignment. Reapply it after a substantial layout change if needed.

Widgets draw above the clock. Bring to front and Send behind other widgets reorder widgets. Automatic widget positions become fixed when reordering so the boxes stay put. Use the list to select a covered widget.

Ctrl+D duplicates a selected widget with a small offset. Remove widget removes it from the draft. Ctrl+Z undoes an edit and Ctrl+Y redoes it. If you remove a widget by mistake, undo before applying. Reset all positions and zoom affects all elements, including hidden ones.

# Mods and widgets

## Mod manager

A widget is a block of text. It can contain a fixed message or values read from a local file. A separate application supplies live data. Desktop Clock does not execute programs or download readings.

### Start here

1. Open Mods from Settings or the tray.
2. Choose + Static text for a label or + File widget for a local file.
3. Give the widget a recognizable name. Check the preview and choose Save widget.
4. Choose Layout editor to position it. Apply your layout before leaving.

### Read the list

Ready means static text. Waiting means the first file read is pending. Watching means the latest read succeeded. Disabled keeps the definition but stops displaying it. Read error means the last attempt failed. Select its row and read the explanation beneath the list.

Last read is the last successful read time, which can differ from the measurement time. Displayed text shows the formatted value. An old value can remain visible during a read error.

Double-click a row or choose Edit. Duplicate creates a separate copy that can read another value from the same file. Disable is reversible. Remove asks for confirmation and leaves the source alone. Reload files refreshes all enabled sources.

## Widget editor

### Content

Name identifies the widget in the manager and layout list. Source chooses Static text, Auto, TXT, JSON or CSV. Auto uses the file extension. JSON, CSV and TSV are recognized. Other extensions use text. Choose Browse to select an existing local file, or type the path your writer will use.

Text or display template accepts several lines. Static text is literal. File templates replace fields enclosed in braces. Insert field lists up to 100 JSON or CSV fields. It replaces the initial {value} or inserts at the cursor. Refresh preview reads the file again.

Line / row selects a TXT line or CSV data record. Delimiter separates CSV fields. Fallback appears when the first read fails. Enabled controls whether the widget is displayed and watched.

### Appearance

Font, Size, Bold and Italic style the text. Size is 1–200 logical units. Alignment is left, center or right. Padding leaves 0–50 units on each side. Reduce padding if the entire message disappears.

Shrink to fit reduces oversized text. Clear it to clip overflow. Explicit line breaks create multiple lines. The editor preview uses a 210 × 28 sample box. Layout editor shows the actual dimensions.

Follow clock color and brightness links text to the clock. Pick a Text color to unlink it. Glow follows the widget text color. Text opacity and Panel opacity are independent. At 0% the corresponding surface is invisible. Choose a Panel color and raise its opacity to give the widget a backdrop.

Save widget commits to the manager or the current layout draft. If you opened the editor from Layout editor, finish with Apply.

## Static text and labels

### Make a two-line sign

Choose + Static text in Mods, or + Text in Layout editor. Name it Desk sign. Type the following on two lines.

    RECORDING
    Please knock

Choose a bold font, center alignment and a contrasting text color. Try 70% panel opacity. Save the widget, then increase its box height in Layout editor. Apply.

Static labels need no file or background writer. Braces and template placeholders print literally. To make a second sign with the same appearance, duplicate the first and change its message.

## TXT and log files

Choose TXT for plain text or log files. A line is counted from one. Use zero for all lines and −1 for the last line. Trailing line breaks are discarded.

### Example file

    Morning briefing
    The library opens at nine.
    The evening train is delayed.

With Line / row set to −1, use this template.

    Update • {value}

You should see “Update • The evening train is delayed.” Set the line to 2 for the library notice. For a changing headline, have your other application replace the file with a single new headline each time.

A large log may exceed the read limit. Have the writer save the latest entry to a separate small file. UTF-8 is recommended.

## JSON fields and arrays

JSON works well when one program supplies several values. Start with a file called readings.json containing this example.

    {"cpu":{"temperature":52.3},"fans":[{"rpm":1150}]}

1. Choose + File widget, browse to readings.json and choose JSON.
2. Replace the template with the following text.

    CPU {cpu.temperature:0.0} °C • Fan {fans.0.rpm:0} RPM

3. Confirm that the preview shows the temperature and fan speed. The decimal separator follows Windows regional settings.
4. Save the widget. Change 52.3 to 57.8 in the source file and save. The displayed value should update automatically.

Field names are case-sensitive. Dots descend into objects. Array positions start at zero. Use {$} for the whole root. A field named cpu.temperature containing a literal dot cannot be selected as one field. Ask the writer to use nested objects or simpler names.

For separate appearances, duplicate the widget and use one field in each copy. Widgets sharing a path use the same file read.

## CSV and TSV tables

The first record contains column names. A comma, semicolon, tab or vertical bar can separate columns. Set Delimiter to Tab for TSV. Fields containing the delimiter can be quoted.

    Symbol,Price,Change
    DEMO,87.50,1.25
    SAMPLE,23.90,-0.10

Set Line / row to 1 for DEMO. Zero and −1 both select the last data row. Use a header name or a column number starting at one.

    {Symbol}  {Price:0.00}  ({Change:0.00})
    {1}  {2:0.00}

The first example shows three values. The second uses column numbers. Use {value} for the entire row when the file has no column named value. Header matching is case-sensitive. Choose Insert field to avoid spelling mistakes.

If everything appears as a single column, check the delimiter. If the file has a single row of values, add a header before trying again.

## Templates and numbers

A template mixes fixed text with fields in braces. For file widgets, {filename} inserts the source file name and {newline} starts another line. Use a literal line break in the template for the same result.

### Numeric reference

    {temp:0}        Whole number
    {temp:0.0}      One decimal place
    {price:0.00}    Two decimal places
    {count:N0}      Grouped integer
    {ratio:P1}      Fraction displayed as a percentage

Use a decimal point in source numbers. Formatting uses Windows regional conventions. P1 turns 0.375 into 37.5% in an English locale. If the writer already supplies 37.5, use {ratio:0.0}% instead.

A missing field or invalid number stops that widget's update. Test the plain field first, then add formatting. Avoid source numbers with units attached. Put units in the template.

## File updates and errors

Desktop Clock reads local files. Keep each file at or below 1 MiB and each displayed message within 4096 characters. Use a local drive rather than a network share. A relative path starts in the application's directory. Choosing Browse stores the full path.

Related notifications are grouped for about 100 ms. Locked or invalid input is retried up to three more times at 250 ms intervals. The last successful value remains available in memory until the app exits. If no good value exists, the fallback is shown.

### Reliable external writers

Write a complete temporary file in the same folder and replace the target after closing the temporary file. The clock handles replacement as well as ordinary edits. Keep the writer independent of the clock. A data file can update while several widgets read different fields from it.

Watching pauses when the clock and its editors are hidden. The next display reloads the sources. A missing folder is retried about every five seconds. Use Reload files in Mods for a manual refresh. A successful read alone does not guarantee that the producer is still running.

# Reference and repair

## Troubleshooting

### The clock is missing

Check Show clock, then Select display. If the selected display is unavailable, choose one that is connected. If another window covers the clock, move it temporarily. Enable Always on top only if you want the clock in front.

### My layout is blank or cut off

Set global scale to 100%. Select a missing element by name and choose Reset element. Check that the corresponding setting, such as Show seconds, is enabled. Choose Apply. If needed, reset all positions and zoom.

### The time is difficult to read

Use a contrasting clock and background color. Raise brightness. Try 97% LED background transparency or 86% Flip transparency. Reduce background glow, flicker and inside aging. Set both fades to zero to isolate a transition problem.

### A widget disappeared or stopped changing

In Mods, check its Enabled state, file path, status and last read. Try Reload files. Open the source in a text editor. Check JSON capitalization and CSV delimiter. Reduce padding, raise text opacity and select Shrink to fit. Confirm that the external writer is still updating the file.

### The preview and screen differ

The widget preview uses a sample box. Layout editor uses the chosen display's shape. Check element scale and custom coordinates. A widget added inside Layout editor still requires Apply. If a custom date box ignores a new gap, reset that element.

## Back up and restore

Your settings are stored per Windows user. The original clock uses this file:

    %LOCALAPPDATA%\DesktopClock\settings.json

Additional clocks use separate settings.<id>.json files in the same folder. Each file belongs to one clock and stores its display identity. Back up all of them to preserve all clocks.

1. Choose Exit in the relevant clock's tray. Hiding the clock leaves it running.
2. Open File Explorer and paste %LOCALAPPDATA%\DesktopClock into its address bar.
3. Copy the relevant settings file to a dated backup. Back up referenced data files separately if you need them.
4. To restore, exit the clock again, keep a copy of the current file, replace it with your backup and relaunch.
5. Check Display and Mods. Paths and installed fonts can differ between machines. Set Start with Windows from the app on the destination machine.

A missing or invalid settings file can cause default settings to appear. Stop the app before repairing a copy. JSON requires double quotes, valid commas and escaped backslashes in Windows paths. The AI assistant guide lists supported properties and examples.

## Performance and privacy

The clock runs locally without a browser engine. It does not collect sensor readings or stock prices. File widgets display what your chosen applications write. Any network activity required to gather that data belongs to those applications.

For quiet operation, hide seconds and disable fades, flip animation and flicker. Keep source files small and avoid updating them faster than necessary. Close editor previews after setup. Hiding the clock stops its rendering timer.

The Help viewer works offline. Copy AI guide and Save AI guide use a built-in document with fictional examples. The app does not contact an assistant. Review any settings or source data before sharing them yourself.

# Desktop and launcher

## Dashboard

Choose Dashboard in Settings or the tray menu. Check Enable Dashboard in Desktop mode and click Apply. Your selected monitor shows the clock behind ordinary applications. Minimize an application to see the clock again. Desktop mode uses a low window position. Windows may hide it when you use Show Desktop.

### Summon and return

    Desktop or hidden  →  Ctrl+Alt+K  →  Dashboard above apps
    Click a tile       →  Return and open its target
    Click a gap        →  Return without opening anything

1. Pick a modifier combination and a letter, digit or function key. If the combination is taken, choose another. The visibility shortcut and Always on top preference are suspended while Dashboard is enabled.
2. Set summoned opacity. Try 75% for a dark tint on black. The minimum of 1% allows the window to catch a dismissal click. Use Background opacity in Settings for the normal view.
3. Use the hotkey or Summon dashboard in the tray. Click the clock or any gap on that display to return. Escape, Alt+F4 and the same hotkey also dismiss the summoned view. A right-click opens the menu. Editors return you to Desktop mode.
4. Choose Only show shortcut tiles when summoned for an uncluttered desktop. For a launcher that stays hidden between uses, turn off Show clock after enabling Dashboard.

If a transparent area on the desktop passes clicks through, use the tray or summon first. If the monitor is disconnected, choose another under Select display. The dashboard cannot cover a Windows security screen. Disable Dashboard to restore your usual clock behavior. Your tiles are kept.

## Shortcut tiles

Click the square + tile, or choose Add shortcut in the right-click menu. Browse to an application, a Windows shortcut, a document or a folder. You can also paste a complete HTTP or HTTPS address. Add a short label or leave it blank for an automatic name.

For Steam games or apps that require arguments, browse to an existing Windows shortcut. This preserves its launch options. Only add targets you trust. Widgets cannot create or run shortcuts.

Tiles appear in a centered row near the bottom of the display. Back and Next appear when the row fills. A single left-click opens the target with Windows. A generic icon is used when the application icon is unavailable.

Right-click a tile and choose Edit shortcut to rename it or repair a missing target. Click Icon to select a PNG, JPEG or ICO file. Keep that file in place, or click Automatic to use the target icon. Remove shortcut deletes the tile only. Reset to defaults keeps the shortcut list. Use Dashboard in the tray to enable it again.

### Move a tile

1. Enable Dashboard and click Apply. Open Layout editor. Select a shortcut by name or click it in the preview. Even summon-only tiles appear here. Use the list to reach a tile on another page or underneath another element.
2. Drag the middle to move it. Drag the blue handles to resize, or enter corners and a scale. Snap to grid, alignment, undo and redo work like they do for widgets. You can move the + tile too.
3. Double-click a shortcut to edit its style. Right-click it and choose Use global appearance to clear the override.
4. Apply to keep the layout, or Cancel to discard the draft. Custom placements follow clock scaling and stay visible on every page. Reset element restores a tile to the automatic row.

## Tile appearance and motion

Open Dashboard, then Tile appearance and animations. Pick a preset or fine-tune the controls. Click OK, then Apply in Dashboard. To style one tile separately, right-click it, choose Edit shortcut and Customize appearance. Check Use global appearance to resume following the dashboard style.

### Surface, label and effects

Surface controls fill, rounding, outline and shadow. Click a swatch to change color. Try Minimal for floating icons or Retro LED for red illumination. Icon size is relative to the shorter side. Text and border sizes scale with the tile. Large icons can overlap labels. Try reducing icon size or hiding the label. The preview uses sample icons.

Hover over the preview and press to try the middle tile. Glow strength is always present. Extra hover glow, brightness and zoom are added when the pointer enters. Press depth shrinks the tile while held. Set hover duration to zero for an immediate response.

### Row and motion

Automatic row controls width, height, spacing and bottom margin at 100% Windows scaling. The row shrinks to fit the screen. Custom layout boxes take precedence over these sizes.

Summon controls how quickly tiles fade in, how the background darkens and how everything returns. Zoom starts tiles smaller. Delay per tile staggers their entrance. Try 35 ms with Smooth easing. Replay animation shows an entrance, a pause and a dismissal. Disable Animate summon and dismissal for instant switching. Hover settings remain independent.

# Running windows

## Task panels

Open Settings → Tasks or choose Task panels in the tray menu. Press + Add, select a layout and Save. Dashboard can stay off. Panels follow the clock's visibility. A hidden clock stops tracking until it appears again. The Layout editor uses sample windows so your real window titles stay out of the preview.

Each panel has its own filters. For a development list, set Include to Code,WindowsTerminal and GroupByApplication to True. Make a second panel with those same names in Exclude for everything else. Names match the process name exactly, ignoring case and an optional .exe. Exclude wins. Windows hosted by the same process can share a group. ShowCount counts windows. Activation order starts with the Windows stacking order and promotes newly active apps.

Choose All, ThisClock or Selected under Monitors. With Selected, type display numbers such as 1,2 in Displays. The manager lists available Windows numbers. CurrentDesktopOnly starts enabled. If Windows cannot report virtual desktops, results depend on which windows the shell exposes. IncludeMinimized controls minimized windows.

List shows icons and titles, Text hides icons, Grid uses columns and both dock layouts show only icons. Rows and Columns are upper limits. Use the footer arrows for more pages. Resize the panel in Layout editor if rows are cramped. Padding controls outer spacing, Gap separates entries, and Alignment positions text. Use #RRGGBB for colors. Opacity affects the panel background. Glow adds a halo to text. BorderWidth zero hides the outline. Clear Title and disable ShowCount for a bare dock.

Hover for titles. Click to activate or restore. A group opens a window picker. Choosing a window dismisses a summoned dashboard. Right-click a window for activation, minimize or close. MiddleClickClose and ClickActiveToMinimize are optional and start off. Close asks the app to close normally. Unsaved work may trigger prompts. Windows can prevent focus changes and commands to elevated apps. An always-on-top clock can cover the activated window.

To pause a panel, turn Enabled off. Remove and Save deletes the panel and its placement. Cancel discards changes. Window titles can contain sensitive information. Disable panels before sharing a screen if needed.
