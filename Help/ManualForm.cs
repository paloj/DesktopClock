using System.Runtime.InteropServices;
using static DesktopClock.ClockHelp;

namespace DesktopClock;

sealed class ManualForm : Form
{
    readonly TreeView contents = new() { Dock = DockStyle.Fill, HideSelection = false, BorderStyle = BorderStyle.None };
    readonly TabControl tabs = new() { Bounds = new(8, 52, 257, 513), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom };
    readonly TextBox search = new() { Dock = DockStyle.Top, PlaceholderText = "Search all words…" };
    readonly ListBox results = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    readonly RichTextBox article = new()
    {
        ReadOnly = true, Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.None,
        DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical, HideSelection = false
    };
    readonly Label chapter, title, status;
    readonly Button back, forward;
    readonly HelpDiagram diagram = new() { Dock = DockStyle.Top, Height = 122 };
    readonly List<Topic> history = [];
    readonly Dictionary<Topic, TreeNode> nodes = new();
    readonly Font textFont = new("Segoe UI", 10);
    readonly Font sectionFont = new("Segoe UI", 11, FontStyle.Bold);
    readonly Font codeFont = new("Consolas", 10);
    int position = -1;
    bool navigating;
    internal Topic? Current => position < 0 ? null : history[position];

    internal ManualForm()
    {
        Studio.Dialog(this, "Desktop Clock Help", 950, 612);
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new(925, 485);
        MaximizeBox = true;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        back = Studio.Button(this, "← Back", 8, 9, 79, () => Go(-1));
        forward = Studio.Button(this, "Forward →", 92, 9, 90, () => Go(1));
        Studio.Button(this, "Home", 187, 9, 78, () => Navigate(Topics[0]));
        Studio.Button(this, "AI assistant guide", 277, 9, 148, () => Navigate(Topics.First(t => t.Assistant)), true);
        Studio.Button(this, "Copy topic", 431, 9, 108, () =>
        {
            if (Current != null) Copy("## " + Current.Title + "\n\n" + Current.Body);
        });
        Studio.Button(this, "Copy AI guide", 545, 9, 128, () => Copy(Guide));
        Studio.Button(this, "Save AI guide…", 679, 9, 135, SaveGuide);
        CancelButton = Studio.Button(this, "Close", 860, 9, 80, Close);
        ((Button)CancelButton).Anchor = AnchorStyles.Top | AnchorStyles.Right;

        TabPage Page(string label)
        {
            var page = new TabPage(label) { BackColor = Color.White, Padding = new(5) };
            tabs.TabPages.Add(page);
            return page;
        }
        Page("Contents").Controls.Add(contents);
        foreach (var group in Topics.GroupBy(t => t.Chapter))
        {
            var root = contents.Nodes.Add(group.Key);
            root.ForeColor = Studio.Accent;
            foreach (var topic in group)
            {
                var node = root.Nodes.Add(topic.Title);
                node.Tag = topic;
                nodes.Add(topic, node);
            }
            root.Expand();
        }
        contents.AfterSelect += (_, e) =>
        {
            if (!navigating && e.Node?.Tag is Topic topic) Navigate(topic);
        };
        var index = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false };
        var terms = Topics.ToDictionary(t => t.Title, StringComparer.OrdinalIgnoreCase);
        void Keywords(string title, params string[] aliases)
        {
            foreach (string alias in aliases) terms.Add(alias, terms[title]);
        }
        Keywords("Clock settings", "12-hour and 24-hour time", "Always on top", "Brightness", "Clock size", "Digit glow", "Seconds");
        Keywords("Displays and startup", "Burn-in protection", "Monitor selection", "Start with Windows");
        Keywords("Seven Segment LED", "Aging", "Dim segments", "Dust and scratches", "Fades", "Flicker");
        Keywords("Retro Flip Clock", "Card color", "Flip speed");
        Keywords("Date and weekday", "Calendar font", "Gap", "Weekday");
        Keywords("Snapping and layers", "Alignment", "Grid", "Undo and redo", "Z-order");
        Keywords("Coordinates and scale", "Global scale", "Zoom");
        Keywords("Widget editor", "Fallback", "Insert field", "Opacity", "Padding", "Shrink to fit");
        Keywords("Tray menu and shortcuts", "Ctrl+Alt+K", "Exit", "Keyboard shortcuts", "Show clock");
        Keywords("Back up and restore", "Settings.json");
        Keywords("File updates and errors", "File watcher", "Read error");
        Keywords("Copyable requests", "AI prompts");
        Keywords("When changes are saved", "Apply and Cancel", "Reset defaults");
        index.Items.AddRange(terms.Keys.OrderBy(t => t).ToArray());
        index.SelectedIndexChanged += (_, _) => { if (index.SelectedItem is string key) Navigate(terms[key]); };
        Page("Index").Controls.Add(index);
        var find = Page("Search");
        find.Controls.Add(results);
        find.Controls.Add(search);
        search.TextChanged += (_, _) =>
        {
            var terms = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            results.Items.Clear();
            results.Items.AddRange(Topics.Where(t => terms.All(word =>
                (t.Title + " " + t.Body).Contains(word, StringComparison.OrdinalIgnoreCase))).ToArray());
            status!.Text = $"{results.Items.Count} matching topics. Press Enter to open the first match.";
        };
        search.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && results.Items.Count > 0)
            {
                e.SuppressKeyPress = true;
                results.SelectedIndex = 0;
                results.Focus();
            }
        };
        results.SelectedIndexChanged += (_, _) => { if (results.SelectedItem is Topic t) Navigate(t); };
        Controls.Add(tabs);
        var pagePanel = new Panel { BackColor = Color.White, Bounds = new(274, 52, 666, 513),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, Padding = new(18, 74, 18, 10) };
        Controls.Add(pagePanel);
        chapter = Studio.Label(pagePanel, "", 18, 12, 585);
        title = Studio.Label(pagePanel, "", 18, 34, 585, 34, true);
        pagePanel.Controls.Add(article);
        pagePanel.Controls.Add(diagram);
        status = Studio.Label(this, "", 12, 578, 900, 26);
        status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        tabs.SelectedIndexChanged += (_, _) =>
        {
            if (tabs.SelectedTab == find)
            {
                if (search.Text.Length == 0 && results.Items.Count == 0) results.Items.AddRange(Topics);
                search.Focus();
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyData == (Keys.Control | Keys.F)) { tabs.SelectedTab = find; search.Focus(); search.SelectAll(); }
            else if (e.KeyData == (Keys.Alt | Keys.Left)) Go(-1);
            else if (e.KeyData == (Keys.Alt | Keys.Right)) Go(1);
            else return;
            e.SuppressKeyPress = true;
        };
    }

    void Go(int delta)
    {
        if (position + delta < 0 || position + delta >= history.Count) return;
        position += delta;
        Navigate(history[position]);
    }

    internal void Navigate(Topic topic)
    {
        if (Current != topic)
        {
            history.RemoveRange(position + 1, history.Count - position - 1);
            history.Add(topic);
            position++;
        }
        navigating = true;
        contents.SelectedNode = nodes[topic];
        contents.SelectedNode.EnsureVisible();
        navigating = false;
        back.Enabled = position > 0;
        forward.Enabled = position + 1 < history.Count;
        chapter.Text = topic.Chapter.ToUpperInvariant();
        title.Text = topic.Title;
        diagram.Topic = topic;
        diagram.Invalidate();
        article.Clear();
        foreach (var line in topic.Body.Split('\n'))
        {
            bool heading = line.StartsWith("### ");
            bool code = line.StartsWith("    ");
            article.SelectionFont = heading ? sectionFont : code ? codeFont : textFont;
            article.SelectionColor = heading ? Studio.Accent : code ? Color.FromArgb(0, 93, 79) : Studio.Ink;
            article.AppendText((heading ? line[4..] : code ? "  " + line[4..] : line) + "\n");
        }
        article.Select(0, 0);
        article.ScrollToCaret();
        status.Text = topic.Assistant ? "Copy AI guide includes the complete reference and examples. No personal settings or file contents are included."
            : "Ctrl+F searches all topics.   Alt+Left / Right moves through history.   Esc closes Help.";
    }

    void Copy(string value)
    {
        try { Clipboard.SetText(value.ReplaceLineEndings()); status.Text = "Copied to the clipboard."; }
        catch (ExternalException) { status.Text = "Clipboard busy. Try again or save the guide as a file."; }
    }

    void SaveGuide()
    {
        using var picker = new SaveFileDialog { Filter = "Markdown (*.md)|*.md|Text (*.txt)|*.txt",
            FileName = "DesktopClock-AI-guide.md", OverwritePrompt = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        try { File.WriteAllText(picker.FileName, Guide.ReplaceLineEndings()); status.Text = "Saved " + picker.FileName; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { textFont.Dispose(); sectionFont.Dispose(); codeFont.Dispose(); }
        base.Dispose(disposing);
    }
}
