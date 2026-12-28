using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow : Window
{
    readonly StudioSettings settings;
    Project project = Project.Create("HelloApp", "cpp", true);
    string? directory, diskRevision, outDir;
    // Ordered, immutable snapshots. The first ID is the alignment reference.
    string[] selection = [];
    string? selected
    {
        get => selection.FirstOrDefault();
        set => selection = value == null ? [] : [value];
    }
    record EditState(Project Project, string FormId, string[] Selection, string File);
    readonly List<EditState> undo = [], redo = [];
    string formId = Project.Main;
    IFormLayout ActiveForm => project.Form(formId);
    EditState Current => new(project, formId, selection, sourceFile);
    readonly List<Button> tabs = [];
    Button undoButton = null!, redoButton = null!, stopButton = null!, folderButton = null!;
    Button nextButton = null!, continueButton = null!, pauseButton = null!;
    int tab;
    bool drawing, closing, codeDirty;
    string baseJson = "", statusKey = "Ready";
    CancellationTokenSource? running;
    TaskCompletionSource? paused;
    bool breakNext;
    Process? launched;

    public MainWindow(StudioSettings preferences)
    {
        settings = preferences;
        InitializeComponent();
        BuildLabel.Text = StudioVersion.Current + "  ·  Windows x64";
        if (Environment.GetEnvironmentVariable("THREESTUDIO_UI_TEST") == "1")
        {
            ShowActivated = ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Top = -24000;
        }
        Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width * .96));
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height * .94));
        LocalizeSample(project);
        diskRevision = Wire.Revision(project);
        Description.TextChanged += (_, _) => { if (!drawing) UpdateStatus(); };
        Description.Configure("json", []);
        Source.TextArea.Caret.PositionChanged += (_,_) => UpdateCaret();
        Description.TextArea.Caret.PositionChanged += (_,_) => UpdateCaret();
        SetUpActions();
        Render();
        Write(T("Tip"));
    }

    static void LocalizeSample(Project p)
    {
        if (p.Controls.Count == 0) return;
        p.Find("title").Text = T("Greeting");
        p.Find("prompt").Text = T("YourName");
        p.Find("go").Text = T("SayHello");
        if (p.Forms != null)
        {
            p.Form("ResultForm").Title = T("Result");
            p.Find("back").Text = T("Back");
        }
    }

    Brush ColorOf(string key) => (Brush)FindResource(key);

    static TextBlock ToolbarIcon(string glyph, double size = 15) => new()
    {
        Text = glyph, FontSize = size, FontFamily = new FontFamily("Segoe MDL2 Assets"),
        VerticalAlignment = VerticalAlignment.Center
    };

    static StackPanel Caption(string glyph, string caption, Brush? iconBrush = null)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var mark = ToolbarIcon(glyph);
        if (iconBrush != null) mark.Foreground = iconBrush;
        panel.Children.Add(mark);
        if (caption != "") panel.Children.Add(new TextBlock { Text = caption, Margin = new Thickness(7,0,0,0),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return panel;
    }

    Button ActionButton(Panel target, string glyph, string key, string shortcut, Action click, bool label = false)
    {
        var b = new Button { Content = Caption(glyph, label ? T(key) : ""), ToolTip = T(key) + (shortcut == "" ? "" : "  ·  " + shortcut),
            Margin = new Thickness(1,0,1,0), MinHeight = 30 };
        System.Windows.Automation.AutomationProperties.SetName(b,T(key));
        b.Click += (_, _) => Guard(click);
        target.Children.Add(b);
        return b;
    }
    void Divider(Panel panel) => panel.Children.Add(new Border { Width = 1, Background = ColorOf("Line"),
        Margin = new Thickness(8,5,8,5) });

    void SetUpActions()
    {
        foreach (var panel in new Panel[] { Toolbar, EndTools, OutputActions, Tabs, Toolbox, InspectorTools })
            panel.Children.Clear();
        ActionButton(Toolbar, "\uE710", "New", "Ctrl+N", NewProject);
        ActionButton(Toolbar, "\uE8E5", "Open", "Ctrl+O", ChooseProject);
        ActionButton(Toolbar, "\uE74E", "Save", "Ctrl+S", () => Save(false));
        ActionButton(Toolbar, "\uE792", "SaveAs", "Ctrl+Shift+S", () => Save(true));
        Divider(Toolbar);
        undoButton = ActionButton(Toolbar, "\uE7A7", "Undo", "Ctrl+Z", () => History(false));
        redoButton = ActionButton(Toolbar, "\uE7A6", "Redo", "Ctrl+Y", () => History(true));
        Divider(Toolbar);
        ActionButton(Toolbar, "\uE7B3", "Preview", "F4", () => Start("preview"));
        var run = ActionButton(Toolbar, "\uE768", "Run", "F5", () => Start("run"), true);
        run.Background = new SolidColorBrush(Color.FromRgb(21, 128, 93));
        run.Foreground = Brushes.White;
        run.Padding = new Thickness(14,6,14,6);
        ActionButton(Toolbar, "\uEBE8", "Debug", "F9", () => Start("debug"), true);
        ActionButton(Toolbar, "\uE90F", "Build", "F6", () => Start("build"), true);
        var publish = ActionButton(Toolbar, "\uE7B8", "Publish", "F7", ShowPublishMenu, true);
        publish.Name = "PublishAction";
        stopButton = ActionButton(Toolbar, "\uE71A", "Stop", "Shift+F5", Stop);
        examplesButton = ActionButton(EndTools, "\uE736", "Examples", "", Examples, true);
        examplesButton.Foreground = ColorOf("Accent");
        ActionButton(EndTools, "\uE9D9", "Toolchains", "", DiscoverTools);
        ActionButton(EndTools, "\uE713", "Settings", "", Preferences);
        nextButton = ActionButton(OutputActions, "\uE893", "Next", "F10", () => Step(true));
        continueButton = ActionButton(OutputActions, "\uE768", "Continue", "F5", () => Step(false));
        pauseButton = ActionButton(OutputActions, "\uE769", "Pause", "", () => breakNext = true);
        folderButton = ActionButton(OutputActions, "\uE8B7", "Folder", "", () =>
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { outDir! }, UseShellExecute = false }));
        ActionButton(OutputActions, "\uE894", "Clear", "", () => { Log.Clear(); ClearIssues(); });
        breakpointButton = ActionButton(OutputActions, "\uE915", "Breakpoints", "Ctrl+F9", ShowBreakpoints);
        ActionButton(OutputActions, "\uE9D5", "RunTests", "Ctrl+F6", () => Start("test"));
        UpdateBreakpoints();
        tabs.Clear();
        void AddTab(string icon, string key, int index) =>
            tabs.Add(ActionButton(Tabs, icon, key, "", () => ChangeTab(index), true));
        AddTab("\uECAA", "Design", 0);
        AddTab("\uE943", "Code", 1);
        AddTab("\uE8A5", "JSON", 2);
        AddTab("\uE8BD", "Assistant", 3);
        ActionButton(InspectorTools, "\uE74D", "Delete", "Del", DeleteSelected);
        AddFormButton.ToolTip = T("AddForm") + "  ·  Ctrl+Shift+N";
        System.Windows.Automation.AutomationProperties.SetName(AddFormButton, T("AddForm"));
        AddModuleButton.ToolTip = T("AddModule") + "  ·  Ctrl+Shift+M";
        System.Windows.Automation.AutomationProperties.SetName(AddModuleButton,T("AddModule"));
        SetUpLayoutTools();
        MakeToolbox();
        StyleTabs();
        SizeToolbar(Toolbar,null);
    }

    void SizeToolbar(object sender,SizeChangedEventArgs? e)
    {
        // Keep the Run label. The other actions retain localized tooltips and
        // automation names when the horizontal space only fits icons.
        if (Toolbar.ActualWidth <= 0) return;
        foreach (var button in Toolbar.Children.OfType<Button>())
        {
            if (button.Content is not StackPanel panel || panel.Children.Count < 2) continue;
            if (panel.Children[1] is TextBlock label && label.Text != T("Run"))
                label.Visibility = Toolbar.ActualWidth < 715 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    Button examplesButton = null!;
    void Examples()
    {
        var menu = new ContextMenu { PlacementTarget = examplesButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (string name in ProjectStore.Samples)
        {
            var item = new MenuItem { Header = $"{name}   ·   {T("Example" + name)}",
                Padding = new Thickness(8,6,20,6), ToolTip = T("ExampleFolder") };
            item.Click += (_,_) => Guard(() =>
            {
                if (!Confirm()) return;
                var picker = new OpenFolderDialog { Title = T("ExampleFolder") };
                if (picker.ShowDialog(this) == true) OpenSample(name,picker.FolderName);
            });
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    internal void OpenSample(string name,string folder)
    {
        var example = ProjectStore.CreateSample(name,folder);
        Reset(example,folder);
        Write(T("RunTests") + "  ·  Ctrl+F6  ·  " + Path.Combine(folder,"steps.json"));
    }

    void ShowPublishMenu()
    {
        var b = Toolbar.Children.OfType<Button>().First(x => x.Name == "PublishAction");
        var menu = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (string key in new[] { "Zip", "Package" })
        {
            var item = new MenuItem { Header = T(key), Padding = new Thickness(8,6,20,6) };
            item.Click += (_, _) => Guard(() => Start(key.ToLowerInvariant()));
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    void StyleTabs()
    {
        FindBar.Visibility = Visibility.Collapsed;
        CaretPosition.Visibility = tab is 1 or 2 ? Visibility.Visible : Visibility.Collapsed;
        UpdateCaret();
        UIElement[] panes = [Designer, CodePane, JsonPane, AiPane];
        Inspector.IsEnabled = InspectorTools.IsEnabled = tab == 0;
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].Background = i == tab ? ColorOf("Wash") : Brushes.Transparent;
            tabs[i].Foreground = ColorOf(i == tab ? "Accent" : "Muted");
            tabs[i].FontWeight = i == tab ? FontWeights.SemiBold : FontWeights.Normal;
            panes[i].Visibility = i == tab ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    void UpdateStatus(string? key = null)
    {
        if (drawing || !IsLoaded && tabs.Count == 0) return;
        if (key != null) statusKey = key;
        bool unsaved = Dirty;
        Title = $"{project.Name}{(unsaved ? " *" : "")}   ·   ThreeStudio";
        Status.Text = T(statusKey) + "      " + (directory ?? T("Unsaved")) + (unsaved ? "  ●" : "");
        LanguageBadge.ToolTip = Languages.ById(project.Language).Name;
        LanguageBadge.Text = project.Language switch
        {
            "vb6" => "VB6 · BAS", "asm" => "MASM x64", _ => Languages.ById(project.Language).Name
        };
        undoButton.IsEnabled = undo.Count != 0 || codeDirty;
        redoButton.IsEnabled = redo.Count != 0;
        folderButton.IsEnabled = outDir != null;
        nextButton.IsEnabled = continueButton.IsEnabled = paused != null;
        pauseButton.IsEnabled = running != null && paused == null && debugging;
        stopButton.IsEnabled = running != null || launched != null;
        if (paused == null && WatchPane.Visibility == Visibility.Visible)
        {
            WatchPane.Visibility = Visibility.Collapsed;
            PropertiesPane.Visibility = Visibility.Visible;
            Watches.Children.Clear();
        }
        foreach (Button b in InspectorTools.Children)
        {
            b.IsEnabled = selected != null || formId != Project.Main;
            b.ToolTip = T(selected == null && formId != Project.Main ? "DeleteForm" : "Delete") + "  ·  Del";
        }
    }

    bool Dirty => codeDirty || PropsChanged || (tab == 2 && Description.Text != baseJson) || Wire.Revision(project) != diskRevision;
    void Write(string message)
    {
        if (Log.Text.Length > 150000) Log.Clear();
        Log.AppendText(message + Environment.NewLine);
        Log.ScrollToEnd();
    }
    void Fail(Exception error)
    {
        if (Environment.GetEnvironmentVariable("THREESTUDIO_UI_TEST") == "1")
            throw new InvalidOperationException("Designer action failed during automated test.",error);
        UpdateStatus("Error");
        Write(T("Error") + " · " + error.Message);
        MessageBox.Show(this, error.Message, T("Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    bool Guard(Action action)
    {
        try { action(); return true; }
        catch (LayoutSpaceException) { Fail(new InvalidOperationException(T("LayoutSpace"))); return false; }
        catch (Exception e) { Fail(e); return false; }
    }
    void Render(bool keepProps = false)
    {
        drawing = true;
        try
        {
            if (!project.Layouts().Any(f => f.Id == formId)) formId = Project.Main;
            var present = ActiveForm.Controls.Select(c => c.Id).ToHashSet();
            selection = selection.Where(present.Contains).ToArray();
            if (!project.Sources().Any(s => s.File == sourceFile)) sourceFile = project.SourceFile;
            DrawFormTabs();
            DrawForm();
            MakeTree();
            if (!keepProps) ShowProperties();
            SetUpEditor();
            if (tab != 2 || Description.Text == baseJson)
            {
                baseJson = Wire.Describe(project);
                if (Description.Text != baseJson) Description.Text = baseJson;
            }
        }
        finally { drawing = false; }
        UpdateStatus();
    }

    void Commit(Project candidate, bool keepProps = false, TreeTarget? switchTo = null, string? openFile = null,
                string[]? selectIds = null)
    {
        candidate.Validate();
        if (Wire.Revision(candidate) != Wire.Revision(project))
        {
            undo.Add(Current);
            if (undo.Count > 100) undo.RemoveAt(0);
            redo.Clear();
            project = candidate;
            if (switchTo != null) (formId, selected) = switchTo;
            if (selectIds != null) selection = selectIds;
            if (openFile != null) sourceFile = openFile;
        }
        Render(keepProps);
    }
    void Edit(string op, object args, bool keepProps = false) =>
        Commit(Operations.Apply(project, [Operations.Command(op, args)]), keepProps);

    void SourceChanged(object? sender, EventArgs e)
    {
        if (drawing || Source == null) return;
        codeDirty = Source.Text != project.ReadCode(sourceFile);
        RefreshErrorLines();
        UpdateStatus();
    }
    void Flush()
    {
        if (codeDirty)
        {
            var next = project.Copy();
            next.SetCode(sourceFile,Source.Text);
            next.Validate();
            codeDirty = false;
            Commit(next, keepProps: PropsChanged);
        }
        if (tab == 2 && Description.Text != baseJson)
        {
            var next = Wire.Parse(Description.Text);
            if (next.Language != project.Language) throw new InvalidDataException(T("NewProject") + " · " + T("Language"));
            next.Validate();
            next.RestoreSources(project);
            baseJson = Description.Text;
            Commit(next);
        }
        if (PropsChanged) CommitProperties();
    }
    void ApplyJson(object sender, RoutedEventArgs e) => Guard(() => { Flush(); ChangeTab(0); });
    void ChangeTab(int index, string? file = null)
    {
        Flush();
        if (index == 1) sourceFile = file ?? (tab == 0 ? project.FileFor(formId) : sourceFile);
        tab = index;
        StyleTabs();
        Render();
        if (index == 1) Source.Focus();
        if (index == 2) Description.Focus();
        if (index == 3) Prompt.Focus();
    }
    void History(bool forward)
    {
        Flush();
        var source = forward ? redo : undo;
        if (source.Count == 0) return;
        (forward ? undo : redo).Add(Current);
        (project,formId,selection,sourceFile) = source[^1];
        source.RemoveAt(source.Count - 1);
        Render();
    }
    void Reset(Project value, string? path)
    {
        project = value;
        formId = Project.Main;
        sourceFile = value.SourceFile;
        loadedSource = "";
        filePositions.Clear();
        eventBreakpoints.Clear();
        ClearIssues();
        diskRevision = Wire.Revision(value);
        directory = path;
        selected = outDir = null;
        clipboard = null;
        designPages.Clear();
        undo.Clear();
        redo.Clear();
        Log.Clear();
        Prompt.Clear();
        Proposal.Clear();
        ApplyProposal.IsEnabled = false;
        codeDirty = false;
        tab = 0;
        StyleTabs();
        Render();
        UpdateStatus("Ready");
    }

    bool Confirm()
    {
        if (running != null) { Write(T("Stop") + " · Shift+F5"); return false; }
        if (!Dirty) return true;
        return MessageBox.Show(this, T("SavePrompt"), project.Name, MessageBoxButton.YesNoCancel, MessageBoxImage.Question)
            switch { MessageBoxResult.Yes => Save(false), MessageBoxResult.No => true, _ => false };
    }
    void NewProject()
    {
        if (!Confirm()) return;
        if (Dialogs.New(this, project.Language) is Project p)
        {
            LocalizeSample(p);
            Reset(p, null);
            diskRevision = null;
            UpdateStatus();
        }
    }
    void ChooseProject()
    {
        if (!Confirm()) return;
        var dialog = new OpenFileDialog { Filter = "ThreeStudio|project.three", CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) OpenProject(dialog.FileName);
    }
    public void OpenProject(string path) => Guard(() =>
    {
        string dir = ProjectStore.DirectoryFor(path);
        Reset(ProjectStore.Load(dir), dir);
    });

    bool Save(bool copy)
    {
        Flush();
        string? dir = directory;
        if (dir == null || copy)
        {
            var picker = new OpenFolderDialog { Title = T("Choose") };
            if (picker.ShowDialog(this) != true) return false;
            dir = picker.FolderName;
        }
        if (directory != null && !string.Equals(dir,directory,StringComparison.OrdinalIgnoreCase))
        {
            project = ProjectStore.SaveCopy(directory,dir,project);
            undo.Clear();
            redo.Clear();
            Render();
        }
        else if (copy || dir != directory || Wire.Revision(project) != diskRevision)
            ProjectStore.Save(dir, project, dir == directory ? diskRevision : null);
        else if (Wire.Revision(ProjectStore.Load(dir)) != diskRevision)
            throw new IOException(T("Conflict"));
        directory = dir;
        diskRevision = Wire.Revision(project);
        UpdateStatus("Saved");
        return true;
    }
    void SettingsClick(object sender, RoutedEventArgs e) => Guard(Preferences);
    void Preferences()
    {
        Flush();
        if (!Dialogs.Settings(this, settings)) return;
        L.Use(settings.Locale);
        SetUpActions();
        Render();
    }
    async void DiscoverTools()
    {
        try
        {
            var tools = await Task.Run(() => Tools.Discover(settings.Inno, CancellationToken.None));
            foreach (var (name, path) in tools) Write(name + "  →  " + (path ?? "—"));
        }
        catch (Exception error) { Fail(error); }
    }

    bool debugging;
    void Start(string task)
    {
        if (task == "run" && paused != null) { Step(false); return; }
        if (running != null) return;
        if (task == "preview") Flush();
        else if (!Save(false)) return;
        JsonArray? steps = null;
        if (task == "test")
        {
            var path = Path.Combine(directory!,"steps.json");
            if (!File.Exists(path))
            {
                var dialog = new OpenFileDialog { Filter = "ThreeStudio |*.json", InitialDirectory = directory };
                if (dialog.ShowDialog(this) != true) return;
                path = dialog.FileName;
            }
            steps = JsonNode.Parse(File.ReadAllText(path)) as JsonArray;
            if (steps == null || steps.Count == 0) throw new InvalidDataException(T("InvalidTests"));
        }
        Execute(task,steps);
    }
    async void Execute(string task,JsonArray? steps)
    {
        using var cts = new CancellationTokenSource();
        running = cts;
        debugging = task == "debug";
        breakNext = eventBreakpoints.Count == 0;
        string dir = directory ?? Environment.CurrentDirectory;
        var snapshot = project.Copy();
        if (task == "preview")
        {
            try
            {
                UpdateStatus("Preview");
                await Builder.Preview(snapshot,dir,cts.Token,formId);
                UpdateStatus("Ready");
            }
            catch (OperationCanceledException) { UpdateStatus("Stop"); }
            catch (Exception error) { Fail(error); }
            finally { running = null; UpdateStatus(); }
            return;
        }
        UpdateStatus("Build");
        ClearIssues();
        Write($"› {T("Build")}   {snapshot.Name}  ·  {Languages.ById(snapshot.Language).Name}");
        try
        {
            var progress = new Progress<string>(Write);
            var result = await Task.Run(() => Builder.Build(snapshot, dir, task, settings.Inno,
                ((IProgress<string>)progress).Report, cts.Token));
            outDir = Path.GetDirectoryName(Path.GetDirectoryName(result.Exe))!;
            Write(result.Exe);
            if (result.Zip != null) Write(result.Zip);
            if (result.Installer != null) Write(result.Installer);
            if (task == "test")
            {
                UpdateStatus("RunTests");
                await Builder.Test(snapshot,result.Exe,steps!,cts.Token);
                Write($"{T("TestsPassed")}  ·  {steps!.Count}");
            }
            else if (task == "debug")
            {
                Write(T("Debug") + " · F10 / F5");
                UpdateStatus("Debug");
                var before = new Stack<JsonObject?>();
                await Builder.Debug(result.Exe, json => OnEvent(snapshot,json,before), cts.Token);
            }
            else if (task == "run")
            {
                launched = Builder.Start(result.Exe);
                UpdateStatus("Run");
                await launched.WaitForExitAsync(cts.Token);
                if (launched.ExitCode != 0) throw new InvalidOperationException($"Exit {launched.ExitCode}");
            }
            UpdateStatus("Done");
        }
        catch (OperationCanceledException) { UpdateStatus("Stop"); }
        catch (CompilationException error)
        {
            UpdateStatus("Error");
            Write(error.Message);
            ShowIssues(snapshot,error.Diagnostics);
        }
        catch (Exception error) { UpdateStatus("Error"); Write(error.Message); }
        finally
        {
            launched?.Dispose();
            launched = null;
            running = null;
            debugging = false;
            paused = null;
            UpdateStatus();
        }
    }
    Task OnEvent(Project snapshot, string json, Stack<JsonObject?> before)
    {
        Write(json);
        var state = Operations.Obj(JsonNode.Parse(json));
        bool entering = Operations.String(state,"phase") == "before";
        JsonObject? previous = null;
        bool shouldBreak = breakNext || entering && eventBreakpoints.Contains(Operations.String(state,"id"));
        if (entering) before.Push(shouldBreak ? state : null);
        else before.TryPop(out previous);
        if (!shouldBreak) return Task.CompletedTask;
        ShowWatch(snapshot,state,previous,entering);
        paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        UpdateStatus("Paused");
        return paused.Task;
    }
    void Step(bool single)
    {
        breakNext = single;
        paused?.TrySetResult();
        paused = null;
        UpdateStatus("Debug");
    }
    void Stop()
    {
        if (launched is { HasExited: false }) launched.Kill(true);
        running?.Cancel();
        paused?.TrySetCanceled();
    }
    void ClosingStudio(object? sender, CancelEventArgs e)
    {
        if (closing) return;
        if (running != null)
        {
            e.Cancel = true;
            Guard(Stop);
            _ = CloseAfterStop();
            return;
        }
        e.Cancel = true;
        Guard(() => { if (Confirm()) { closing = true; e.Cancel = false; } });
    }
    async Task CloseAfterStop()
    {
        while (running != null) await Task.Delay(40);
        if (!closing) Close();
    }

    void Shortcut(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        bool editing = Keyboard.FocusedElement is TextBox || Source.IsKeyboardFocusWithin || Description.IsKeyboardFocusWithin;
        bool inEditor = tab is 1 or 2;
        if (drag != null)
        {
            if (e.Key == Key.Escape) CancelDrag();
            e.Handled = true;
            return;
        }
        bool designer = tab == 0 && !editing && Keyboard.FocusedElement is not ComboBox;
        Action? action = e.Key switch
        {
            Key.A when designer && ctrl => SelectAllControls,
            Key.C when designer && ctrl => () => CopyControls(false),
            Key.X when designer && ctrl => () => CopyControls(true),
            Key.V when designer && ctrl => PasteControls,
            Key.D when designer && ctrl => DuplicateControls,
            Key.M when ctrl && shift => AddModule,
            Key.Tab when ctrl && tab == 1 => () => CycleSource(shift),
            Key.F8 when issues.Count > 0 => () => VisitIssue(shift ? -1 : 1),
            Key.F when ctrl && inEditor => () => OpenFind(shift),
            Key.Escape when inEditor && FindBar.IsVisible => HideFind,
            Key.F3 when inEditor => () => { if (!FindBar.IsVisible) OpenFind(); FindText(shift); },
            Key.N when ctrl && shift => AddForm,
            Key.N when ctrl => NewProject, Key.O when ctrl => ChooseProject, Key.S when ctrl => () => Save(shift),
            Key.Z when ctrl && !editing => () => History(false), Key.Y when ctrl && !editing => () => History(true),
            Key.F4 => () => Start("preview"),
            Key.F5 when shift => Stop, Key.F5 => () => Start("run"), Key.F6 when ctrl => () => Start("test"), Key.F6 => () => Start("build"),
            Key.F7 => () => Start("package"), Key.F9 when ctrl => ShowBreakpoints,
            Key.F9 => () => Start("debug"), Key.F10 when paused != null => () => Step(true),
            Key.Delete when designer => DeleteSelected,
            Key.Escape when designer => () => Select(null),
            Key.Left or Key.Right or Key.Up or Key.Down when tab == 0 && Artboard.IsKeyboardFocused => () => Nudge(e.Key, shift),
            _ => null
        };
        if (action == null) return;
        e.Handled = true;
        Guard(action);
    }
}
