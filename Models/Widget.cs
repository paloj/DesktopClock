using System.Text.Json.Serialization;

namespace DesktopClock;

[JsonConverter(typeof(JsonStringEnumConverter<WidgetKind>))]
enum WidgetKind { Static, Auto, Text, Json, Csv }

sealed record Widget
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "New widget";
    public bool Enabled { get; set; } = true;
    public WidgetKind Kind { get; set; }
    public string File { get; set; } = "";
    public string Template { get; set; } = "Hello, world!";
    public string Delimiter { get; set; } = ",";
    public int Row { get; set; } = -1;
    public string Font { get; set; } = "Segoe UI";
    public int Size { get; set; } = 16;
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public bool Fit { get; set; } = true;
    public int Alignment { get; set; } = 1;
    public string Color { get; set; } = "#FFFFFF";
    public bool MatchClock { get; set; } = true;
    public int Opacity { get; set; } = 100;
    public int Glow { get; set; }
    public string PanelColor { get; set; } = "#101820";
    public int PanelOpacity { get; set; }
    public int Padding { get; set; } = 2;
    public string Fallback { get; set; } = "N/A";
    [JsonIgnore] public string Key => "widget:" + Id.ToString("N");
    [JsonIgnore] public string? LastGood { get; set; }
    [JsonIgnore] public string? Error { get; set; }
    [JsonIgnore] public DateTime? Updated { get; set; }
    [JsonIgnore] public string Text => Kind == WidgetKind.Static ? Template : LastGood ?? Fallback;

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Name)) Name = "Widget";
        if (!Enum.IsDefined(Kind)) Kind = WidgetKind.Static;
        File ??= "";
        Template ??= "";
        Fallback ??= "N/A";
        if (string.IsNullOrWhiteSpace(Font)) Font = "Segoe UI";
        if (Delimiter is not ("," or ";" or "\t" or "|")) Delimiter = ",";
        Row = Math.Clamp(Row, -1, 100000);
        Size = Math.Clamp(Size, 1, 200);
        Alignment = Math.Clamp(Alignment, 0, 2);
        Glow = Math.Clamp(Glow, 0, 100);
        Opacity = Math.Clamp(Opacity, 0, 100);
        PanelOpacity = Math.Clamp(PanelOpacity, 0, 100);
        Padding = Math.Clamp(Padding, 0, 50);
        static bool Valid(string? c) => c is { Length: 7 } && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit);
        if (!Valid(Color)) Color = "#FFFFFF";
        if (!Valid(PanelColor)) PanelColor = "#101820";
    }
}
