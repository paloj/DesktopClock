using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace DesktopClock;

static class WidgetData
{
    const int MaxBytes = 1024 * 1024;
    const int MaxText = 4096;
    static readonly Regex Token = new(@"\{([^{}]{1,160})\}", RegexOptions.NonBacktracking);
    public static string FullPath(string file)
    {
        if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Choose a local file.");
        string path = Path.GetFullPath(file, AppContext.BaseDirectory);
        if (path.StartsWith(@"\\") || path.Length < 4 || path[1] != ':' ||
            new DriveInfo(path[..3]).DriveType == DriveType.Network || path[2..].Contains(':'))
            throw new FormatException("Only local files are supported.");
        return path;
    }

    public static string Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxBytes) throw new FormatException("File exceeds 1 MiB.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), true);
        return reader.ReadToEnd();
    }

    public static WidgetKind Format(Widget widget) => widget.Kind != WidgetKind.Auto ? widget.Kind :
        Path.GetExtension(widget.File).ToLowerInvariant() switch
        {
            ".json" => WidgetKind.Json, ".csv" or ".tsv" => WidgetKind.Csv, _ => WidgetKind.Text
        };

    public static string Preview(Widget w) => w.Kind == WidgetKind.Static ? w.Template :
        Parse(Read(FullPath(w.File)), [w])[0].ValueOrThrow();

    public static List<string> Fields(Widget w)
    {
        string raw = Read(FullPath(w.File));
        if (Format(w) == WidgetKind.Csv)
        {
            using var csv = new TextFieldParser(new StringReader(raw));
            csv.SetDelimiters(w.Delimiter);
            return (csv.ReadFields() ?? []).Take(100).ToList();
        }
        var fields = new List<string>();
        using var doc = JsonDocument.Parse(raw);
        void Visit(JsonElement element, string prefix)
        {
            if (prefix.Length > 160 || fields.Count >= 100) return;
            string child = prefix.Length == 0 ? "" : prefix + ".";
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (fields.Count >= 100) break;
                    Visit(property.Value, child + property.Name);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                int i = 0;
                foreach (var entry in element.EnumerateArray())
                {
                    if (fields.Count >= 100) break;
                    Visit(entry, child + i++);
                }
            }
            else fields.Add(prefix.Length == 0 ? "$" : prefix);
        }
        Visit(doc.RootElement, "");
        return fields;
    }

    internal record Result(Widget Widget, string? Value, string? Error)
    {
        public string ValueOrThrow() => Error == null ? Value! : throw new FormatException(Error);
    }

    // One file read, and one parse per format and delimiter, even for multiple fields.
    internal static List<Result> Parse(string raw, IEnumerable<Widget> widgets)
    {
        var results = new List<Result>();
        foreach (var group in widgets.GroupBy(w => (Kind: Format(w), w.Delimiter)))
        {
            try
            {
                var kind = group.Key.Kind;
                using var json = kind == WidgetKind.Json ? JsonDocument.Parse(raw) : null;
                var rows = new List<string[]>();
                if (kind == WidgetKind.Csv)
                {
                    using var csv = new TextFieldParser(new StringReader(raw));
                    csv.SetDelimiters(group.Key.Delimiter);
                    while (!csv.EndOfData)
                    {
                        if (rows.Count > 100000) throw new FormatException("Too many CSV rows.");
                        rows.Add(csv.ReadFields()!);
                    }
                    if (rows.Count < 2) throw new FormatException("CSV needs a header and a data row.");
                }
                var lines = kind == WidgetKind.Text ? raw.TrimEnd('\r','\n').ReplaceLineEndings("\n").Split('\n') : [];
                foreach (var w in group)
                {
                    try
                    {
                        string Lookup(string field)
                        {
                            if (field == "filename") return Path.GetFileName(w.File);
                            if (field == "newline") return Environment.NewLine;
                            if (json != null)
                            {
                                var node = json.RootElement;
                                if (field != "$" && !(field == "value" && node.ValueKind != JsonValueKind.Object))
                                foreach (var part in field.Split('.'))
                                {
                                    if (node.ValueKind == JsonValueKind.Array && int.TryParse(part, out int index)
                                        && index >= 0 && index < node.GetArrayLength()) node = node[index];
                                    else if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty(part, out var item)) node = item;
                                    else if (field == "value") return json.RootElement.ToString();
                                    else throw new FormatException($"Missing JSON field '{field}'.");
                                }
                                return node.ToString();
                            }
                            if (kind == WidgetKind.Csv)
                            {
                                int n = w.Row <= 0 ? rows.Count - 1 : w.Row;
                                if (n >= rows.Count) throw new FormatException("CSV row not found.");
                                var row = rows[n];
                                int column = Array.IndexOf(rows[0], field);
                                if (column < 0 && field == "value") return string.Join("  ", row);
                                if (column < 0 && int.TryParse(field, out int number)) column = number - 1;
                                if (column < 0 || column >= row.Length) throw new FormatException($"Missing column '{field}'.");
                                return row[column];
                            }
                            if (field != "value") throw new FormatException("Use {value} for text files.");
                            if (w.Row == 0) return raw.TrimEnd('\r','\n');
                            if (w.Row > lines.Length) throw new FormatException("Text line not found.");
                            return w.Row < 0 ? lines[^1] : lines[w.Row - 1];
                        }

                        var output = new StringBuilder();
                        int position = 0;
                        foreach (Match match in Token.Matches(w.Template))
                        {
                            output.Append(w.Template, position, match.Index - position);
                            var parts = match.Groups[1].Value.Split(':', 2);
                            string value = Lookup(parts[0]);
                            if (parts.Length == 2)
                            {
                                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                                    || !Regex.IsMatch(parts[1], @"^[0#.,%]+$|^[FfNnPp][0-9]?$"))
                                    throw new FormatException("Use numeric formats such as 0.0 or N2.");
                                value = number.ToString(parts[1], CultureInfo.CurrentCulture);
                            }
                            output.Append(value);
                            if (output.Length > MaxText) throw new FormatException("Output exceeds 4096 characters.");
                            position = match.Index + match.Length;
                        }
                        output.Append(w.Template, position, w.Template.Length - position);
                        if (output.Length > MaxText) throw new FormatException("Output exceeds 4096 characters.");
                        results.Add(new(w, output.ToString(), null));
                    }
                    catch (FormatException e) { results.Add(new(w, null, e.Message)); }
                }
            }
            catch (Exception e) when (e is JsonException or MalformedLineException or FormatException)
            {
                results.AddRange(group.Select(w => new Result(w, null, e.Message)));
            }
        }
        return results;
    }
}
