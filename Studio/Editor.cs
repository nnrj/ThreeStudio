using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    TextBox Editor => tab == 1 ? Source : Description;
    bool pendingCaret;
    void UpdateCaret()
    {
        if (pendingCaret) return;
        pendingCaret = true;
        Dispatcher.InvokeAsync(() =>
        {
            pendingCaret = false;
            CaretPosition.Text = "";
            if (tab is not (1 or 2) || !Editor.IsVisible || Editor.LineCount <= 0) return;
            int position = Editor.CaretIndex;
            int line = Editor.GetLineIndexFromCharacterIndex(position);
            if (line < 0) return;
            int column = position - Editor.GetCharacterIndexFromLineIndex(line) + 1;
            CaretPosition.Text = string.Format(CultureInfo.CurrentCulture,T("LineColumn"),line+1,column);
        },DispatcherPriority.Loaded);
    }

    void SetUpEditor()
    {
        RefreshSource();
        if (tab != 1) return;
        EventList.Items.Clear();
        EventList.Items.Add(new ComboBoxItem { Content = T("JumpEvent") });
        int active = 0;
        foreach (var form in project.Layouts())
        foreach (var c in form.Controls.Where(c => c.Handler != ""))
        {
            var item = new ComboBoxItem { Content = $"{form.Id}  /  {c.Id}    →    {c.Handler}",
                Tag = new TreeTarget(form.Id, c.Id) };
            EventList.Items.Add(item);
            if (c.Id == selected && Languages.FindHandler(project,c.Handler)?.File == sourceFile)
                active = EventList.Items.Count - 1;
        }
        EventList.SelectedIndex = active;
        EventList.IsEnabled = EventList.Items.Count > 1;
    }

    void ChooseEvent(object sender, SelectionChangedEventArgs e)
    {
        if (drawing || EventList.SelectedItem is not ComboBoxItem { Tag: TreeTarget target } || target.ControlId == null) return;
        // Don't rebuild a ComboBox inside its own selection event.
        Dispatcher.InvokeAsync(() =>
        {
            if (tab == 1 && project.Layouts().Any(f => f.Id == target.FormId && f.Controls.Any(c => c.Id == target.ControlId)))
                Guard(() => GoToHandler(target.FormId, target.ControlId));
        },DispatcherPriority.Input);
    }

    void GoToHandler(string owner, string id)
    {
        Flush();
        formId = owner;
        selected = id;
        var control = project.Find(id);
        var location = Languages.FindHandler(project,control.Handler);
        ChangeTab(1,location?.File ?? project.FileFor(owner));
        if (location == null) { Write(T("MissingHandler") + " · " + control.Handler); return; }
        Source.Select(location.Value.Offset,control.Handler.Length);
        Source.ScrollToLine(Math.Max(0,Source.GetLineIndexFromCharacterIndex(location.Value.Offset)-3));
        Source.Focus();
    }

    void ShowFind(object sender, RoutedEventArgs e) => OpenFind();
    void OpenFind(bool allFiles = false)
    {
        string text = Editor.SelectedText;
        bool multi = tab == 1 && project.Modules is { Count: > 0 };
        FindAllSources.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
        FindAllSources.IsChecked = multi && allFiles;
        FindBar.Visibility = Visibility.Visible;
        if (text.Length is > 0 and < 256 && !text.Contains('\n') && !text.Contains('\r')) Query.Text = text;
        Query.Focus();
        Query.SelectAll();
    }
    void CloseFind(object sender, RoutedEventArgs e) => HideFind();
    void HideFind()
    {
        FindBar.Visibility = Visibility.Collapsed;
        Editor.Focus();
    }
    void QueryKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        FindText(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
    }
    void QueryChanged(object sender, TextChangedEventArgs e)
    {
        if (FindBar.IsVisible) FindText(false, true);
    }
    void ChangedSearchScope(object sender, RoutedEventArgs e) => FindText(false,true);
    void FindPrevious(object sender, RoutedEventArgs e) => FindText(true);
    void FindForward(object sender, RoutedEventArgs e) => FindText(false);
    void FindText(bool previous, bool includeCurrent = false)
    {
        string key = Query.Text;
        if (key.Length == 0) { FindResult.Text = ""; return; }
        var editor = Editor;
        string text = editor.Text;
        int boundary = editor.SelectionStart + (previous || includeCurrent ? 0 : editor.SelectionLength);
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        int index = previous ? (boundary == 0 ? -1 : text.LastIndexOf(key,boundary-1,comparison))
                             : text.IndexOf(key,boundary,comparison);
        int Whole(string value) => previous ? value.LastIndexOf(key,comparison) : value.IndexOf(key,comparison);
        if (index < 0 && tab == 1 && FindAllSources.IsChecked == true)
        {
            var files = project.Sources().ToList();
            int start = files.FindIndex(s => s.File == sourceFile);
            for (int step = 1; step < files.Count; step++)
            {
                var other = files[(start + (previous ? -step : step) + files.Count) % files.Count];
                index = Whole(other.Code);
                if (index < 0) continue;
                Flush();
                sourceFile = other.File;
                Render();
                break;
            }
        }
        if (index < 0) index = Whole(text);
        if (index < 0) { FindResult.Text = T("NoMatch"); return; }
        FindResult.Text = "";
        editor.Select(index,key.Length);
        editor.ScrollToLine(Math.Max(0,editor.GetLineIndexFromCharacterIndex(index)-2));
    }
}
