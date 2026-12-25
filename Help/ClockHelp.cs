namespace DesktopClock;

static class ClockHelp
{
    internal sealed record Topic(string Chapter, string Title, string Body, bool Assistant)
    {
        public override string ToString() => Title;
    }

    static string Read(string name)
    {
        using var stream = typeof(ClockHelp).Assembly.GetManifestResourceStream("DesktopClock.Help." + name + ".md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    internal static readonly string Guide = Read("AI-ASSISTANTS");
    internal static readonly Topic[] Topics = Parse(Read("Manual"), false).Concat(Parse(Guide, true)).ToArray();

    static IEnumerable<Topic> Parse(string source, bool ai)
    {
        foreach (var section in ("\n" + source).Split("\n# ", StringSplitOptions.RemoveEmptyEntries))
        {
            var pages = section.Split("\n## ");
            foreach (var page in pages.Skip(1))
            {
                var lines = page.Split('\n', 2);
                yield return new(pages[0].Trim(), lines[0].Trim(), lines[1].TrimEnd().TrimStart('\n'), ai);
            }
        }
    }

    public static void Attach(Form owner, string title, int x, int y)
    {
        var help = Studio.Button(owner, "Help   F1", x, y, 82, () => Open(owner, title));
        help.AccessibleName = "Help for " + title;
        owner.KeyPreview = true;
        owner.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F1) return;
            e.SuppressKeyPress = true;
            Open(owner, title);
        };
    }

    public static void Section(GroupBox box, Func<string> topic)
    {
        var link = new LinkLabel { Text = "[?]", AutoSize = true, AccessibleName = "Help for this section",
            Location = new(box.Width - 34, 0), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        link.LinkClicked += (_, _) => Open(box.FindForm(), topic());
        box.Controls.Add(link);
    }

    public static void Open(Form? owner, string title)
    {
        var window = Application.OpenForms.OfType<ManualForm>().FirstOrDefault(w => w.Owner == owner);
        if (window == null)
        {
            window = new ManualForm { TopMost = owner?.TopMost ?? false };
            window.Show(owner);
        }
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Navigate(Topics.Single(t => t.Title == title));
        window.Activate();
    }
}
