using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    // Looking at a different tab while editing must not change the startup tab.
    readonly Dictionary<string,int> designPages = [];
    readonly Dictionary<string,Canvas> interiors = [];
    int PageOf(Widget w) => w.Kind == "TabControl" ?
        Math.Clamp(designPages.GetValueOrDefault(w.Id,w.Value),0,w.Text.Count(c => c == '|')) : 0;
    Canvas Surface(string? id) => id == null ? Artboard : interiors[id];
    static int BarHeight(Widget bar) => bar.Kind switch { "MenuBar" => 26, "ToolBar" => 36, _ => 24 };

    void RevealSelection()
    {
        if (designPages.Count != 0)
        {
            var tabs = project.AllControls().Where(c => c.Kind == "TabControl").Select(c => c.Id).ToHashSet();
            foreach (string id in designPages.Keys.ToArray()) if (!tabs.Contains(id)) designPages.Remove(id);
        }
        if (selected == null) return;
        var map = ActiveForm.Controls.ToDictionary(c => c.Id);
        for (var c = map[selected]; c.Parent != null; c = map[c.Parent])
            if (map[c.Parent].Kind == "TabControl") designPages[c.Parent] = c.Page;
    }

    void SwitchPage(Widget tabs, int index)
    {
        bool current = selected == tabs.Id;
        Flush();
        string id = current ? selected! : tabs.Id;
        designPages[id] = index;
        selection = [id];
        Render();
        Artboard.Focus();
    }

    UIElement ContainerMock(Widget w)
    {
        var root = new Grid();
        bool tabbed = w.Kind == "TabControl", grouped = w.Kind == "GroupBox";
        root.Children.Add(new Border {
            Background = w.Kind == "Panel" ? ColorOf("Wash") : Brushes.White,
            BorderBrush = ColorOf("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Margin = new Thickness(0,tabbed ? 28 : grouped ? 10 : 0,0,0)
        });
        if (grouped)
            root.Children.Add(new TextBlock { Text = w.Text, Foreground = ColorOf("Muted"), Background = Brushes.White,
                Padding = new Thickness(5,0,5,0), Margin = new Thickness(9,0,8,0), FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left,
                TextTrimming = TextTrimming.CharacterEllipsis });
        if (tabbed)
        {
            var strip = new StackPanel { Orientation = Orientation.Horizontal };
            int page = PageOf(w);
            foreach (var (caption,i) in w.Text.Split('|').Select((s,i) => (s,i)))
            {
                var button = new Button { Content = caption, Tag = i, MinHeight = 26, Padding = new Thickness(12,2,12,2),
                    Background = i == page ? ColorOf("Wash") : Brushes.Transparent, ToolTip = caption,
                    Foreground = ColorOf(i == page ? "Accent" : "Muted"), BorderThickness = new Thickness(0,0,0,2),
                    BorderBrush = i == page ? ColorOf("Accent") : Brushes.Transparent };
                button.Click += (_,_) => Guard(() => SwitchPage(w,i));
                strip.Children.Add(button);
            }
            var header = new ScrollViewer { Content = strip, VerticalAlignment = VerticalAlignment.Top,
                Height = 28, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            header.Loaded += (_,_) => ((Button)strip.Children[page]).BringIntoView();
            header.PreviewMouseWheel += (_,e) => { header.ScrollToHorizontalOffset(header.HorizontalOffset-e.Delta); e.Handled = true; };
            root.Children.Add(header);
        }
        return root;
    }

    void InsertInterior(Grid frame, Widget host)
    {
        var inset = ControlTree.Inner(host);
        var canvas = new Canvas { Tag = host, Margin = new Thickness(inset.X,inset.Y,inset.X,inset.X),
            Background = Brushes.Transparent, ClipToBounds = true };
        // A click in empty space selects the container. Once selected its
        // background drags it. Otherwise a drag draws a marquee in this layer.
        canvas.MouseLeftButtonDown += (_,e) =>
        {
            if (e.Handled || ExtendSelection || e.ClickCount > 1 || selected == host.Id ||
                !ActiveForm.Controls.Any(w => w.Parent == host.Id && w.Page == PageOf(host))) return;
            e.Handled = true;
            Guard(() => StartMarquee(e.GetPosition(Artboard),false,host.Id,capture:true));
        };
        interiors.Add(host.Id,canvas);
        frame.Children.Add(canvas);
    }

    (string? parent,int page,Point? local) InsertionTarget(Point? position)
    {
        if (position is Point pt)
        {
            for (var v = Artboard.InputHitTest(pt) as DependencyObject; v != null && v != Artboard; v = VisualTreeHelper.GetParent(v))
                if (v is Canvas { Tag: Widget host } layer)
                    return (host.Id,PageOf(host),Artboard.TranslatePoint(pt,layer));
        }
        else if (selected != null && tab == 0)
        {
            var current = project.Find(selected);
            if (current.IsContainer) return (current.Id,PageOf(current),null);
            return (current.Parent,current.Page,null);
        }
        return (null,0,position);
    }

    string DefaultCaption(Widget w) => w.Kind switch {
        "TabControl" => T("PageOne")+"|"+T("PageTwo"),
        "MenuBar" => $"{T("MenuFile")}>{T("Open")}|{T("MenuFile")}>{T("Save")}|{T("MenuHelp")}>{T("MenuAbout")}",
        "ToolBar" => T("Open")+"|"+T("Save"),
        "StatusBar" => T("Ready"),
        _ => w.Text == w.Id ? T(w.Kind) : w.Text
    };

    UIElement BarMock(Widget bar)
    {
        bool menu = bar.Kind == "MenuBar";
        var strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5,0,0,0) };
        var labels = bar.Kind == "StatusBar" ? new[] {bar.Text} : bar.Text.Split('|');
        if (menu) labels = labels.Select(item => item.Split('>')[0]).Distinct().ToArray();
        foreach (var label in labels)
        {
            if (label == "-" && bar.Kind == "ToolBar")
                strip.Children.Add(new Border { Background = ColorOf("Line"), Width = 1, Margin = new Thickness(5,7,5,7) });
            else strip.Children.Add(new TextBlock { Text = label, FontSize = 13, Padding = new Thickness(9,0,9,0),
                VerticalAlignment = VerticalAlignment.Center, Foreground = ColorOf(bar.Kind == "StatusBar" ? "Muted" : "Ink") });
        }
        return new Border { Child = strip, Background = menu ? Brushes.White : new SolidColorBrush(Color.FromRgb(246,248,252)),
            BorderBrush = ColorOf("Line"), BorderThickness = bar.Kind == "StatusBar" ? new Thickness(0,1,0,0) : new Thickness(0,0,0,1) };
    }

    void InspectorHint(string text)
    {
        Inspector.Children.Add(new TextBlock { Text = T(text), FontSize = 12, Foreground = ColorOf("Muted"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,3,0,5) });
    }

    void EntryEditor(Widget w, Action changed)
    {
        bool tabs = w.Kind == "TabControl";
        SectionTitle(tabs ? "TabNames" : w.Kind == "MenuBar" ? "MenuEntries" : "ToolEntries");
        var editor = new TextBox { Name = "Entries", Text = w.Text.Replace("|",Environment.NewLine), AcceptsReturn = true,
            MinHeight = 60, MaxHeight = 138, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        Inspector.Children.Add(editor);
        InspectorHint(tabs ? "PageHint" : "EntriesHint");
        string[] Entries() => editor.Text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        fields["text"] = () => JsonValue.Create(string.Join('|',Entries()))!;
        ComboBox? initial = null;
        if (tabs)
        {
            SectionTitle("StartupPage");
            initial = new ComboBox { Name = "StartupPage", ItemsSource = Entries(), SelectedIndex = w.Value };
            initial.SelectionChanged += (_,_) => changed();
            Inspector.Children.Add(initial);
            fields["value"] = () => JsonValue.Create(initial.SelectedIndex)!;
        }
        editor.TextChanged += (_,_) =>
        {
            if (initial != null)
            {
                int value = initial.SelectedIndex;
                initial.ItemsSource = Entries();
                initial.SelectedIndex = Math.Clamp(value,0,initial.Items.Count-1);
            }
            changed();
        };
    }

    void ParentEditor(Widget w, Action changed)
    {
        var excluded = ControlTree.Branch(ActiveForm,[w]).ToHashSet();
        var hosts = ActiveForm.Controls.Where(c => c.IsContainer && !excluded.Contains(c)).ToArray();
        if (hosts.Length == 0) return;
        var names = new[] { formId }.Concat(hosts.Select(c => c.Id)).ToArray();
        SectionTitle("Parent");
        var owner = new ComboBox { Name = "Parent", ItemsSource = names, SelectedIndex = Array.FindIndex(hosts,c => c.Id == w.Parent)+1 };
        Inspector.Children.Add(owner);
        var pages = new ComboBox { Name = "Page", ToolTip = T("Page"), Margin = new Thickness(0,4,0,0) };
        System.Windows.Automation.AutomationProperties.SetName(pages,T("Page"));
        Inspector.Children.Add(pages);
        Widget? Host() => owner.SelectedIndex < 1 ? null : hosts[owner.SelectedIndex-1];
        void Populate()
        {
            var h = Host();
            pages.ItemsSource = h?.Kind == "TabControl" ? h.Text.Split('|') : null;
            pages.Visibility = pages.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (pages.Items.Count > 0) pages.SelectedIndex = w.Parent == h!.Id ? w.Page : PageOf(h);
        }
        Populate();
        owner.SelectionChanged += (_,_) => { Populate(); changed(); };
        pages.SelectionChanged += (_,_) => changed();
        fields["parent"] = () => JsonValue.Create(Host()?.Id ?? "")!;
        fields["page"] = () => JsonValue.Create(Math.Max(0,pages.SelectedIndex))!;
    }
}
