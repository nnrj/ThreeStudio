using System.IO;
using System.Runtime.InteropServices;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio;
using ThreeCore;

internal static class Program
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Render(MainWindow window, string path)
    {
        window.Dispatcher.Invoke(() => {}, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        var surface = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)surface.ActualWidth, (int)surface.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static IEnumerable<T> Below<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); ++i)
        {
            var item = VisualTreeHelper.GetChild(root,i);
            if (item is T found) yield return found;
            foreach (var child in Below<T>(item)) yield return child;
        }
    }

    static void CheckContainers(MainWindow window, string root, string lang)
    {
        var dir = Path.Combine(root,Guid.NewGuid().ToString("N"));
        var sample = ProjectStore.Load(Path.Combine(root,"..","..","Examples","ListMaker"));
        ProjectStore.Save(dir,sample,null);
        window.OpenProject(dir);
        T Find<T>(string name) => (T)window.FindName(name);
        var art = Find<Canvas>("Artboard");
        var inspector = Find<StackPanel>("Inspector");
        var toolbar = Find<WrapPanel>("Toolbar").Children.OfType<Button>().ToArray();
        Project Current() => Wire.Parse(Find<CodeEditor>("Description").Text);
        void Select(string id)
        {
            window.StartWidget(id,new Point(10,10),false,false);
            window.EndDrag();
            window.UpdateLayout();
        }
        void Tool(string key) => Click(Find<StackPanel>("Toolbox").Children.OfType<Button>().Single(b => Equals(b.Tag,key)));
        void Layout(string key) => Click(Find<StackPanel>("LayoutTools").Children.OfType<Button>().Single(b => Equals(b.Tag,key)));
        Grid Frame(string id) => Below<Grid>(art).Single(g => Equals(g.Tag,id));
        void Apply() => Click(inspector.Children.OfType<Button>().First());
        void Page(int index)
        {
            window.UpdateLayout();
            Click(Below<Button>(Frame("tabs")).Single(b => Equals(b.Tag,index)));
            window.UpdateLayout();
        }
        Find<ScrollViewer>("ToolboxScroll").ScrollToBottom();
        Select("tabs");
        Check(art.Children.Count == 1 && Find<StackPanel>("TopBars").Children.Count == 2 &&
              Find<StackPanel>("BottomBars").Children.Count == 1, "automatic bar docking");
        Check(Frame("input").IsVisible && !Frame("output").IsVisible,"initial nested visibility");
        if (lang is "zh-Hans" or "ru") Render(window,Path.Combine(root,"containers-"+lang+".png"));
        window.StartMarquee(new Point(24,265),false,"tabs");
        window.DragTo(new Point(615,316));
        window.EndDrag();
        var peers = inspector.Children.OfType<ComboBox>().Single(c => c.Name == "Reference");
        Check(peers.Items.Count == 2 && peers.Items.Contains("generate") && peers.Items.Contains("skip"),
            "marquee stays within the visible page");
        window.StartWidget("lines",new Point(600,258),false,false,resize:true);
        window.DragTo(new Point(608,265));
        window.DragTo(new Point(612,270));
        window.EndDrag();
        var bigger = Current();
        Check(bigger.Find("lines").Width > 576 && bigger.Find("input").Width == bigger.Find("lines").Width-32,
            "resizing a group stretches its child");
        Click(toolbar[4]);
        Page(1);
        Check(Frame("output").IsVisible && !Frame("input").IsVisible &&
              Current().Find("tabs").Value == 0, "designer only page switch");
        Tool("Button");
        Check(Current().Find("button1") is { Parent:"tabs",Page:1 }, "add to active page");
        var parent = inspector.Children.OfType<ComboBox>().Single(b => b.Name == "Parent");
        parent.SelectedItem = "resultBox";
        Apply();
        Check(Current().Find("button1") is { Parent:"resultBox",Page:0,Y: <= 166 }, "fit inside smaller container");
        Click(toolbar[4]);
        Click(toolbar[4]);
        Select("resultBox");
        Layout("Duplicate");
        Check(Current().Find("outputCopy").Parent == "resultBoxCopy" && Current().Find("resultBoxCopy").Page == 1,
            "duplicate a whole container");
        Click(toolbar[4]);
        Select("lines");
        Layout("Copy");
        Page(1);
        Layout("Paste");
        Check(Current().Find("linesCopy") is { Parent:"tabs",Page:1 } && Current().Find("inputCopy").Parent == "linesCopy",
            "paste a subtree to another tab");
        Click(Find<StackPanel>("InspectorTools").Children.OfType<Button>().First());
        Check(Current().Controls.Count == sample.Controls.Count,"cascade delete");
        Select("tabs");
        inspector.Children.OfType<ComboBox>().Single(b => b.Name == "StartupPage").SelectedIndex = 1;
        Apply();
        Tool("MenuBar");
        Check(Find<StackPanel>("TopBars").Children.Count == 2,"select existing menu");
        var entries = inspector.Children.OfType<TextBox>().Single(b => b.Name == "Entries");
        string newItem = lang == "zh-Hans" ? "帮助>使用指南" : "Help>Index";
        entries.Text += Environment.NewLine+newItem;
        Apply();
        if (lang == "zh-Hans") Render(window,Path.Combine(root,"bar-editor.png"));
        Check(Current().Find("menu").Text.EndsWith("|"+newItem,StringComparison.Ordinal),"edit command list");
        Click(toolbar[2]);
        window.OpenProject(dir);
        window.UpdateLayout();
        Check(ProjectStore.Load(dir).Find("tabs").Value == 1 && Frame("output").IsVisible,"saved startup page");
    }

    static void CheckLayout(MainWindow window, string root, string lang)
    {
        bool zh = lang == "zh-Hans";
        var dir = Path.Combine(root,Guid.NewGuid().ToString("N"));
        var p = Project.Create("Notes","rust",false);
        p.Title = zh ? "Notes  ·  文字便笺" : "Notes";
        p.Height = 280;
        p.Controls = [
            new() { Id="heading", Kind="Label", X=32, Y=16, Width=400, Height=30, Text=zh?"今日备忘":"Today" },
            new() { Id="note", Kind="TextArea", X=32, Y=54, Width=512, Height=140,
                Text=zh?"记录想法，整理待办事项。":"Capture ideas and tasks.", StretchX=true, StretchY=true },
            new() { Id="save", X=32,Y=216, Width=112,Height=36, Text=zh?"保存":"Save" },
            new() { Id="clear", X=168,Y=208, Width=96,Height=30, Text=zh?"清空":"Clear" },
            new() { Id="more", X=432,Y=216, Width=112,Height=36, Text=zh?"选项…":"Options…", TargetForm="Options" }
        ];
        p.Forms = [new() { Id="Options", Title="Options", Width=544, Height=200 }];
        ProjectStore.Save(dir,p,null);
        window.OpenProject(dir);
        T Find<T>(string key) => (T)window.FindName(key);
        var art = Find<Canvas>("Artboard");
        var inspector = Find<StackPanel>("Inspector");
        var toolbar = Find<WrapPanel>("Toolbar").Children.OfType<Button>().ToArray();
        var formTabs = Find<StackPanel>("FormTabs");
        void Tool(string key) => Click(Find<StackPanel>("LayoutTools").Children.OfType<Button>().Single(b => Equals(b.Tag,key)));
        void Context(string key) => art.ContextMenu.Items.OfType<MenuItem>().Single(m => Equals(m.Tag,key))
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Button Arrange(string key) => inspector.Children.OfType<Panel>().SelectMany(p => p.Children.OfType<Button>())
            .Single(b => Equals(b.Tag,key));
        ComboBox Reference() => inspector.Children.OfType<ComboBox>().Single(c => c.Name == "Reference");
        ComboBox Axis(string key) => inspector.Children.OfType<Panel>().SelectMany(p => p.Children.OfType<StackPanel>())
            .SelectMany(p => p.Children.OfType<ComboBox>()).Single(b => b.Name == key);
        Project Current() => Wire.Parse(Find<CodeEditor>("Description").Text);
        void Apply() => Click(inspector.Children.OfType<Button>().First());
        void Select(string id)
        {
            window.StartWidget(id,new Point(20,20),false,false);
            window.EndDrag();
        }

        Select("clear");
        Check(!art.IsMouseCaptured,"scripted gesture leaves the desktop mouse free");
        Context("Layout_formCenterX");
        var centered = Current().Find("clear");
        Check(centered is { X:242,Y:208 }, $"center one button from context menu ({lang} {centered.X},{centered.Y} width={centered.Width} form={Current().Width})");
        Click(toolbar[4]);
        window.StartWidget("clear",new Point(180,220),false,false);
        window.DragTo(new Point(255,229));
        Check(art.Children.OfType<System.Windows.Shapes.Line>().Count(l => l.Visibility == Visibility.Visible) == 2,
            "center of form and top of neighboring button");
        if (zh) Render(window,Path.Combine(root,"guides.png"));
        window.EndDrag();
        var aligned = Current().Find("clear");
        Check(art.Children.Count == 5 && aligned is { X:242, Y:216 },
            $"snap and release guides: {art.Children.Count} visuals, clear = ({aligned.X}, {aligned.Y})");
        Click(toolbar[4]);
        var guides = Find<CheckBox>("Guides");
        foreach (bool enabled in new[] { false,true })
        {
            guides.IsChecked = enabled;
            window.StartWidget("clear",new Point(180,220),false,false);
            window.DragTo(new Point(212,68));
            window.EndDrag();
            Check(Current().Find("clear").Y == (enabled ? 54 : 56),"off-grid alignment takes priority");
            Click(toolbar[4]);
        }
        window.StartWidget("clear",new Point(264,238),false,false,resize:true);
        window.DragTo(new Point(264,251));
        window.EndDrag();
        Check(Current().Find("clear") is { Width:96,Height:44 }, "align resize handle with adjacent bottom edge");
        Click(toolbar[4]);
        window.StartMarquee(new Point(554,268),false);
        window.DragTo(new Point(13,202));
        if (zh) Render(window,Path.Combine(root,"marquee.png"));
        window.EndDrag();
        Check(Reference().Items.Count == 3 && Equals(Reference().SelectedItem,"save"),"reverse marquee");
        window.StartWidget("clear",new Point(),true,false);
        Check(Reference().Items.Count == 2 && !Arrange("spaceX").IsEnabled,"toggle selection");
        window.StartWidget("clear",new Point(),true,false);
        Click(Arrange("size"));
        Click(Arrange("top"));
        Click(Arrange("spaceX"));
        Check(Current().Find("clear") is { X:232,Y:216,Width:112,Height:36 },"align size and equal spacing");
        Click(toolbar[4]);
        Check(Current().Find("clear").X == 168 && Reference().Items.Count == 3,"undo group operation");
        Click(toolbar[5]);
        Axis("anchorY").SelectedIndex = 2;
        Apply();
        Check(Current().Controls.Skip(2).All(c => c.AnchorY == "bottom"), "group anchors");
        if (zh || lang == "ru") Render(window,Path.Combine(root,"arrange-"+lang+".png"));
        Reference().SelectedIndex = 1;
        window.Dispatcher.Invoke(() => {},DispatcherPriority.ApplicationIdle);
        Check(Equals(Reference().SelectedItem,"more"),"change reference control");
        var before = Wire.Describe(Current());
        window.StartWidget("clear",new Point(250,230),false,false);
        window.DragTo(new Point(275,240));
        window.CancelDrag();
        Check(before == Wire.Describe(Current()),"cancel group drag");
        window.StartWidget("clear",new Point(250,230),false,false);
        window.DragTo(new Point(500,600));
        window.EndDrag();
        Check(Current().Find("save") is { X:68,Y:244 } && Current().Find("more") is { X:468,Y:244 },
            "drag group to edge without collapsing spacing");
        Click(toolbar[4]);
        Check(before == Wire.Describe(Current()),"undo group drag");
        Tool("Duplicate");
        Check(art.Children.Count == 8 && Reference().Items.Count == 3 && Current().Find("moreCopy").TargetForm == "Options",
            "duplicate group");
        Click(toolbar[4]);
        Tool("Copy");
        Click((Button)formTabs.Children[1]);
        Tool("Paste");
        var pasted = Current().Form("Options").Controls;
        Check(pasted.Count == 3 && pasted.All(c => c.Y == 164 && c.TargetForm == null),"paste in smaller form");
        Tool("Paste");
        Check(art.Children.Count == 6 && Current().Find("saveCopy2").Y != 164,"paste again");
        Click(Find<StackPanel>("InspectorTools").Children.OfType<Button>().First());
        Check(art.Children.Count == 3,"delete selection");
        Tool("SelectAll");
        Context("Cut");
        Check(art.Children.Count == 0,"cut");
        Click((Button)formTabs.Children[0]);
        Tool("Paste");
        Check(Current().Find("saveCopy").Y == 164 && Reference().Items.Count == 3,"cut retains IDs");
        Click(toolbar[4]);
        Click(toolbar[4]);
        Check(art.Children.Count == 3 && Reference().Items.Count == 3,"undo across forms");
        Click((Button)formTabs.Children[0]);
        Select("more");
        Axis("anchorX").SelectedIndex = 2;
        Apply();
        Check(Current().Find("more").Horizontal == "right","single anchor");
        Click((Button)formTabs.Children[0]);
        var dimensions = inspector.Children.OfType<Grid>().Single().Children.OfType<StackPanel>()
            .SelectMany(g => g.Children.OfType<TextBox>()).ToArray();
        dimensions[0].Text = "680";
        dimensions[1].Text = "320";
        Apply();
        Check(Current().Find("more") is { X:532,Y:256 } && Current().Find("note") is { Width:612, Height:180 },
            "resize in the designer");
        Click(toolbar[2]);
        Check(Wire.Describe(ProjectStore.Load(dir)) == Wire.Describe(Current()),"layout persistence");
    }

    [DllImport("user32",CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32",EntryPoint = "PostMessageW")]
    static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp);
    [DllImport("user32")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    static void CheckDebug(MainWindow window, string root)
    {
        var dir = Path.Combine(root,Guid.NewGuid().ToString("N"));
        var demo = Project.Create("Greeting","rust",true,true);
        demo.Modules = [new() { File = "Greeting.rs", Form = "MainForm", Code = demo.Code }];
        demo.Code = "// on_go is defined in Greeting.rs\n";
        demo.Title = "Test " + Guid.NewGuid().ToString("N");
        demo.Controls.Add(new Widget { Id="menu", Kind="MenuBar", Text="File>New|File>Greeting", Handler="on_go" });
        demo.Form("ResultForm").Title = demo.Title + " Result";
        ProjectStore.Save(dir,demo,null);
        window.OpenProject(dir);
        T Find<T>(string id) => (T)window.FindName(id);
        var actions = Find<WrapPanel>("Toolbar").Children.OfType<Button>().ToArray();
        var output = Find<StackPanel>("OutputActions").Children.OfType<Button>().ToArray();
        void Until(Func<bool> condition,string label)
        {
            var end = DateTime.UtcNow.AddSeconds(45);
            while (!condition())
            {
                window.Dispatcher.Invoke(() => {},DispatcherPriority.ApplicationIdle);
                if (DateTime.UtcNow > end || !actions[11].IsEnabled && !condition())
                    throw new Exception(label + "\n" + Find<TextBox>("Log").Text);
                Thread.Sleep(20);
            }
        }
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
        Click(actions[8]);
        try
        {
            var main = IntPtr.Zero;
            Until(() => IsWindowVisible(main = FindWindow("ThreeUI.Form",demo.Title)), "launch debug app");
            Check(PostMessage(main,0x0111,2001,0), "select menu command");
            Until(() => output[0].IsEnabled, "pause on menu command");
            var watched = Find<StackPanel>("Watches").Children.OfType<StackPanel>()
                .SelectMany(p => p.Children.OfType<TextBlock>()).Select(t => t.Text).ToArray();
            Check(watched.Contains("[1] Greeting") && watched.Any(t => t.EndsWith(" · " + L.T("Hidden"))),
                "debugger shows command index and hidden controls");
            Click(output[0]);
            Until(() => output[0].IsEnabled && Find<TextBlock>("WatchEvent").Text.Contains(L.T("AfterEvent")), "menu result");
            var breakpoint = window.BreakpointMenu().Items.OfType<MenuItem>().Single(i => i.Tag as string == "go");
            breakpoint.IsChecked = true;
            breakpoint.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(window.BreakpointMenu().Items.OfType<MenuItem>().Single(i => i.Tag as string == "go").IsChecked,
                "event breakpoint marked");
            Click(output[1]);
            Check(PostMessage(main,0x0111,2001,0), "skip unselected event");
            Check(PostMessage(main,0x0111,104,0), "send WM_COMMAND");
            Until(() => output[0].IsEnabled, "first pause");
            Check(Find<TextBlock>("WatchEvent").Text.Contains("MainForm.go"), "continue until control breakpoint");
            Check(Find<DockPanel>("WatchPane").IsVisible && Find<CodeEditor>("Source").SelectedText == "on_go" &&
                Find<CodeEditor>("Source").Text.Contains("fn on_go"),
                "watch and event source");
            Click(output[0]);
            Until(() => output[0].IsEnabled && Find<TextBlock>("WatchEvent").Text.Contains(L.T("AfterEvent")), "second pause");
            Check(Find<StackPanel>("Watches").Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<TextBlock>())
                .Any(t => t.Text.Contains("→ Hello, World")), "watch includes changed value");
            Render(window,Path.Combine(root,"watch.png"));
            Click(output[1]);
            Until(() => IsWindowVisible(FindWindow("ThreeUI.Form",demo.Title + " Result")), "show result window");
            Check(PostMessage(main,0x0010,0,0), "close main window");
            Until(() => !actions[11].IsEnabled,"debug process exit");
            Check(!Find<DockPanel>("WatchPane").IsVisible,"restore properties");
            var source = Find<CodeEditor>("Source");
            source.AppendText("\ncompile_error!(\"Check this line\");\n");
            Click(actions[9]);
            Click((Button)Find<StackPanel>("SourceTabs").Children[0]);
            Until(() => !actions[11].IsEnabled,"compile with an invalid extra module");
            Check(Find<Border>("IssueBar").IsVisible && Find<TextBlock>("IssueText").Text.Contains("Greeting.rs") &&
                Find<TextBlock>("IssueText").Text.Contains("Check this line"),
                "source diagnostic");
            Click(Find<Button>("IssueLink"));
            Check(source.SelectedText.Contains("compile_error!"),"jump to the error in the other file");
            Render(window,Path.Combine(root,"diagnostic.png"));
            source.AppendText("// changed");
            Click(Find<Button>("IssueLink"));
            Check(Find<TextBox>("Log").Text.Contains(L.T("RebuildForErrors")),"skip stale diagnostics");
            Console.WriteLine("Cross-module event debug and compiler navigation OK");
        }
        finally
        {
            if (actions[11].IsEnabled) Click(actions[11]);
        }
    }

    sealed class FakeModel : HttpMessageHandler
    {
        public bool Invalid;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
            var messages = body.GetProperty("messages");
            Check(body.GetProperty("model").GetString() == "mock" &&
                messages[0].GetProperty("content").GetString()!.Contains("fn on_go") &&
                messages[1].GetProperty("content").GetString() == "Update caption", "AI request");
            string content = Invalid ? """[{"op":"build.run","args":{}}]"""
                : """[{"op":"form.set","args":{"title":"Reviewed"}},{"op":"form.add","args":{"id":"Prefs"}},{"op":"module.add","args":{"file":"Prefs.rs","form":"Prefs","code":"fn init() {}"}},{"op":"component.set","args":{"id":"go","properties":{"targetForm":"Prefs"}}}]""";
            return new HttpResponseMessage
            {
                Content = JsonContent.Create(new { choices = new[] { new { message = new { content } } } })
            };
        }
    }
    static async Task CheckAssistant()
    {
        var model = new FakeModel();
        using var http = new HttpClient(model);
        var settings = new StudioSettings { Model = "mock", Endpoint = "https://example.invalid/mock" };
        var project = Project.Create("Original","rust",true);
        var edits = await Assistant.Propose(settings,project,"Update caption",CancellationToken.None,http);
        var changed = Operations.Apply(project,edits);
        Check(project.Title == "Original" && project.Forms == null && project.Modules == null &&
            changed.ReadCode("Prefs.rs") == "fn init() {}" && changed.Title == "Reviewed" &&
            changed.Form("Prefs").Title == "Prefs" && changed.Find("go").TargetForm == "Prefs", "proposal preview");
        model.Invalid = true;
        try
        {
            await Assistant.Propose(settings,project,"Update caption",CancellationToken.None,http);
            throw new Exception("Unexpected model command accepted.");
        }
        catch (InvalidDataException e) when (e.Message.Contains("build.run")) { }
        Console.WriteLine("Offline assistant proposal, validation and command filtering OK");
    }

    static void CheckEditor(CodeEditor editor)
    {
        string original = editor.Text;
        foreach (var lang in Languages.All)
        {
            var text = Languages.InitialCode(lang.Id,true);
            var map = new CodeMap(lang.Id,text);
            Check(map.Folds.Count > 0 && map.Tokens.Any(t => t.Style == CodeMap.Kind.Keyword) &&
                map.Tokens.Any(t => t.Style == CodeMap.Kind.Api),lang.Name + " syntax and folds");
        }
        var json = new CodeMap("json","{\n \"controls\": [\n  \"]}\"\n ]\n}");
        Check(json.Folds.Count == 2 && json.Brackets.Count == 4 && json.At(4) == CodeMap.Kind.Property,"JSON delimiters");
        string rust = "fn test() {\r\n    /* }\n    { */ set_text(\"output\", \"中文🙂}\");\n}\r\n";
        editor.LoadFileText(rust);
        Check(editor.Map.Brackets[10] == rust.LastIndexOf('}') && editor.Map.Folds.Count == 2,"ignore quoted brackets");
        Check(editor.Candidates("set_").Contains("set_text") && editor.Candidates("on_").Contains("on_go"),"SDK and project completions");
        editor.Select(0,0);
        editor.ToggleFold();
        Check(editor.Folds.AllFoldings.First().IsFolded && editor.Text == rust,"fold without changing source");
        editor.Reveal(rust.IndexOf("中文",StringComparison.Ordinal),4);
        Check(!editor.Folds.AllFoldings.First().IsFolded && editor.SelectedText == "中文🙂","reveal and preserve surrogate pairs");
        editor.Select(0,rust.Length);
        editor.ToggleComment();
        Check(editor.Text.StartsWith("// fn") && editor.Text.Contains("    // /*"),"line comments");
        editor.Undo();
        Check(editor.Text == rust,"single undo preserves mixed line endings");
        editor.LoadFileText("fn example() ");
        editor.Select(editor.Text.Length,0);
        editor.TextArea.PerformTextInput("{");
        Check(editor.Text.EndsWith("{}") && editor.CaretOffset == editor.Text.Length-1,"paired insertion");
        editor.TextArea.PerformTextInput("\n");
        Check(editor.Text.Replace("\r","").EndsWith("{\n    \n}"),"indent new block");
        editor.LoadFileText("set_te");
        editor.Select(6,0);
        editor.Complete(true);
        var list = editor.Completion?.CompletionList ?? throw new Exception("missing suggestions");
        list.SelectedItem = list.CompletionData.Single(c => c.Text == "set_text");
        list.RequestInsertion(EventArgs.Empty);
        Check(editor.Text == "set_text","complete only prefix");
        editor.LoadFileText(original);
        Console.WriteLine("Source editor syntax, folds, Unicode, undo, indentation and completion OK");
    }

    [STAThread]
    public static void Main(string[] args)
    {
        Environment.SetEnvironmentVariable("THREESTUDIO_UI_TEST","1");
        var cpp = Project.Create("Prototype","cpp",true);
        Check(Languages.HandlerOffset(cpp,"on_go") == cpp.Code.IndexOf("on_go",StringComparison.Ordinal),
            "single-file handler offset");
        cpp.Modules = [new() { File = "Events.cpp", Code = cpp.Code }];
        cpp.Code = "void on_go();\n";
        Check(Languages.FindHandler(cpp,"on_go")?.File == "Events.cpp" && Languages.HandlerOffset(cpp,"on_go") == -1,
            "prefer module definition over a forward declaration");
        var classic = Project.Create("Classic","vb6",true);
        classic.Code = "Attribute VB_Name = \"Main\"\r\nOption Explicit\r\nPrivate Sub ON_GO()\r\n" +
            "    Dim i As Integer ' name.Text\r\n    output.Caption = \"name.Text \"\"As Long\"\"\" & Trim$(Me.NAME.Text)\r\nEnd Sub";
        string generated = Languages.Generate(classic,Tools.Sdk);
        Check(Languages.FindHandler(classic,"on_go")?.Offset == classic.Code.IndexOf("ON_GO",StringComparison.Ordinal) &&
              generated.Contains("Dim i As Short ' name.Text") &&
              generated.Contains("\"name.Text \"\"As Long\"\"\" & Microsoft.VisualBasic.Trim(ClassicItem(\"name\").Text)") &&
              classic.Code.Contains("Me.NAME.Text"),"classic VB preserves literals, comments, code and handler mapping");
        var root = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(root);
        CheckAssistant().GetAwaiter().GetResult();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("/ThreeStudio;component/Theme.xaml", UriKind.Relative) };
        Check(L.Resolve("zh-HK") == "zh-Hant" && L.Resolve("zh-CN") == "zh-Hans" &&
              L.Resolve("ru-RU") == "ru" && L.Resolve("de-DE") == "en","locale resolution");
        foreach (string lang in L.Locales.Skip(1))
        {
            L.Use(lang);
            var window = new MainWindow(new StudioSettings { Locale = lang })
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Top = -20000, Left = -20000,
                Width = lang == "ru" ? 990 : 1330, Height = 820, ShowInTaskbar = false, ShowActivated = false
            };
            window.Show();
            window.Dispatcher.Invoke(() => {}, DispatcherPriority.ApplicationIdle);
            T Find<T>(string name) where T : FrameworkElement => (T)window.FindName(name);
            var art = Find<Canvas>("Artboard");
            var tabs = Find<WrapPanel>("Tabs").Children.OfType<Button>().ToList();
            var tools = Find<StackPanel>("Toolbox").Children.OfType<Button>().ToList();
            Check(art.Children.Count == 6 && tools.Count == Project.Kinds.Length, "sample and toolbox");
            Check(Find<WrapPanel>("Toolbar").ActualHeight <= 36,"single row toolbar " + lang);
            if (lang is "zh-Hans" or "ru") Render(window,Path.Combine(root, lang + ".png"));
            Click(tools[1]);
            Check(art.Children.Count == 7,"button insertion");
            var inspector = Find<StackPanel>("Inspector");
            var entry = inspector.Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<TextBox>()).First();
            entry.Text = "launch";
            Click(inspector.Children.OfType<Button>().First());
            Click(inspector.Children.OfType<Button>().Last());
            var source = Find<CodeEditor>("Source");
            Check(source.Text.Contains("on_launch"), "event stub");
            Click(tabs[2]);
            var json = Find<CodeEditor>("Description");
            var parsed = Wire.Parse(json.Text);
            Check(parsed.Find("launch").Handler == "on_launch", "binding");
            parsed.Title = "Edited form";
            json.Text = Wire.Describe(parsed);
            Click(tabs[0]);
            var caption = Find<TextBlock>("FormCaption");
            Check(caption.Text == parsed.Title, "JSON to form");
            var actions = Find<WrapPanel>("Toolbar").Children.OfType<Button>().ToList();
            Click(actions[4]);
            Check(caption.Text != parsed.Title, "undo");
            Click(actions[5]);
            Check(caption.Text == parsed.Title, "redo");
            if (lang == "en") Render(window,Path.Combine(root,"selection.png"));
            var dir = Path.Combine(root,Guid.NewGuid().ToString("N"));
            var saved = Project.Create("Custom","rust",true);
            ProjectStore.Save(dir,saved,null);
            window.OpenProject(dir);
            Click(tabs[1]);
            Check(source.Text.Contains("fn on_go"),"open persisted Rust form");
            if (lang == "en") CheckEditor(source);
            source.AppendText("\n// saved");
            Click(actions[2]);
            Check(ProjectStore.Load(dir).Code.EndsWith("// saved"),"save external event file");
            Click(Find<Button>("AddFormButton"));
            var formTabs = Find<StackPanel>("FormTabs");
            Check(art.Children.Count == 0 && formTabs.Children.Count == 2, "add form");
            IEnumerable<TextBox> Properties() => inspector.Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<TextBox>());
            Properties().First().Text = "Options";
            Properties().ElementAt(1).Text = "Preferences";
            Click(inspector.Children.OfType<Button>().First());
            Check(caption.Text == "Preferences", "rename secondary form");
            if (lang == "en") File.WriteAllText(Path.Combine(dir,"Options.rs"),"// existing source");
            Click(tabs[1]);
            window.Dispatcher.InvokeAsync(() =>
            {
                var dialog = Application.Current.Windows.OfType<Window>().Single(w => w.Owner == window);
                var buttons = ((DockPanel)dialog.Content).Children.OfType<StackPanel>().Single();
                Click(buttons.Children.OfType<Button>().Single(b => b.IsDefault));
            },DispatcherPriority.ApplicationIdle);
            Click(Find<Button>("AddModuleButton"));
            var files = Find<StackPanel>("SourceTabs");
            Check(files.Children.Count == 2 && source.Text == (lang == "en" ? "// existing source" : "") &&
                !source.CanUndo,"new or existing file and independent editor history");
            source.Text = "// Preferences";
            Click((Button)files.Children[0]);
            Check(source.Text.Contains("fn on_go") && !source.CanUndo,"switch module");
            Click((Button)files.Children[1]);
            Check(source.Text == "// Preferences","restore pending edit");
            Click(tabs[0]);
            Click(tools[1]);
            string originalId = Properties().First().Text;
            Properties().First().Text = "accept";
            var target = inspector.Children.OfType<ComboBox>().Single();
            target.SelectedIndex = 1;
            Click(inspector.Children.OfType<Button>().First());
            Click(actions[4]);
            Check(Properties().First().Text == originalId, "undo keeps renamed control selected");
            Click(actions[5]);
            Check(Properties().First().Text == "accept", "redo keeps renamed control selected");
            Click(Find<StackPanel>("InspectorTools").Children.OfType<Button>().First());
            Check(art.Children.Count == 0, "remove secondary control");
            Click(actions[4]);
            Check(art.Children.Count == 1 && Properties().First().Text == "accept", "undo restores control selection");
            Click(inspector.Children.OfType<Button>().Last());
            Check(source.SelectedText == "on_accept", "secondary event source");
            var events = Find<ComboBox>("EventList");
            Check(events.Items.Count == 3, "both form handlers");
            events.SelectedIndex = 1;
            window.Dispatcher.Invoke(() => {}, DispatcherPriority.ApplicationIdle);
            Check(source.SelectedText == "on_go", "switch event owner");
            Click(Find<Button>("FindCode"));
            var query = Find<TextBox>("Query");
            query.Text = "ON_ACCEPT";
            Check(Find<TextBlock>("FindResult").Text == L.T("NoMatch"),"find in current module only");
            Find<CheckBox>("FindAllSources").IsChecked = true;
            Click(Find<Button>("FindNext"));
            Check(source.SelectedText == "on_accept" && source.Text.Contains("Preferences"),"search all files");
            query.Text = "no-such-handler";
            Check(Find<TextBlock>("FindResult").Text == L.T("NoMatch"),"missing search term");
            query.Text = "fn ";
            Click(Find<Button>("FindPrev"));
            Check(source.SelectedText == "fn ", "reverse search");
            if (lang == "zh-Hans") Render(window,Path.Combine(root,"events.png"));
            Click(tabs[0]);
            Check(art.Children.Count == 6, "active main form");
            target = inspector.Children.OfType<ComboBox>().Single();
            target.SelectedIndex = 1;
            Click(inspector.Children.OfType<Button>().First());
            Click(actions[2]);
            var reloaded = ProjectStore.Load(dir);
            Check(reloaded.FileFor("Options") == "Options.rs" && reloaded.ReadCode("Options.rs").Contains("fn on_accept") &&
                !reloaded.Code.Contains("fn on_accept"), "save per-form source on disk");
            Click(tabs[2]);
            var layout = Wire.Parse(json.Text);
            layout.Title = "Layout with modules";
            json.Text = Wire.Describe(layout);
            Click(tabs[0]);
            Click(actions[2]);
            Check(ProjectStore.Load(dir).ReadCode("Options.rs") == reloaded.ReadCode("Options.rs"),"JSON keeps module contents");
            Check(reloaded.Find("go").TargetForm == "Options" && reloaded.Find("accept").TargetForm == Project.Hide,
                "round trip of click navigation");
            Click((Button)formTabs.Children[1]);
            Check(art.Children.Count == 1 && caption.Text == "Preferences", "form tab");
            Properties().First().Text = "Config";
            Click(inspector.Children.OfType<Button>().First());
            Check(Wire.Parse(json.Text).Find("go").TargetForm == "Config","retarget links");
            Click(actions[4]);
            Check(Wire.Parse(json.Text).Find("go").TargetForm == "Options" && art.Children.Count == 1,"undo rename");
            Click(Find<Button>("AddFormButton"));
            Click(Find<StackPanel>("InspectorTools").Children.OfType<Button>().First());
            Check(formTabs.Children.Count == 2, "remove empty form");
            Click(actions[4]);
            Check(formTabs.Children.Count == 3 && art.Children.Count == 0, "undo form removal");
            Click(actions[5]);
            Check(formTabs.Children.Count == 2, "redo removal");
            Click(actions[2]);
            window.OpenProject(dir);
            Check(formTabs.Children.Count == 2 && art.Children.Count == 6,"load saved multi form");
            if (lang is "ru" or "zh-Hans") Render(window,Path.Combine(root,"forms-" + lang + ".png"));
            if (lang == "zh-Hans")
            {
                CheckDebug(window,root);
                window.OpenProject(Path.Combine(root,"..","..","Examples","LineTidy"));
                Render(window,Path.Combine(root,"line-tidy.png"));
                Click((Button)formTabs.Children[1]);
                Render(window,Path.Combine(root,"options.png"));
                Click(tabs[1]);
                Check(source.Text.Contains("fn on_defaults") && source.Text.Contains("fn options"), "example module");
                Render(window,Path.Combine(root,"modules.png"));
            }
            CheckLayout(window,root,lang);
            CheckContainers(window,root,lang);
            if (lang == "en")
            {
                var workingCopy = Path.Combine(root,Guid.NewGuid().ToString("N"));
                window.OpenSample("ShapeLab",workingCopy);
                Check(File.Exists(Path.Combine(workingCopy,"steps.json")) && File.Exists(Path.Combine(workingCopy,"crystal.obj")),"example assets");
                var output = Find<StackPanel>("OutputActions").Children.OfType<Button>().ToArray();
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
                Click(output.Last());
                var end = DateTime.UtcNow.AddSeconds(60);
                while (actions[11].IsEnabled && DateTime.UtcNow < end)
                {
                    window.Dispatcher.Invoke(() => {},DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(20);
                }
                var log = Find<TextBox>("Log").Text;
                Check(log.Contains(L.T("TestsPassed")),log);
                Console.WriteLine("IDE example copy, embedded model and run tests OK");
            }
            window.Close();
            Console.WriteLine(lang + " OK");
        }
        app.Shutdown();
    }
}
