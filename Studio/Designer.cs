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
        "\uE70D","\uE8FD","\uE9E9","\uECCA","\uE787","\uE738","\uE790","\uE7B8"];
    static string Glyph(string kind) => Glyphs[Array.IndexOf(Project.Kinds, kind)];
    void MakeToolbox()
    {
        for (int i = 0; i < Project.Kinds.Length; i++)
        {
            if (i is 0 or 6 or 12)
                Toolbox.Children.Add(new TextBlock { Text = T(i == 0 ? "Common" : i == 6 ? "Input" : "Graphics"),
                    Foreground = ColorOf("Muted"), FontWeight = FontWeights.SemiBold, FontSize = 12,
                    Margin = new Thickness(8,13,0,6) });
            string kind = Project.Kinds[i];
            var item = new Button { HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(9,7,4,7),
                Content = Caption(Glyph(kind),T(kind),ColorOf("Accent")), ToolTip = kind };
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
        ChangeTab(0);
        var c = Project.MakeWidget(kind, project.NextId(kind), 16, 16);
        c.Width = Math.Min(c.Width, ActiveForm.Width);
        c.Height = Math.Min(c.Height, ActiveForm.Height);
        if (c.Text == c.Id) c.Text = T(kind);
        if (at is Point pt)
        {
            c.X = Math.Clamp(GridPoint(pt.X),0,ActiveForm.Width-c.Width);
            c.Y = Math.Clamp(GridPoint(pt.Y),0,ActiveForm.Height-c.Height);
        }
        else
        {
            c.X = c.Y = 0;
            for (int y = 16; y+c.Height <= ActiveForm.Height; y += 8)
            {
                bool found = false;
                for (int x = 16; x+c.Width <= ActiveForm.Width; x += 8)
                {
                    var area = new Rect(x-3,y-3,c.Width+6,c.Height+6);
                    if (ActiveForm.Controls.Any(w => area.IntersectsWith(new Rect(w.X,w.Y,w.Width,w.Height)))) continue;
                    c.X = x; c.Y = y; found = true; break;
                }
                if (found) break;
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
        foreach (var layout in project.Layouts())
        {
            var form = Node(layout == project ? "\uE80F" : "\uE8A1",layout.Id,new TreeTarget(layout.Id,null));
            form.ToolTip = layout.Title;
            form.IsExpanded = formId == layout.Id && selected != null;
            root.Items.Add(form);
            foreach (var c in layout.Controls)
            {
                var child = Node(Glyph(c.Kind), c.Id, new TreeTarget(layout.Id, c.Id));
                form.Items.Add(child);
                if (c.Id == selected && tab == 0) child.IsSelected = true;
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
    void Select(string? id)
    {
        Flush();
        if (id != selected)
        {
            selected = id;
            Render();
            PropertyScroll.ScrollToTop();
        }
        Artboard.Focus();
    }
    void SelectForm(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled) Guard(() => Select(null));
        e.Handled = true;
    }

    void DeleteSelected()
    {
        Flush();
        if (selected == null) { RemoveForm(); return; }
        Edit("component.remove", new { id = selected });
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
        if (selected == null) return;
        var c = project.Find(selected);
        int d = fast ? 8 : 1;
        int x = Math.Clamp(c.X + (key == Key.Left ? -d : key == Key.Right ? d : 0),0, ActiveForm.Width-c.Width);
        int y = Math.Clamp(c.Y + (key == Key.Up ? -d : key == Key.Down ? d : 0),0, ActiveForm.Height-c.Height);
        Edit("component.set", new { id = c.Id, properties = new { x,y } });
        Artboard.Focus();
    }

    void ZoomChanged(object sender, SelectionChangedEventArgs e) => SetZoom();
    void FitChanged(object sender, SizeChangedEventArgs e) => SetZoom();
    void SetZoom()
    {
        if (Paper == null || Zoom == null || Zoom.SelectedIndex < 0 || Viewport.ActualWidth <= 0) return;
        double fit = Math.Min((Viewport.ActualWidth - 76) / (ActiveForm.Width + 2),
                              (Viewport.ActualHeight - 76) / (ActiveForm.Height + 39));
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
        Artboard.Children.Clear();
        visuals.Clear();
        SelectionInfo.Text = $"{formId}    {ActiveForm.Width} × {ActiveForm.Height}";
        foreach (var w in ActiveForm.Controls)
        {
            var frame = new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeAll, ToolTip = w.Id + "  ·  " + T(w.Kind) };
            var content = new Border { IsHitTestVisible = false, Child = Mock(w), ClipToBounds = true, Opacity = w.Enabled ? 1 : .5 };
            frame.Children.Add(content);
            Place(frame,w);
            frame.MouseLeftButtonDown += (_,e) =>
            {
                e.Handled = true;
                Guard(() =>
                {
                    Select(w.Id);
                    if (e.ClickCount > 1) OpenEvent(w.Id);
                    else BeginMove(w.Id,e,false);
                });
            };
            if (w.Id == selected)
            {
                SelectionInfo.Text = LocationText(w);
                var outline = new Border { BorderBrush = ColorOf("Accent"), BorderThickness = new Thickness(1.5),
                    Margin = new Thickness(-2), IsHitTestVisible = false };
                frame.Children.Add(outline);
                var handle = new Rectangle { Width = 10, Height = 10, Fill = Brushes.White, Stroke = ColorOf("Accent"),
                    StrokeThickness = 2, Cursor = Cursors.SizeNWSE, Margin = new Thickness(0,0,-5,-5),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
                handle.MouseLeftButtonDown += (_,e) =>
                {
                    e.Handled = true;
                    Guard(() => BeginMove(w.Id,e,true));
                };
                frame.Children.Add(handle);
                Panel.SetZIndex(frame,1);
            }
            Artboard.Children.Add(frame);
            visuals.Add(w.Id,frame);
        }
    }
    static string LocationText(Widget c) => $"{c.Id}     X {c.X}   Y {c.Y}      {c.Width} × {c.Height}";
    static void Place(FrameworkElement frame, Widget w)
    {
        Canvas.SetLeft(frame, w.X);
        Canvas.SetTop(frame, w.Y);
        frame.Width = w.Width; frame.Height = w.Height;
    }

    Point origin;
    Widget? dragging;
    bool sizing;
    void BeginMove(string id, MouseButtonEventArgs e, bool resize)
    {
        origin = e.GetPosition(Artboard);
        sizing = resize;
        dragging = project.Find(id).Copy();
        Artboard.CaptureMouse();
    }
    void MoveWidget(object sender, MouseEventArgs e)
    {
        if (dragging == null || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(Artboard) - origin;
        var c = project.Find(dragging.Id);
        if (sizing)
        {
            dragging.Width = Math.Clamp(GridPoint(c.Width+delta.X), 4, ActiveForm.Width-c.X);
            dragging.Height = Math.Clamp(GridPoint(c.Height+delta.Y), 2, ActiveForm.Height-c.Y);
        }
        else
        {
            dragging.X = Math.Clamp(GridPoint(c.X+delta.X), 0, ActiveForm.Width-c.Width);
            dragging.Y = Math.Clamp(GridPoint(c.Y+delta.Y), 0, ActiveForm.Height-c.Height);
        }
        Place(visuals[c.Id],dragging);
        SelectionInfo.Text = LocationText(dragging);
    }
    void FinishMove(object sender, MouseButtonEventArgs e)
    {
        if (dragging is not Widget w) return;
        dragging = null;
        Artboard.ReleaseMouseCapture();
        var c = project.Find(w.Id);
        if ((w.X,w.Y,w.Width,w.Height) == (c.X,c.Y,c.Width,c.Height)) return;
        Guard(() => Edit("component.set", new {id = w.Id, properties = new {w.X,w.Y,w.Width,w.Height}}));
    }
    void LostCapture(object sender, MouseEventArgs e)
    {
        if (dragging == null) return;
        dragging = null;
        DrawForm();
    }

    readonly Dictionary<string,Func<JsonNode>> fields = [];
    bool PropsChanged;
    void ShowProperties()
    {
        Inspector.Children.Clear();
        fields.Clear();
        PropsChanged = false;
        Inspector.IsEnabled = tab == 0;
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
            if (w.Kind is not ("Separator" or "Canvas" or "ProgressBar" or "Slider" or "DatePicker"))
                Field(Inspector,"text",w.Kind switch { "Model3D"=>"ModelPath", "ComboBox" or "ListBox"=>"Items", _=>"Text" },
                      w.Text,w.Kind == "TextArea");
            Pair("x","y","X","Y",w.X,w.Y);
            Pair("width","height","Width","Height",w.Width,w.Height);
            if (w.Kind is "ProgressBar" or "Slider" or "CheckBox" or "RadioButton" or "ComboBox" or "ListBox")
                Field(Inspector,"value","Value",w.Value);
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
            Flag("stretchX","StretchX",w.StretchX);
            Flag("stretchY","StretchY",w.StretchY);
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
    void CommitProperties()
    {
        if (!PropsChanged) return;
        var data = new JsonObject();
        foreach (var (key,read) in fields) data[key] = read();
        if (selected == null)
        {
            data["form"] = formId;
            var next = Operations.Apply(project, [Operations.Command("form.set",data)]);
            Commit(next, switchTo: new(data["id"]?.GetValue<string>() ?? formId));
        }
        else
        {
            string id = selected;
            var next = Operations.Apply(project, [Operations.Command("component.set", new { id, properties = data })]);
            Commit(next, switchTo: new(formId,Operations.String(data,"id")));
        }
    }
}
