# Addon zoo

These are sample local data feeds for **Mods → + File widget**. Create one or
more widgets per file, select the listed format and delimiter, and paste a
template. The files contain fictional data; they do not install code or launch
anything.

| File | Format / row | Example template |
| --- | --- | --- |
| `weather.json` | Auto | `{weather.city}: {weather.temperature:0} °C · {weather.condition}` |
| `system.json` | Auto | `CPU {cpu.usage:0}% · RAM {memory.usedMiB:0} MiB` |
| `graphics.json` | Auto | `{cards.0.name} {cards.0.load:0}% · {cards.0.temperature:0} °C` |
| `music.json` | Auto | `{player.artist} — {player.track} ({player.state})` |
| `build.json` | Auto | `{job.name}: {job.state} · {job.percent:0}%` |
| `schedule.json` | Auto | `Next: {events.0.title} at {events.0.time}` |
| `focus.json` | Auto | `{timer.label}: {timer.remaining} · {timer.mode}` |
| `workers.json` | Auto | `Queue {queue.waiting:0} · {queue.active:0} active` |
| `network.json` | Auto | `{interface.name}: {interface.rxMiB:0} MiB down` |
| `alerts.json` | Auto | `{alerts.open:0} alerts · {alerts.latest}` |
| `projects.csv` | CSV, row 1 | `{name} · {state} · {progress:0}%` |
| `markets.csv` | CSV, row 2 | `{ticker} {price:0.00} ({change:0.00})` |
| `tasks.csv` | CSV, row 1 | `{title} · done: {done}` |
| `expenses.csv` | CSV, delimiter `;`, row 1 | `{category}: {amount:0.00} {currency}` |
| `inventory.csv` | CSV, delimiter `|`, row 1 | `{item} · {available:0} available` |
| `sensors.tsv` | CSV, delimiter Tab, row 1 | `{sensor} {reading:0} {unit}` |
| `statuses.psv` | CSV, delimiter `|`, row 1 | `{service} · {state}` |
| `headlines.txt` | Text, row -1 | `News: {value}` |
| `build-log.txt` | Text, row 2 | `Build: {value}` |
| `now-playing.txt` | Text, row 1 | `{value}` |
| `multiline.txt` | Text, row 0 | `{value}` |

Rows are one-based for CSV data (the header is row 0). For text, row 0 returns
the whole file, a positive row selects one line, and row -1 selects the last
line. JSON field names are case-sensitive and array indexes start at zero.

The addon stress tests also generate boundary cases under the ignored build
output: malformed and invalid-UTF-8 files, missing fields, output limits,
oversized input, a large CSV, atomic-replacement bursts, and hundreds of
rendered widgets. No test launches shortcut targets or executes addon code.
