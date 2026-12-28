using System.Diagnostics;
using System.Text.Json;
using DesktopClock;

static partial class Tests
{
    static void TaskFixture()
    {
        using var form = new Form { Text = "Clock task fixture", StartPosition = FormStartPosition.Manual,
            Location = new(-16000,-16000), Size = new(250,160) };
        using var timeout = new System.Windows.Forms.Timer { Interval = 20000 };
        timeout.Tick += (_,_) => form.Close();
        timeout.Start();
        Application.Run(form);
    }

    static void TestTasks()
    {
        var p = new TaskPanel { Include = "demo.exe, editor", Exclude = "editor", GroupByApplication = true };
        TaskWindow[] items = [new(1,1,"Demo","A","1",true,false,true),new(2,2,"Demo","B","2",true,true,false),
            new(3,3,"Editor","C","1",true,false,false),new(4,4,"Demo","D","1",false,false,false)];
        Check(p.Groups(items,"1").Single().Length == 2, "Task filters and grouping");
        Check((p with { Monitors = TaskScreens.Selected, Displays = "2" }).Groups(items,"1").Single().Single().Handle == 2,"Selected screen");
        Check((p with { Monitors = TaskScreens.ThisClock, CurrentDesktopOnly = false }).Groups(items,"1").Single().Length == 2,"Desktop filter");
        var options = new ClockSettings { TaskPanels = [p,new()], Placements = new() { [p.Key] = new(0,0,100,80) } };
        var s = SettingsService.Parse(JsonSerializer.Serialize(options));
        Check(!s.Dashboard && s.TaskPanels.Count == 2 && s.Placements.ContainsKey(p.Key) && !ClockBand.Supports(s),"Independent panel settings");
        using var image = new Bitmap(1000,600);
        using var g = Graphics.FromImage(image);
        using var renderer = new ClockRenderer { Tasks = new() { Windows = items.ToList() } };
        foreach (var layout in Enum.GetValues<TaskLayout>())
        {
            s.TaskPanels[0].Layout = layout;
            renderer.Draw(g,image.Size,s,DateTime.Now);
            Check(renderer.Tasks.Hits.Any(x => x.Panel.Id == p.Id && x.Windows.Length == 2),"Task panel draw " + layout);
        }
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(Tests).Assembly.Location);
        start.ArgumentList.Add("--task-fixture");
        using var child = Process.Start(start)!;
        using var clock = new ClockForm(()=>{});
        clock.Initialize();
        var screen = new DisplayInfo("test","test",new(-20000,-20000,1000,600),true);
        bool Until(Func<bool> ready)
        {
            var limit = Stopwatch.StartNew();
            while (!ready() && limit.ElapsedMilliseconds < 4500) { Application.DoEvents(); Thread.Sleep(20); }
            return ready();
        }
        try
        {
            clock.Apply(s,screen);
            TaskWindow Fixture() => clock.Tasks?.Windows.FirstOrDefault(w=>w.Pid == child.Id && w.Title == "Clock task fixture");
            Check(Until(()=>Fixture()!=null),"Native discovery");
            TaskTracker.Command(Fixture()!,6);
            Check(Until(()=>Fixture()?.Minimized == true),"Native minimize event");
            s.TaskPanels[1].Include = Fixture()!.App;
            s.TaskPanels[1].Rows = 30;
            clock.Apply(s with { Dashboard = true, SummonAnimation = new(Enabled:false) },screen,true);
            Check(clock.Summoned && Fixture()!=null,"Summoned tasks");
            bool activated = false;
            clock.TaskActivated += () => activated = true;
            var target = clock.Tasks.Hits.Single(hit=>hit.Windows.Any(w=>w.Pid == child.Id));
            var pos = (int)(target.Box.X+target.Box.Width/2) | ((int)(target.Box.Y+target.Box.Height/2)<<16);
            SendMessage(clock.Handle,0x201,1,pos);
            SendMessage(clock.Handle,0x202,0,pos);
            Check(activated,$"Click summoned task {target.Box} {clock.Tasks.At(new(pos & 65535,pos >> 16))?.Windows.Length}");
            Check(Until(()=>Fixture()?.Minimized == false),"Native restore");
            TaskTracker.Command(Fixture()!,0);
            Check(Until(()=>child.HasExited && Fixture()==null),"Native close and removal");
            clock.Apply(s, null);
            Check(clock.Tasks == null,"Task teardown");
        }
        finally { if (!child.HasExited) child.Kill(); }
        var profile = new ClockSettings();
        using var context = new ClockApplicationContext(profile,_=>{},()=>[screen]);
        using var settings = context.CreateSettings();
        settings.StartPosition = FormStartPosition.Manual;
        settings.Location = new(-16000,-16000);
        settings.Show();
        settings.BeginInvoke(() =>
        {
            var manager = Application.OpenForms.Cast<Form>().Single(f=>f.Text == "Task panels");
            var buttons = manager.Controls.OfType<Button>();
            buttons.Single(b=>b.Text == "+ Add").PerformClick();
            buttons.Single(b=>b.Text == "Save").PerformClick();
        });
        settings.Controls.OfType<Button>().Single(b=>b.Text == "Tasks…").PerformClick();
        Check(profile.TaskPanels.Count == 1 && !profile.Dashboard,"Settings task manager");
        using var layoutEditor = new PlacementForm(profile,screen.Bounds.Size,_=>{});
        layoutEditor.Show();
        Application.DoEvents();
        var parts = layoutEditor.Controls.OfType<ListBox>().Single();
        parts.SelectedItem = profile.TaskPanels[0].Key;
        Check(parts.SelectedIndex >= 0 && (string)parts.SelectedItem == profile.TaskPanels[0].Key,"Layout task selection");
        layoutEditor.Close();
        settings.Close();
        Console.WriteLine("Passed native task panels");
    }
}
