using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    // Keep designer copies separate from Windows text on the clipboard. The
    // snapshots can be pasted repeatedly or into another form in this project.
    sealed record ControlClipboard(Widget[] Items, int Roots, bool Cut);
    ControlClipboard? clipboard;
    readonly Dictionary<string,Button> layoutButtons = [];
    readonly Dictionary<string,MenuItem> layoutMenu = [];

    System.Windows.Shapes.Path DuplicateIcon() => new() {
        Data = Geometry.Parse("M 3,10 H 1 V 1 H 10 V 3 M 5,5 H 14 V 14 H 5 Z M 7,9.5 H 12 M 9.5,7 V 12"),
        Width = 16, Height = 16, Stroke = ColorOf("Muted"), StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round
    };

    void SetUpLayoutTools()
    {
        LayoutTools.Children.Clear();
        layoutButtons.Clear();
        layoutMenu.Clear();
        var menu = new ContextMenu();
        void Add(string key, string glyph, string shortcut, Action action, bool onBar = true)
        {
            if (onBar)
            {
                var button = ActionButton(LayoutTools,glyph,key,shortcut,action);
                button.Tag = key;
                button.Padding = new Thickness(6,4,6,4);
                button.MinHeight = 26;
                button.Foreground = ColorOf("Muted");
                if (key == "Duplicate") button.Content = DuplicateIcon();
                layoutButtons.Add(key,button);
            }
            var item = new MenuItem { Header = T(key), InputGestureText = shortcut, Tag = key,
                Icon = key == "Duplicate" ? DuplicateIcon() : ToolbarIcon(glyph) };
            item.Click += (_,_) => Guard(action);
            layoutMenu.Add(key,item);
            menu.Items.Add(item);
        }
        Add("SelectAll","\uE8B3","Ctrl+A",SelectAllControls);
        menu.Items.Add(new Separator());
        Add("Cut","\uE8C6","Ctrl+X",() => CopyControls(true),false);
        Add("Copy","\uE8C8","Ctrl+C",() => CopyControls(false));
        Add("Paste","\uE77F","Ctrl+V",PasteControls);
        Add("Duplicate","","Ctrl+D",DuplicateControls);
        menu.Items.Add(new Separator());
        foreach (var axis in new[] { "formCenterX", "formCenterY" })
        {
            string key = "Layout_"+axis;
            Add(key,"","",() => ArrangeControls(axis),false);
            layoutMenu[key].Icon = AlignmentIcon(axis == "formCenterX" ? 1 : 4);
        }
        menu.Items.Add(new Separator());
        Add("Delete","\uE74D","Del",DeleteSelected,false);
        Artboard.ContextMenu = menu;
    }

    void RefreshLayoutTools()
    {
        foreach (var (key,item) in layoutMenu)
        {
            item.IsEnabled = key switch {
                "Paste" => clipboard != null,
                "SelectAll" => ActiveForm.Controls.Any(w => !w.IsBar),
                "Duplicate" or "Layout_formCenterX" or "Layout_formCenterY" => selected != null && !project.Find(selected).IsBar,
                _ => selection.Length > 0
            };
            if (layoutButtons.TryGetValue(key,out var button)) button.IsEnabled = item.IsEnabled;
        }
    }

    void CopyControls(bool cut)
    {
        Flush();
        if (selection.Length == 0) return;
        clipboard = new(ControlTree.Branch(ActiveForm,SelectedWidgets()).Select(w => w.Copy()).ToArray(),selection.Length,cut);
        if (cut) DeleteSelected();
        RefreshLayoutTools();
        Artboard.Focus();
    }

    void PasteControls()
    {
        if (clipboard == null) return;
        Flush();
        var candidate = project.Copy();
        var target = selected == null ? null : project.Find(selected);
        if (clipboard.Items[0].IsBar) target = null;
        bool into = target?.IsContainer == true && !clipboard.Items.Take(clipboard.Roots).Any(w => w.Id == selected);
        string? parent = into ? target!.Id : target?.Parent;
        int page = into ? PageOf(target!) : target?.Page ?? 0;
        var inserted = ControlLayout.Paste(candidate,candidate.Form(formId),clipboard.Items,clipboard.Roots,parent,page,clipboard.Cut);
        Commit(candidate,selectIds:inserted.Select(w => w.Id).ToArray());
        if (clipboard.Cut) clipboard = null;
        RefreshLayoutTools();
        Artboard.Focus();
    }

    void DuplicateControls()
    {
        Flush();
        if (selected == null || project.Find(selected).IsBar) return;
        var candidate = Operations.Apply(project,[Operations.Command("layout.copy",new { ids = selection })]);
        var ids = candidate.Form(formId).Controls.Skip(ActiveForm.Controls.Count).Take(selection.Length).Select(w => w.Id).ToArray();
        Commit(candidate,selectIds:ids);
        Artboard.Focus();
    }

    void ArrangeControls(string action)
    {
        Flush();
        Edit("layout.arrange",new { ids = selection,action });
        Artboard.Focus();
    }

    void SectionTitle(string key)
    {
        Inspector.Children.Add(new TextBlock { Text = T(key), Margin = new Thickness(0,11,0,5),
            Foreground = ColorOf("Muted"), FontSize = 12, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap });
    }

    // Consistent alignment diagrams with a blue guide and two filled bars.
    Canvas AlignmentIcon(int index)
    {
        var canvas = new Canvas { Width = 18, Height = 18 };
        bool vertical = index >= 3;
        int reference = index%3;
        void Block(double x, double y, double width, double height, Brush color)
        {
            var rect = new Rectangle { Width = vertical ? height : width, Height = vertical ? width : height, Fill = color };
            Canvas.SetLeft(rect,vertical ? y : x);
            Canvas.SetTop(rect,vertical ? x : y);
            canvas.Children.Add(rect);
        }
        Block(reference*8,0,1.5,18,ColorOf("Accent"));
        Block((16-12)*reference/2+1,3,12,4,ColorOf("Ink"));
        Block((16-8)*reference/2+1,11,8,4,ColorOf("Ink"));
        return canvas;
    }

    void ActionRow(string title, string[] actions, string[]? labels = null)
    {
        SectionTitle(title);
        var row = new UniformGrid { Rows = 1, Columns = actions.Length, Margin = new Thickness(-2,0,-2,0) };
        for (int i = 0; i < actions.Length; ++i)
        {
            string action = actions[i], key = "Layout_" + action;
            var b = new Button { Tag = action, ToolTip = T(key), Margin = new Thickness(2,0,2,0),
                Padding = new Thickness(1,5,1,5), MinHeight = 31, BorderBrush = ColorOf("Line"),
                Background = new SolidColorBrush(Color.FromRgb(247,249,252)),
                Content = labels == null ? AlignmentIcon(i) :
                    new TextBlock { Text = T(labels[i]), FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                IsEnabled = selection.Length >= 3 || action is not ("spaceX" or "spaceY") };
            System.Windows.Automation.AutomationProperties.SetName(b,T(key));
            b.Click += (_,_) => Guard(() => ArrangeControls(action));
            row.Children.Add(b);
        }
        Inspector.Children.Add(row);
    }

    void MultiInspector()
    {
        var count = Caption("\uE8B3",string.Format(T("SelectedCount"),selection.Length),ColorOf("Accent"));
        count.Margin = new Thickness(0,2,0,0);
        Inspector.Children.Add(count);
        SectionTitle("Reference");
        var reference = new ComboBox { Name = "Reference", ItemsSource = selection, SelectedIndex = 0,
            ToolTip = T("ReferenceTip"), MinHeight = 28 };
        reference.SelectionChanged += (_,_) =>
        {
            if (drawing || reference.SelectedItem is not string id || id == selected) return;
            Dispatcher.InvokeAsync(() =>
            {
                if (tab == 0 && selection.Contains(id))
                    Guard(() => SelectControls([id,..selection.Where(s => s != id)]));
            },DispatcherPriority.Input);
        };
        Inspector.Children.Add(reference);
        ActionRow("Align",["left","centerX","right","top","centerY","bottom"]);
        ActionRow("Distribute",["spaceX","spaceY"],["Horizontal","Vertical"]);
        ActionRow("MatchSize",["width","height","size"],["Width","Height","Both"]);
        ActionRow("CenterForm",["formCenterX","formCenterY"],["Horizontal","Vertical"]);
        AnchorEditor(SelectedWidgets());
        var apply = new Button { Content = T("Apply"), Style = (Style)FindResource("Primary"), Margin = new Thickness(0,13,0,8) };
        apply.Click += (_,_) => Guard(CommitProperties);
        Inspector.Children.Add(apply);
    }

    void AnchorEditor(Widget[] controls)
    {
        SectionTitle("Anchors");
        var pair = new UniformGrid { Columns = 2, Margin = new Thickness(-4,0,-4,0) };
        Inspector.Children.Add(pair);
        void Axis(string key, string label, string[] values, Func<Widget,string> read)
        {
            var column = new StackPanel { Margin = new Thickness(4,0,4,0) };
            column.Children.Add(new TextBlock { Text = T(label), FontSize = 12, Foreground = ColorOf("Muted"),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,3) });
            var combo = new ComboBox { Name = key, MinHeight = 28, ToolTip = T("AnchorTip"), Padding = new Thickness(5,4,3,4) };
            System.Windows.Automation.AutomationProperties.SetName(combo,T(label));
            foreach (var value in values) combo.Items.Add(T("Anchor_" + value));
            string original = read(controls[0]);
            bool mixed = controls.Any(c => read(c) != original);
            if (mixed) combo.Items.Add(T("Mixed"));
            int index = mixed ? values.Length : Array.IndexOf(values,original);
            combo.SelectedIndex = index;
            combo.SelectionChanged += (_,_) =>
            {
                if (drawing) return;
                int choice = combo.SelectedIndex;
                if (choice == index || choice < 0 || choice >= values.Length) fields.Remove(key);
                else fields[key] = () => JsonValue.Create(values[choice])!;
                PropsChanged = true;
                UpdateStatus();
            };
            column.Children.Add(combo);
            pair.Children.Add(column);
        }
        Axis("anchorX","Horizontal",["left","center","right","stretch"],c => c.Horizontal);
        Axis("anchorY","Vertical",["top","center","bottom","stretch"],c => c.Vertical);
    }
}
