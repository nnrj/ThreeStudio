using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Text.Json.Nodes;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    static readonly string[] Glyphs = ["\uE8D2","\uE8A7","\uE8EC","\uE8C4","\uE73A","\uECCA",
        "\uE70D","\uE8FD","\uE9E9","\uECCA","\uE787","\uE738","\uE790","\uE7B8",
        "\uE739","\uE7F4","\uE8F1","\uE700","\uE9E9","\uE8C4"];
    static string Glyph(string kind) => Glyphs[Array.IndexOf(Project.Kinds, kind)];
    void MakeToolbox()
    {
        for (int i = 0; i < Project.Kinds.Length; i++)
        {
            if (i is 0 or 6 or 12 or 14 or 17)
                Toolbox.Children.Add(new TextBlock { Text = T(i switch {
                        0 => "Common", 6 => "Input", 12 => "Graphics", 14 => "Containers", _ => "Bars" }),
                    Foreground = ColorOf("Muted"), FontWeight = FontWeights.SemiBold, FontSize = 12,
                    Margin = new Thickness(8,13,0,6) });
            string kind = Project.Kinds[i];
            var item = new Button { HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(9,7,4,7),
                Content = Caption(Glyph(kind),T(kind),ColorOf("Accent")), ToolTip = kind, Tag = kind };
            Point start = default;
            item.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(this);
            item.PreviewMouseMove += (_,e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || !item.IsMouseCaptured ||
                    (e.GetPosition(this) - start).Length < SystemParameters.MinimumHorizontalDragDistance) return;
                item.ReleaseMouseCapture();
                DragDrop.DoDragDrop(item, new DataObject("ThreeStudio.Widget",kind), DragDropEffects.Copy);
            };
            item.Click += (_,_) => Guard(() => AddWidget(kind,null));
            Toolbox.Children.Add(item);
        }
    }

    void DragControl(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent("ThreeStudio.Widget") ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }
    void DropControl(object sender, DragEventArgs e)
    {
        if (e.Data.GetData("ThreeStudio.Widget") is string kind && Project.Kinds.Contains(kind))
            Guard(() => AddWidget(kind, e.GetPosition(Artboard)));
        e.Handled = true;
    }
    int GridPoint(double n) => (int)(Snap.IsChecked == true ? Math.Round(n/8) * 8 : Math.Round(n));
    void AddWidget(string kind, Point? at)
    {
        var (parent,page,local) = InsertionTarget(at);
        ChangeTab(0);
        var c = Project.MakeWidget(kind, project.NextId(kind), 16, 16);
        c.Text = DefaultCaption(c);
        if (c.IsBar)
        {
            var existing = ActiveForm.Controls.FirstOrDefault(w => w.Kind == kind);
            if (existing != null) { Select(existing.Id); return; }
        }
        else
        {
            c.Parent = parent;
            c.Page = page;
            var area = ControlTree.Area(ActiveForm,parent);
            c.Width = Math.Min(c.Width,area.Width);
            c.Height = Math.Min(c.Height,area.Height);
            if (c.IsContainer && (ControlTree.Inner(c).Width < 4 || ControlTree.Inner(c).Height < 2))
                throw new LayoutSpaceException();
            if (local is Point pt)
            {
                c.X = Math.Clamp(GridPoint(pt.X),0,area.Width-c.Width);
                c.Y = Math.Clamp(GridPoint(pt.Y),0,area.Height-c.Height);
            }
            else
            {
                var siblings = ActiveForm.Controls.Where(w => ControlTree.Siblings(w,c)).ToArray();
                c.X = c.Y = 0;
                for (int y = Math.Min(16,area.Height-c.Height); y+c.Height <= area.Height; y += 8)
                {
                    bool found = false;
                    for (int x = Math.Min(16,area.Width-c.Width); x+c.Width <= area.Width; x += 8)
                    {
                        var rect = new Rect(x-3,y-3,c.Width+6,c.Height+6);
                        if (siblings.Any(w => rect.IntersectsWith(new Rect(w.X,w.Y,w.Width,w.Height)))) continue;
                        c.X = x; c.Y = y; found = true; break;
                    }
                    if (found) break;
                }
            }
        }
        var command = Operations.Command("component.add",c);
        command["args"]!["form"] = formId;
        var next = Operations.Apply(project, [command]);
        Commit(next, switchTo: new(formId,c.Id));
        Artboard.Focus();
    }

    void AddFormClick(object sender, RoutedEventArgs e) => Guard(AddForm);
    void AddForm()
    {
        ChangeTab(0);
        string id = project.NextFormId();
        Commit(Operations.Apply(project, [Operations.Command("form.add", new { id })]), switchTo: new(id));
        PropertyScroll.ScrollToTop();
        Artboard.Focus();
        Write(T("FormHint"));
    }

    void ActivateForm(string id, string? control = null)
    {
        Flush();
        if (tab != 0)
        {
            tab = 0;
            StyleTabs();
        }
        formId = id;
        selected = control;
        Render();
        PropertyScroll.ScrollToTop();
        Artboard.Focus();
    }

    void DrawFormTabs()
    {
        FormTabs.Children.Clear();
        FormsBar.Visibility = project.Forms is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        if (FormsBar.Visibility != Visibility.Visible) return;
        foreach (var layout in project.Layouts())
        {
            bool current = layout.Id == formId;
            var b = new Button
            {
                Tag = layout.Id, ToolTip = layout.Title, Padding = new Thickness(9,4,9,4),
                Margin = new Thickness(0,0,5,0), Content = Caption(layout == project ? "\uE80F" : "\uE8A1",layout.Id),
                FontSize = 12, FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal,
                Background = current ? Brushes.White : Brushes.Transparent,
                BorderBrush = current ? ColorOf("Line") : Brushes.Transparent,
                Foreground = ColorOf(current ? "Accent" : "Muted")
            };
            System.Windows.Automation.AutomationProperties.SetName(b,layout.Id);
            b.Click += (_,_) => Guard(() => ActivateForm(layout.Id));
            if (current) b.Loaded += (_,_) => b.BringIntoView();
            FormTabs.Children.Add(b);
        }
    }

    void RemoveForm()
    {
        if (formId == Project.Main) return;
        if ((ActiveForm.Controls.Count != 0 || project.AllControls().Any(w => w.TargetForm == formId)) &&
            MessageBox.Show(this, string.Format(T("RemoveFormPrompt"),formId), T("DeleteForm"),
                            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        Commit(Operations.Apply(project, [Operations.Command("form.remove", new { id = formId })]), switchTo: new(Project.Main));
    }

    sealed record TreeTarget(string FormId, string? ControlId = null);
    sealed record SourceTarget(string File);
    void MakeTree()
    {
        Explorer.Items.Clear();
        TreeViewItem Node(string icon, string name, object tag) =>
            new() { Header = Caption(icon,name,ColorOf("Muted")), Tag = tag, Padding = new Thickness(4,3,6,3) };
        var root = Node("\uE8B7",project.Name,"root");
        root.IsExpanded = true;
        Explorer.Items.Add(root);
        var chosen = selection.ToHashSet();
        foreach (var layout in project.Layouts())
        {
            var form = Node(layout == project ? "\uE80F" : "\uE8A1",layout.Id,new TreeTarget(layout.Id,null));
            form.ToolTip = layout.Title;
            form.IsExpanded = formId == layout.Id && selected != null;
            root.Items.Add(form);
            var nodes = new Dictionary<string,TreeViewItem>();
            var pages = layout.Controls.Where(c => c.Kind == "TabControl").ToDictionary(c => c.Id,c => c.Text.Split('|'));
            foreach (var c in ControlTree.Branch(layout,layout.Controls.Where(w => w.Parent == null).ToArray()))
            {
                var child = Node(Glyph(c.Kind),c.Id,new TreeTarget(layout.Id,c.Id));
                nodes.Add(c.Id,child);
                if (c.Parent == null) form.Items.Add(child);
                else
                {
                    var parent = nodes[c.Parent];
                    parent.Items.Add(child);
                    if (pages.TryGetValue(c.Parent,out var titles)) child.ToolTip = titles[c.Page];
                }
                child.IsExpanded = c.IsContainer && form.IsExpanded;
                if (tab == 0 && chosen.Contains(c.Id))
                {
                    if (c.Id == selected) child.IsSelected = true;
                    else { child.Foreground = ColorOf("Accent"); child.Background = ColorOf("Wash"); }
                }
            }
            if (layout.Id == formId && selected == null && tab == 0) form.IsSelected = true;
        }
        foreach (var (file,_) in project.Sources())
        {
            var code = Node("\uE943",file,new SourceTarget(file));
            root.Items.Add(code);
            if (tab == 1 && file == sourceFile) code.IsSelected = true;
        }
        var json = Node("\uE8A5",ProjectStore.FileName,"json");
        root.Items.Add(json);
        if (tab == 2) json.IsSelected = true;
    }

    void SelectNode(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (drawing || e.NewValue is not TreeViewItem node) return;
        Guard(() =>
        {
            switch (node.Tag)
            {
                case SourceTarget code: ChangeTab(1,code.File); break;
                case "json": ChangeTab(2); break;
                case TreeTarget target: ActivateForm(target.FormId,target.ControlId); break;
            }
        });
    }
    void DeleteSelected()
    {
        Flush();
        if (selected == null) { RemoveForm(); return; }
        Edit("layout.remove", new { ids = selection });
        Artboard.Focus();
    }
    void OpenEvent(string id)
    {
        Flush();
        var c = project.Find(id);
        if (c.Event == "") return;
        if (Languages.FindHandler(project,c.Handler) == null) Edit("event.bind",new { id });
        GoToHandler(formId,id);
    }
    void Nudge(Key key, bool fast)
    {
        if (selected == null || project.Find(selected).IsBar) return;
        int d = fast ? 8 : 1;
        int dx = key == Key.Left ? -d : key == Key.Right ? d : 0;
        int dy = key == Key.Up ? -d : key == Key.Down ? d : 0;
        Edit("layout.move",new { ids = selection, dx, dy });
        Artboard.Focus();
    }

    void ZoomChanged(object sender, SelectionChangedEventArgs e) => SetZoom();
    void FitChanged(object sender, SizeChangedEventArgs e) => SetZoom();
    void SetZoom()
    {
        if (Paper == null || Zoom == null || Zoom.SelectedIndex < 0 || Viewport.ActualWidth <= 0) return;
        double fit = Math.Min((Viewport.ActualWidth - 76) / (ActiveForm.Width + 2),
                              (Viewport.ActualHeight - 76) / (ActiveForm.Height + 39 + ActiveForm.Controls.Where(c => c.IsBar).Sum(BarHeight)));
        double[] sizes = [Math.Clamp(fit, .1, 1),.5,.67,.8,1,1.25,1.5];
        double scale = sizes[Zoom.SelectedIndex];
        Paper.LayoutTransform = new ScaleTransform(scale,scale);
    }

    UIElement Mock(Widget w)
    {
        string text = w.Text;
        var fill = new SolidColorBrush(Color.FromRgb(245,247,251));
        var edge = new SolidColorBrush(Color.FromRgb(190,200,215));
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 14 };
        UIElement Box(UIElement child, bool shaded = false) => new Border { BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3), BorderBrush = edge, Background = shaded ? fill : Brushes.White,
            Child = child, Padding = new Thickness(7,1,7,1) };
        switch (w.Kind)
        {
            case "Button":
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.FontWeight = FontWeights.SemiBold;
                return Box(label,true);
            case "CheckBox": return new CheckBox { Content = text, IsChecked = w.Value != 0, VerticalAlignment = VerticalAlignment.Center };
            case "RadioButton": return new RadioButton { Content = text, IsChecked = w.Value != 0, VerticalAlignment = VerticalAlignment.Center };
            case "TextArea":
                label.VerticalAlignment = VerticalAlignment.Top; label.TextWrapping = TextWrapping.Wrap; return Box(label);
            case "TextBox": return Box(label);
            case "ComboBox":
                label.Text = text.Split('|').ElementAtOrDefault(Math.Max(0,w.Value)) + "  ▾";
                return Box(label,true);
            case "ListBox":
                label.Text = text.Replace('|','\n'); label.VerticalAlignment = VerticalAlignment.Top; return Box(label);
            case "ProgressBar": return new ProgressBar { Value = w.Value, Maximum = 100, Foreground = ColorOf("Accent") };
            case "Slider": return new Slider { Value = w.Value, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
            case "DatePicker": label.Text = DateTime.Today.ToShortDateString() + "   ▾"; return Box(label);
            case "Separator": return new Border { VerticalAlignment = VerticalAlignment.Center, Height = 1, Background = edge };
            case "Canvas": case "Model3D":
                label.Text = T(w.Kind);
                label.Foreground = ColorOf("Muted");
                label.HorizontalAlignment = HorizontalAlignment.Center;
                return Box(label,true);
            default: return label;
        }
    }

    readonly Dictionary<string,Grid> visuals = [];
    void DrawForm()
    {
        Artboard.Width = ActiveForm.Width;
        Artboard.Height = ActiveForm.Height;
        FormCaption.Text = ActiveForm.Title;
        SetZoom();
        RevealSelection();
        Artboard.Children.Clear();
        TopBars.Children.Clear();
        BottomBars.Children.Clear();
        interiors.Clear();
        visuals.Clear();
        SelectionInfo.Text = $"{formId}    {ActiveForm.Width} × {ActiveForm.Height}";
        var chosen = selection.ToHashSet();
        RefreshLayoutTools();
        if (selection.Length > 1) SelectionInfo.Text = GroupInfo(SelectedWidgets());
        var roots = ActiveForm.Controls.Where(w => w.Parent == null).OrderBy(w => w.Kind == "MenuBar" ? 0 : 1).ToArray();
        foreach (var w in ControlTree.Branch(ActiveForm,roots))
        {
            var frame = new Grid { Background = Brushes.Transparent, Cursor = w.IsBar ? Cursors.Hand : Cursors.SizeAll,
                ToolTip = w.Id + "  ·  " + T(w.Kind), Tag = w.Id };
            var content = new Border { IsHitTestVisible = w.Kind == "TabControl",
                Child = w.IsBar ? BarMock(w) : w.IsContainer ? ContainerMock(w) : Mock(w),
                ClipToBounds = true, Opacity = w.Enabled ? 1 : .5 };
            frame.Children.Add(content);
            if (w.IsBar)
            {
                frame.Width = ActiveForm.Width;
                frame.Height = BarHeight(w);
                frame.ContextMenu = Artboard.ContextMenu;
                (w.Kind == "StatusBar" ? BottomBars : TopBars).Children.Add(frame);
            }
            else
            {
                Place(frame,w);
                if (w.IsContainer) InsertInterior(frame,w);
                Surface(w.Parent).Children.Add(frame);
                if (w.Parent != null && w.Page != PageOf((Widget)interiors[w.Parent].Tag)) frame.Visibility = Visibility.Collapsed;
            }
            frame.MouseLeftButtonDown += (_,e) =>
            {
                e.Handled = true;
                Guard(() => StartWidget(w.Id,e.GetPosition(Artboard),ExtendSelection,e.ClickCount > 1,capture:true));
            };
            frame.MouseRightButtonDown += (_,e) =>
            {
                e.Handled = true;
                Guard(() => { if (!selection.Contains(w.Id)) Select(w.Id); });
            };
            if (chosen.Contains(w.Id))
            {
                if (selection.Length == 1) SelectionInfo.Text = w.IsBar ? w.Id + "    " + T("DockHint") : LocationText(w);
                Outline(frame,w.Id);
                Panel.SetZIndex(frame,1);
            }
            visuals[w.Id] = frame;
        }
    }
    static string LocationText(Widget c) => $"{c.Id}     X {c.X}   Y {c.Y}      {c.Width} × {c.Height}";
    static void Place(FrameworkElement frame, Widget w)
    {
        Canvas.SetLeft(frame, w.X);
        Canvas.SetTop(frame, w.Y);
        frame.Width = w.Width; frame.Height = w.Height;
    }

    readonly Dictionary<string,Func<JsonNode>> fields = [];
    bool PropsChanged;
    void ShowProperties()
    {
        Inspector.Children.Clear();
        fields.Clear();
        PropsChanged = false;
        Inspector.IsEnabled = tab == 0;
        if (selection.Length > 1)
        {
            MultiInspector();
            return;
        }
        Widget? w = selected == null ? null : project.Find(selected);
        var title = Caption(w == null ? "\uE8A1" : Glyph(w.Kind), w == null ? formId : T(w.Kind) + "  ·  " + w.Id,
            ColorOf("Accent"));
        title.Margin = new Thickness(0,2,0,8);
        Inspector.Children.Add(title);
        void Changed()
        {
            PropsChanged = true;
            UpdateStatus();
        }
        void Field(Panel target, string property, string caption, object value, bool multiline = false)
        {
            var row = new StackPanel { Margin = new Thickness(0,3,0,3) };
            row.Children.Add(new TextBlock { Text = T(caption), Foreground = ColorOf("Muted"), FontSize = 12, Margin = new Thickness(0,0,0,3) });
            var entry = new TextBox { Text = value.ToString() ?? "", AcceptsReturn = multiline, MinHeight = 28, MaxHeight = multiline ? 88 : 32,
                VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden };
            System.Windows.Automation.AutomationProperties.SetName(entry,T(caption));
            entry.TextChanged += (_,_) => Changed();
            entry.PreviewKeyDown += (_,e) =>
            {
                if (e.Key == Key.Enter && !multiline) { e.Handled = true; Guard(CommitProperties); }
            };
            fields[property] = () => value is int ? JsonValue.Create(int.Parse(entry.Text))! : JsonValue.Create(entry.Text)!;
            row.Children.Add(entry);
            target.Children.Add(row);
        }
        void Pair(string left, string right, string first, string second, int a, int b)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            Field(grid,left,first,a);
            Field(grid,right,second,b);
            Grid.SetColumn(grid.Children[1],2);
            Inspector.Children.Add(grid);
        }
        void Flag(string name, string key, bool value)
        {
            var b = new CheckBox { Content = T(key), IsChecked = value, Margin = new Thickness(0,6,0,0) };
            b.Click += (_,_) => Changed();
            fields[name] = () => JsonValue.Create(b.IsChecked == true)!;
            Inspector.Children.Add(b);
        }
        if (w == null)
        {
            if (formId == Project.Main) Field(Inspector,"name","Name",project.Name);
            else Field(Inspector,"id","FormId",formId);
            Field(Inspector,"title","Title",ActiveForm.Title);
            Pair("width","height","Width","Height",ActiveForm.Width,ActiveForm.Height);
            if (formId == Project.Main) Field(Inspector,"version","Version",project.Version);
        }
        else
        {
            Field(Inspector,"id","ID",w.Id);
            if (w.Kind is "MenuBar" or "ToolBar" or "TabControl") EntryEditor(w,Changed);
            else if (w.Kind is not ("Separator" or "Canvas" or "ProgressBar" or "Slider" or "DatePicker" or "Panel"))
                Field(Inspector,"text",w.Kind switch { "Model3D"=>"ModelPath", "ComboBox" or "ListBox"=>"Items", _=>"Text" },
                      w.Text,w.Kind == "TextArea");
            if (w.IsBar)
            {
                InspectorHint("DockHint");
                if (w.Kind != "StatusBar") InspectorHint("BarEventHint");
            }
            else
            {
                Pair("x","y","X","Y",w.X,w.Y);
                Pair("width","height","Width","Height",w.Width,w.Height);
                ParentEditor(w,Changed);
                if (w.IsContainer) InspectorHint("ContainerHint");
            }
            if (w.Kind is "ProgressBar" or "Slider" or "CheckBox" or "RadioButton" or "ComboBox" or "ListBox")
                Field(Inspector,"value","Value",w.Value);
            if (w.Kind == "Model3D")
            {
                var browse = new Button { Content = T("ImportModel"), ToolTip = T("ImportModelTip"),
                    Background = ColorOf("Wash"), Foreground = ColorOf("Accent"), Margin = new Thickness(0,4,0,6) };
                browse.Click += (_,_) => Guard(ImportModel);
                Inspector.Children.Add(browse);
                var modes = new ComboBox { ItemsSource = new[] { T("Wireframe"),T("SolidModel"),T("ModelEdges") },
                    SelectedIndex = w.Value, MinHeight = 28 };
                modes.SelectionChanged += (_,_) => Changed();
                fields["value"] = () => JsonValue.Create(modes.SelectedIndex)!;
                Inspector.Children.Add(modes);
                InspectorHint("OrbitHint");
            }
            if (w.Kind == "Button" && project.Forms is { Count: > 0 })
            {
                Inspector.Children.Add(new TextBlock { Text = T("TargetForm"), Foreground = ColorOf("Muted"),
                    FontSize = 12, Margin = new Thickness(0,5,0,3) });
                var options = new List<string> { "" };
                if (formId != Project.Main) options.Add(Project.Hide);
                options.AddRange(project.Layouts().Where(f => f.Id != formId).Select(f => f.Id));
                var combo = new ComboBox { Name = "TargetForm", MinHeight = 29, ToolTip = T("FormHint"),
                    ItemsSource = options.Select(o => o switch {
                        "" => T("NoAction"), Project.Hide => T("HideThis"), _ => o
                    }).ToArray(), SelectedIndex = options.IndexOf(w.TargetForm ?? "") };
                System.Windows.Automation.AutomationProperties.SetName(combo,T("TargetForm"));
                combo.SelectionChanged += (_,_) => Changed();
                fields["targetForm"] = () => JsonValue.Create(options[combo.SelectedIndex])!;
                Inspector.Children.Add(combo);
            }
            Flag("enabled","Enabled",w.Enabled);
            if (!w.IsBar) AnchorEditor([w]);
        }
        var apply = new Button { Content = T("Apply"), Style = (Style)FindResource("Primary"), Margin = new Thickness(0,13,0,8) };
        apply.Click += (_,_) => Guard(CommitProperties);
        Inspector.Children.Add(apply);
        if (w != null && w.Event != "")
        {
            Field(Inspector,"handler",T("Event") + " · " + T(w.Event),w.Handler);
            var edit = new Button { Content = Caption("\uE943", T("EditEvent")), Margin = new Thickness(0,5,0,0),
                Background = ColorOf("Wash"), Foreground = ColorOf("Accent") };
            edit.Click += (_,_) => Guard(() => { Flush(); if (selected != null) OpenEvent(selected); });
            Inspector.Children.Add(edit);
        }
    }
    void ImportModel()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "3D |*.glb;*.gltf;*.obj", CheckFileExists = true };
        if (picker.ShowDialog(this) != true || !Save(false) || selected == null) return;
        var next = ProjectStore.ImportModel(directory!,project,selected,picker.FileName,diskRevision!);
        diskRevision = Wire.Revision(next);
        Commit(next);
        UpdateStatus("Saved");
    }

    void CommitProperties()
    {
        if (!PropsChanged) return;
        var data = new JsonObject();
        foreach (var (key,read) in fields) data[key] = read();
        if (selection.Length > 1)
        {
            if (data.Count == 0) { ShowProperties(); return; }
            data["ids"] = System.Text.Json.JsonSerializer.SerializeToNode(selection);
            Edit("layout.anchor",data);
        }
        else if (selected == null)
        {
            data["form"] = formId;
            var next = Operations.Apply(project, [Operations.Command("form.set",data)]);
            Commit(next, switchTo: new(data["id"]?.GetValue<string>() ?? formId));
        }
        else
        {
            string id = selected;
            if (data["parent"] is JsonNode chosen)
            {
                string? parent = chosen.GetValue<string>() is { Length: > 0 } name ? name : null;
                if (parent != project.Find(id).Parent)
                {
                    var area = ControlTree.Area(ActiveForm,parent);
                    int maxX = area.Width-data["width"]!.GetValue<int>();
                    int maxY = area.Height-data["height"]!.GetValue<int>();
                    if (maxX < 0 || maxY < 0) throw new LayoutSpaceException();
                    data["x"] = Math.Clamp(data["x"]!.GetValue<int>(),0,maxX);
                    data["y"] = Math.Clamp(data["y"]!.GetValue<int>(),0,maxY);
                }
            }
            var next = Operations.Apply(project, [Operations.Command("component.set", new { id, properties = data })]);
            string nextId = Operations.String(data,"id");
            if (project.Find(id).Kind == "TabControl")
            {
                int oldPage = PageOf(project.Find(id));
                designPages.Remove(id);
                var changed = next.Find(nextId);
                designPages[nextId] = changed.Value != project.Find(id).Value ? changed.Value : oldPage;
            }
            Commit(next, switchTo: new(formId,nextId));
        }
    }
}
