using System.Drawing.Drawing2D;

namespace DesktopClock;

sealed class TaskView
{
    internal record Hit(RectangleF Box, TaskPanel Panel, TaskWindow[] Windows, int Turn = 0);
    internal List<TaskWindow> Windows = [];
    internal string Screen = "";
    internal readonly List<Hit> Hits = [];
    internal readonly Dictionary<Guid,int> Pages = [];
    internal Point Hover = new(-1,-1);
    internal Hit? At(Point p) => Hits.LastOrDefault(x => x.Box.Contains(p));
    static Color ColorOf(string value)
    {
        if (value is { Length: 7 } && value[0] == '#' && int.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.HexNumber,null,out int rgb))
            return Color.FromArgb(0xff << 24 | rgb);
        return Color.SlateGray;
    }

    internal void Draw(Graphics g, ClockRenderer renderer, ClockSettings settings, bool preview)
    {
        Hits.Clear();
        int slot = 0;
        foreach (var panel in settings.TaskPanels.Where(p => p.Enabled))
        {
            float unit = renderer.UnitsToPixels;
            if (unit <= 0) continue;
            float top = Math.Max(-95,8 - renderer.Origin.Y/unit);
            var auto = new RectangleF(ClockRenderer.LogicalWidth(settings)/2 - 60 + (slot%3-1)*130, top + slot/3*92, 120, 86);
            renderer.Defaults[panel.Key] = auto;
            slot++;
            var logical = settings.Placements.TryGetValue(panel.Key,out var placement) ? placement.Bounds() : auto;
            var box = new RectangleF(renderer.Origin.X + logical.X*unit,renderer.Origin.Y + logical.Y*unit,logical.Width*unit,logical.Height*unit);
            if (box.Width < 1 || box.Height < 1 || !g.IsVisible(box)) continue;
            var groups = preview ? new[] { new[] { new TaskWindow(0,0,"Editor","Editor",Screen,true,false,true) },
                new[] { new TaskWindow(0,0,"Browser","Browser",Screen,true,false,false) } } : panel.Groups(Windows,Screen).ToArray();
            DrawPanel(g,panel,box,groups,preview);
        }
    }

    void DrawPanel(Graphics g, TaskPanel p, RectangleF box, TaskWindow[][] groups, bool preview)
    {
        var state = g.Save();
        g.SetClip(box,CombineMode.Intersect);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = Math.Clamp(p.Layout switch
        {
            TaskLayout.VerticalDock => box.Height/240f,
            TaskLayout.HorizontalDock => Math.Min(box.Height/80f,box.Width/220f),
            _ => box.Width/320f
        }, .12f, 4);
        float pad = p.Padding*scale, gap = p.Gap*scale;
        using var fill = new SolidBrush(Color.FromArgb(255*p.Opacity/100, ColorOf(p.Background)));
        using var path = new GraphicsPath();
        float radius = Math.Min(p.Radius*scale,Math.Min(box.Width,box.Height)/2);
        if (radius > 0) path.AddRoundedRectangle(box,new SizeF(radius,radius)); else path.AddRectangle(box);
        g.FillPath(fill,path);
        if (p.BorderWidth > 0)
        {
            using var pen = new Pen(ColorOf(p.Border),p.BorderWidth*scale*2);
            g.DrawPath(pen,path);
        }
        Hits.Add(new(box,p,[]));
        using var font = new Font(p.Font,p.FontSize*scale,GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = p.Alignment, LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        void Label(string value, RectangleF area)
        {
            if (area.Width <= 0 || area.Height <= 0) return;
            var color = ColorOf(p.Text);
            if (p.Glow > 0)
            {
                fill.Color = Color.FromArgb(p.Glow,color);
                for (int i=0;i<8;i++)
                {
                    var r = area;
                    r.Offset(MathF.Cos(i*MathF.PI/4)*scale,MathF.Sin(i*MathF.PI/4)*scale);
                    g.DrawString(value,font,fill,r,format);
                }
            }
            fill.Color = color;
            g.DrawString(value,font,fill,area,format);
        }
        var body = RectangleF.Inflate(box,-pad,-pad);
        float line = (p.FontSize+10)*scale;
        int cols = p.Layout is TaskLayout.Grid or TaskLayout.HorizontalDock ? p.Columns : 1;
        int rows = p.Layout == TaskLayout.HorizontalDock ? 1 : p.Rows;
        // Treat rows and columns as maxima, keeping tiny or resized entries clickable.
        float minimum = Math.Max(5, (p.FontSize+2)*scale);
        cols = Math.Min(cols,Math.Max(1,(int)((body.Width+gap)/(minimum+gap))));
        rows = Math.Min(rows,Math.Max(1,(int)((body.Height+gap)/(minimum+gap))));
        if (groups.Length > rows*cols)
            rows = Math.Min(rows,Math.Max(1,(int)((body.Height-line+gap)/(minimum+gap))));
        int count = rows*cols;
        int pages = Math.Max(1,(groups.Length+count-1)/count);
        int page = Math.Clamp(Pages.GetValueOrDefault(p.Id),0,pages-1);
        Pages[p.Id] = page;
        if (p.Title.Length > 0 || p.ShowCount)
        {
            Label(p.Title + (p.ShowCount ? $"   {groups.Sum(a => a.Length)}" : ""),new(body.X,body.Y,body.Width,line));
            body.Y += line; body.Height -= line;
        }
        if (pages > 1)
        {
            body.Height -= line;
            for (int i=0;i<2;i++)
            {
                var r = new RectangleF(body.X+i*body.Width/2,body.Bottom,body.Width/2,line);
                Label(i==0 ? $"‹  {page+1}/{pages}" : "Next  ›",r);
                Hits.Add(new(r,p,[],i==0 ? -1 : 1));
            }
        }
        float w = (body.Width+gap)/cols, h = (body.Height+gap)/rows;
        for (int i=0; i<count && i+page*count<groups.Length && w>gap && h>gap; i++)
        {
            var group = groups[i+page*count];
            var item = group[0];
            var rect = new RectangleF(body.X+i%cols*w,body.Y+i/cols*h,w-gap,h-gap);
            Hits.Add(new(rect,p,group));
            fill.Color = ColorOf(rect.Contains(Hover) ? p.Hover : group.Any(x=>x.Active) ? p.Active :
                group.All(x=>x.Minimized) ? p.Minimized : p.Inactive);
            g.FillRectangle(fill,rect);
            bool dock = p.Layout is TaskLayout.HorizontalDock or TaskLayout.VerticalDock;
            float size = Math.Min(p.IconSize*scale,Math.Min(rect.Width,rect.Height)*.9f);
            if (p.Layout != TaskLayout.Text)
            {
                var art = new RectangleF(rect.X+(dock ? (rect.Width-size)/2 : 2*scale),rect.Y+(rect.Height-size)/2,size,size);
                if (item.Icon != null) g.DrawImage(item.Icon,art);
                else if (preview) Label("◆",art);
                rect.X += size+4*scale; rect.Width -= size+4*scale;
            }
            if (!dock) Label(group.Length>1 ? $"{item.App} ({group.Length})" : item.Title,RectangleF.Inflate(rect,-3*scale,0));
        }
        g.Restore(state);
    }
}
