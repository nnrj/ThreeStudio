using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    string sourceFile = "", loadedSource = "";
    readonly Dictionary<string,(int Caret,double Scroll)> filePositions = [];

    void RefreshSource()
    {
        var text = project.ReadCode(sourceFile);
        if (sourceFile != loadedSource)
        {
            if (loadedSource != "") filePositions[loadedSource] = (Source.CaretIndex,Source.VerticalOffset);
            loadedSource = sourceFile;
            // Never allow native TextBox undo to restore another file's buffer.
            Source.IsUndoEnabled = false;
            Source.Text = text;
            Source.IsUndoEnabled = true;
            var (caret,scroll) = filePositions.GetValueOrDefault(sourceFile);
            Source.CaretIndex = Math.Min(caret,Source.Text.Length);
            Source.ScrollToVerticalOffset(scroll);
        }
        else if (!codeDirty && Source.Text != text) Source.Text = text;
        RefreshErrorLines();

        bool multi = project.Modules is { Count: > 0 };
        SourceName.Text = sourceFile;
        SourceName.Visibility = multi ? Visibility.Collapsed : Visibility.Visible;
        ModuleBar.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
        RemoveModuleButton.IsEnabled = sourceFile != project.SourceFile;
        SourceTabs.Children.Clear();
        if (tab != 1 || !multi) return;
        foreach (var (file,_) in project.Sources())
        {
            bool active = sourceFile == file;
            string? owner = project.Modules?.Find(m => m.File == file)?.Form;
            var button = new Button {
                Content = Caption("\uE943",file), Tag = file, ToolTip = owner == null ? file : $"{file}  ·  {owner}",
                Background = active ? new SolidColorBrush(Color.FromRgb(39,54,78)) : Brushes.Transparent,
                Foreground = active ? Brushes.White : Brushes.LightSteelBlue,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Padding = new Thickness(11,6,11,6), Margin = new Thickness(1,2,0,2)
            };
            if (active)
            {
                button.BorderBrush = new SolidColorBrush(Color.FromRgb(116,160,255));
                button.BorderThickness = new Thickness(0,0,0,2);
                button.Loaded += (_,_) => button.BringIntoView();
            }
            System.Windows.Automation.AutomationProperties.SetName(button,file);
            button.Click += (_,_) => Guard(() => ChangeTab(1,file));
            SourceTabs.Children.Add(button);
        }
    }

    void CycleSource(bool previous)
    {
        var files = project.Sources().Select(s => s.File).ToList();
        if (files.Count < 2) return;
        int index = files.IndexOf(sourceFile);
        ChangeTab(1,files[(index + (previous ? -1 : 1) + files.Count) % files.Count]);
    }

    void AddModuleClick(object sender, RoutedEventArgs e) => Guard(AddModule);
    void AddModule()
    {
        Flush();
        if (Dialogs.NewModule(this, project, formId) is not CodeModule module) return;
        var command = Operations.Command("module.add",new { module.File, module.Form, module.Code });
        var candidate = Operations.Apply(project,[command]);
        if (directory != null && File.Exists(Path.Combine(directory,module.File)))
            ProjectStore.ImportModule(directory,candidate,module.File);
        Commit(candidate,openFile:module.File);
        ChangeTab(1,module.File);
    }

    void RemoveModuleClick(object sender, RoutedEventArgs e) => Guard(() =>
    {
        Flush();
        if (sourceFile == project.SourceFile ||
            MessageBox.Show(this,string.Format(T("ExcludePrompt"),sourceFile),T("RemoveModule"),
                            MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Edit("module.remove",new { file = sourceFile });
        Source.Focus();
    });

    IReadOnlyList<SourceDiagnostic> issues = [];
    Project? builtSources;
    int issueIndex;
    bool visited;

    void ClearIssues()
    {
        issues = [];
        builtSources = null;
        IssueBar.Visibility = Visibility.Collapsed;
        SourceLines.ShowErrors([]);
    }

    void RefreshErrorLines()
    {
        if (builtSources == null) return;
        bool same = !codeDirty && builtSources.Sources().Any(s => s.File == sourceFile && s.Code == Source.Text);
        SourceLines.ShowErrors(same ? issues.Where(i => i.File == sourceFile).Select(i => i.Line) : []);
    }

    void ShowIssues(Project snapshot, IReadOnlyList<SourceDiagnostic> diagnostics)
    {
        issues = diagnostics;
        builtSources = snapshot;
        issueIndex = 0;
        visited = false;
        IssueBar.Visibility = Visibility.Visible;
        DisplayIssue();
        RefreshErrorLines();
    }

    void DisplayIssue()
    {
        var issue = issues[issueIndex];
        IssueCount.Text = $"{T("Error")}  {issueIndex+1}/{issues.Count}";
        IssueText.Text = $"{issue.File}  ·  {string.Format(T("LineColumn"),issue.Line,issue.Column)}    {issue.Message}";
        IssueLink.ToolTip = IssueText.Text;
        IssueNext.IsEnabled = IssuePrev.IsEnabled = issues.Count > 1;
    }

    void OpenIssue(object sender, RoutedEventArgs e) => Guard(() => VisitIssue(0));
    void NextIssue(object sender, RoutedEventArgs e) => Guard(() => VisitIssue(1, true));
    void PreviousIssue(object sender, RoutedEventArgs e) => Guard(() => VisitIssue(-1, true));
    void VisitIssue(int delta, bool arrow = false)
    {
        if (issues.Count == 0 || builtSources == null) return;
        if (visited || arrow || delta < 0) issueIndex = (issueIndex + delta + issues.Count) % issues.Count;
        DisplayIssue();
        visited = true;
        var issue = issues[issueIndex];
        Flush();
        if (!project.Sources().Any(s => s.File == issue.File && s.Code == builtSources.ReadCode(issue.File)))
        {
            Write(T("RebuildForErrors"));
            return;
        }
        ChangeTab(1,issue.File);
        Source.UpdateLayout();
        int line = issue.Line-1;
        if (line >= Source.LineCount) return;
        int start = Source.GetCharacterIndexFromLineIndex(line);
        if (start < 0) return;
        int length = Source.GetLineText(line).TrimEnd('\r','\n').Length;
        int pos = Math.Min(issue.Column-1,length);
        Source.Select(start+pos,pos == 0 ? length : Math.Min(1,length-pos));
        Source.ScrollToLine(Math.Max(0,line-3));
        Source.Focus();
    }
}
