using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    readonly HashSet<string> eventBreakpoints = [];
    Button breakpointButton = null!;
    static bool CanBreak(Widget c) => c.Handler.Length != 0 || !string.IsNullOrEmpty(c.TargetForm);

    void UpdateBreakpoints()
    {
        eventBreakpoints.IntersectWith(project.AllControls().Where(CanBreak).Select(c => c.Id));
        breakpointButton.IsEnabled = project.AllControls().Any(CanBreak);
        breakpointButton.Foreground = eventBreakpoints.Count == 0 ? ColorOf("Muted") : Brushes.Firebrick;
        breakpointButton.ToolTip = $"{T("Breakpoints")}  ·  Ctrl+F9  ({eventBreakpoints.Count})";
    }

    internal ContextMenu BreakpointMenu()
    {
        var menu = new ContextMenu { PlacementTarget = breakpointButton };
        var reset = new MenuItem { Header = T("BreakAll"), IsChecked = eventBreakpoints.Count == 0 };
        reset.Click += (_,_) =>
        {
            eventBreakpoints.Clear();
            breakNext = true;
            UpdateBreakpoints();
        };
        menu.Items.Add(reset);
        menu.Items.Add(new Separator());
        foreach (var form in project.Layouts())
        foreach (var c in form.Controls.Where(CanBreak))
        {
            var item = new MenuItem { IsCheckable = true, IsChecked = eventBreakpoints.Contains(c.Id),
                Header = new TextBlock { Text = $"{form.Id}.{c.Id}   →   {(c.Handler == "" ? c.TargetForm : c.Handler)}" },
                Tag = c.Id };
            item.Click += (_,_) =>
            {
                if (item.IsChecked) eventBreakpoints.Add(c.Id);
                else eventBreakpoints.Remove(c.Id);
                breakNext = eventBreakpoints.Count == 0;
                UpdateBreakpoints();
            };
            menu.Items.Add(item);
        }
        return menu;
    }

    void ShowBreakpoints()
    {
        if (breakpointButton.IsEnabled) BreakpointMenu().IsOpen = true;
    }

    void ShowWatch(Project snapshot, JsonObject state, JsonObject? before, bool entering)
    {
        string owner = Operations.String(state,"form");
        string id = Operations.String(state,"id");
        string handler = Operations.String(state,"handler");

        // An edit made during the session may no longer correspond to the running
        // executable. Only follow an event when the source is still the one built.
        if (entering && tab is 0 or 1 && !Dirty && Wire.Revision(project) == Wire.Revision(snapshot))
        {
            if (handler.Length != 0) GoToHandler(owner,id);
            else ActivateForm(owner,id);
        }

        WatchEvent.Text = $"{T(entering ? "BeforeEvent" : "AfterEvent")}   ·   {owner}.{id}" +
                          (handler.Length == 0 ? "" : "\n" + handler);
        Watches.Children.Clear();
        var actual = Operations.Obj(state["controls"]);
        var old = before?["controls"];
        var forms = Operations.Obj(state["forms"]);

        // Place changes first, including updates in a different window.
        foreach (var form in snapshot.Layouts()
            .OrderByDescending(f => before != null && (!JsonNode.DeepEquals(before["forms"]?[f.Id], forms[f.Id]) ||
                f.Controls.Any(c => !JsonNode.DeepEquals(old?[c.Id],actual[c.Id]))))
            .ThenByDescending(f => f.Id == owner))
        {
            bool visible = forms[form.Id]!["visible"]!.GetValue<bool>();
            bool changed = before != null && !JsonNode.DeepEquals(before["forms"]?[form.Id],forms[form.Id]);
            var header = new TextBlock {
                Text = form.Id + "   ·   " + T(visible ? "Visible" : "Hidden"), FontWeight = FontWeights.SemiBold,
                Foreground = changed ? Brushes.SeaGreen : ColorOf("Ink"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0,4,0,5)
            };
            Watches.Children.Add(header);
            bool DidChange(Widget w) => old != null && !JsonNode.DeepEquals(old[w.Id],actual[w.Id]);
            foreach (var control in form.Controls.Where(w => w.Kind is not ("Separator" or "Canvas" or "Model3D"))
                .OrderByDescending(DidChange).ThenByDescending(w => w.Id == id))
            {
                string key = control.Id;
                string format(JsonNode? node)
                {
                    var value = Operations.Obj(node);
                    string text = Operations.String(value,"text");
                    if (text.Length > 120) text = text[..120] + "…";
                    text = text.ReplaceLineEndings(" ↵ ");
                    if (control.Kind is "CheckBox" or "RadioButton" or "ComboBox" or "ListBox" or "Slider" or
                        "ProgressBar" or "TabControl" or "MenuBar" or "ToolBar")
                        text = $"[{value["value"]}] {text}";
                    if (value["visible"]?.GetValue<bool>() == false) text += " · " + T("Hidden");
                    if (!value["enabled"]!.GetValue<bool>()) text += " · " + T("Disabled");
                    return text.Length == 0 ? "“”" : text;
                }
                bool difference = DidChange(control);
                var row = new StackPanel { Margin = new Thickness(7,2,5,6) };
                row.Children.Add(new TextBlock { Text = key, FontSize = 12,
                    Foreground = key == id ? ColorOf("Accent") : ColorOf("Muted") });
                if (difference)
                    row.Children.Add(new TextBlock { Text = format(old![key]), Foreground = ColorOf("Muted"), TextWrapping = TextWrapping.Wrap });
                row.Children.Add(new TextBlock {
                    Text = (difference ? "→ " : "") + format(actual[key]), TextWrapping = TextWrapping.Wrap,
                    Foreground = difference ? Brushes.SeaGreen : ColorOf("Ink")
                });
                Watches.Children.Add(row);
            }
        }
        WatchScroll.ScrollToTop();
        PropertiesPane.Visibility = Visibility.Collapsed;
        WatchPane.Visibility = Visibility.Visible;
    }
}
