using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Indentation;
using ICSharpCode.AvalonEdit.Rendering;
using ThreeCore;

namespace Studio;

public sealed class CodeEditor : TextEditor
{
    static SolidColorBrush Ink(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
        brush.Freeze();
        return brush;
    }

    internal FoldingManager Folds { get; }
    internal CodeMap Map { get; private set; } = new("cpp","");
    internal HashSet<int> Errors { get; private set; } = [];
    readonly DispatcherTimer analysis = new() { Interval = TimeSpan.FromMilliseconds(110) };
    string mode = "cpp";
    string[] symbols = [];
    CompletionWindow? popup;
    internal CompletionWindow? Completion => popup;
    bool pendingMap;
    (int Start,int End) match = (-1,-1);

    public CodeEditor()
    {
        Background = Ink(0x192333);
        Foreground = Ink(0xdde8fa);
        FontFamily = new FontFamily("Cascadia Mono,Consolas,Microsoft YaHei UI");
        FontSize = 14;
        Padding = new Thickness(10,12,8,12);
        ShowLineNumbers = true;
        LineNumbersForeground = Ink(0x92a4bf);
        TextArea.Caret.CaretBrush = Brushes.White;
        TextArea.SelectionBrush = Ink(0x405e98);
        TextArea.SelectionForeground = Brushes.White;
        TextArea.SelectionBorder = null;
        Options.EnableHyperlinks = Options.EnableEmailHyperlinks = false;
        Options.ConvertTabsToSpaces = true;
        Options.EnableImeSupport = true;
        Options.HighlightCurrentLine = true;
        TextArea.TextView.CurrentLineBackground = Ink(0x223048);
        TextArea.TextView.CurrentLineBorder = null;
        TextArea.TextView.LineTransformers.Add(new Painter(this));
        TextArea.IndentationStrategy = new Indentation(this);
        Folds = FoldingManager.Install(TextArea);
        FoldingMargin.SetFoldingMarkerBrush(this,LineNumbersForeground);
        FoldingMargin.SetFoldingMarkerBackgroundBrush(this,Background);
        analysis.Tick += (_,_) => Analyze();
        TextChanged += (_,_) =>
        {
            analysis.Stop();
            match = (-1,-1);
            // Colour ordinary tool projects immediately. Coalesce larger pastes and
            // folding changes until the document has finished its update.
            pendingMap = Document.TextLength > 32768;
            if (!pendingMap) Map = new CodeMap(mode,Text);
            analysis.Start();
        };
        TextArea.Caret.PositionChanged += (_,_) => MatchBracket();
        TextArea.TextEntering += (_,e) =>
        {
            if (e.Text.Length == 1 && !CodeMap.IsWord(e.Text[0]))
            {
                popup?.Close();
                if (Pair(e.Text[0])) e.Handled = true;
            }
        };
        TextArea.TextEntered += (_,e) =>
        {
            if (popup == null && e.Text.Length == 1 && char.IsAsciiLetter(e.Text[0]) && Prefix().Length == 2)
                Complete(false);
        };
        PreviewKeyDown += KeyPressed;
        IsVisibleChanged += (_,_) => { if (!IsVisible) popup?.Close(); };
        Unloaded += (_,_) => { analysis.Stop(); popup?.Close(); };
    }

    internal void Configure(string language, IEnumerable<string> projectSymbols)
    {
        symbols = projectSymbols.Where(s => s.Length > 0).Distinct().ToArray();
        if (mode == language) return;
        mode = language;
        pendingMap = true;
        Options.IndentationSize = mode == "json" ? 2 : 4;
        Folds.Clear();
        Analyze();
    }

    internal void LoadFileText(string text)
    {
        popup?.Close();
        Folds.Clear();
        Text = text;
        Document.UndoStack.ClearAll();
        Analyze();
    }

    internal void Analyze()
    {
        analysis.Stop();
        if (pendingMap) Map = new CodeMap(mode,Text);
        pendingMap = false;
        Folds.UpdateFoldings(Map.Folds.Select(f => new NewFolding(f.Start,f.End)), -1);
        MatchBracket();
        TextArea.TextView.Redraw();
    }

    void MatchBracket()
    {
        if (pendingMap) return;
        int offset = CaretOffset;
        if (!Map.Brackets.ContainsKey(offset)) --offset;
        var old = match;
        match = Map.Brackets.TryGetValue(offset,out int end) ? (offset,end) : (-1,-1);
        if (old != match) TextArea.TextView.Redraw();
    }

    internal void ShowErrors(IEnumerable<int> lines)
    {
        if (Errors.SetEquals(lines)) return;
        Errors = lines.ToHashSet();
        TextArea.TextView.Redraw();
    }

    internal void Reveal(int start,int length)
    {
        foreach (var fold in Folds.AllFoldings.Where(f => f.IsFolded && f.StartOffset <= start+length && f.EndOffset > start))
            fold.IsFolded = false;
        Select(start,length);
        ScrollToLine(Document.GetLineByOffset(start).LineNumber);
    }

    internal void ToggleFold()
    {
        if (analysis.IsEnabled) Analyze();
        var line = Document.GetLineByOffset(CaretOffset);
        var fold = Folds.GetNextFolding(line.Offset);
        if (fold == null || fold.StartOffset > line.EndOffset)
            fold = Folds.GetFoldingsContaining(CaretOffset).LastOrDefault();
        if (fold == null) return;
        Select(fold.StartOffset,0);
        fold.IsFolded = !fold.IsFolded;
    }

    void KeyPressed(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        switch (e.Key)
        {
            case Key.J:
            case Key.Space: Complete(true); break;
            case Key.OemQuestion: ToggleComment(); break;
            case Key.M: ToggleFold(); break;
            case Key.OemCloseBrackets:
                if (analysis.IsEnabled) Analyze();
                if (match.End >= 0) Reveal(match.End,0);
                break;
            default: return;
        }
        e.Handled = true;
    }

    internal void ToggleComment()
    {
        string marker = Map.Comment;
        if (marker == "" || IsReadOnly) return;
        int start = SelectionStart;
        var first = Document.GetLineByOffset(start);
        var last = Document.GetLineByOffset(start + Math.Max(0,SelectionLength-1));
        var lines = new List<(int Offset,bool Commented)>();
        for (var line = first; line != null && line.LineNumber <= last.LineNumber; line = line.NextLine)
        {
            string raw = Document.GetText(line);
            string content = raw.TrimStart();
            if (content.Length != 0)
                lines.Add((line.Offset+raw.Length-content.Length,content.StartsWith(marker,StringComparison.Ordinal)));
        }
        if (lines.Count == 0) return;
        bool remove = lines.All(l => l.Commented);
        using (Document.RunUpdate())
        {
            foreach (var (offset,_) in lines.AsEnumerable().Reverse())
            {
                if (remove)
                {
                    int p = offset + marker.Length;
                    Document.Remove(offset,marker.Length + (p < Document.TextLength && Document.GetCharAt(p) == ' ' ? 1 : 0));
                }
                else Document.Insert(offset,marker + " ");
            }
        }
        Select(first.Offset,last.EndOffset-first.Offset);
    }

    internal bool Pair(char typed)
    {
        if (IsReadOnly || !"()[]{}".Contains(typed)) return false;
        int start = SelectionStart, length = SelectionLength, end = start+length;
        char next = end < Document.TextLength ? Document.GetCharAt(end) : '\0';
        if (analysis.IsEnabled) Analyze();
        if (length == 0 && (Map.At(start) is CodeMap.Kind.Comment or CodeMap.Kind.Literal or CodeMap.Kind.Property ||
            (start > 0 && Map.At(start-1) == CodeMap.Kind.Comment))) return false;
        int index = "([{".IndexOf(typed);
        if (index < 0)
        {
            if (length != 0 || next != typed || !Map.Brackets.ContainsKey(start)) return false;
            Select(start+1,0);
            return true;
        }
        if (length == 0 && CodeMap.IsWord(next)) return false;
        Document.Replace(start,length,typed + SelectedText + ")]}"[index]);
        Select(start+1,length);
        return true;
    }

    string Prefix()
    {
        int offset = CaretOffset;
        while (offset > 0 && CaretOffset-offset < 80 && CodeMap.IsWord(Document.GetCharAt(offset-1))) --offset;
        return Document.GetText(offset,CaretOffset-offset);
    }

    internal IEnumerable<string> Candidates(string prefix) =>
        symbols.Concat(Map.Words).Distinct(Map.Words.Comparer)
            .Where(s => s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && s != prefix)
            .OrderBy(s => s,StringComparer.OrdinalIgnoreCase);

    internal void Complete(bool manual)
    {
        if (popup != null || IsReadOnly || !IsVisible) return;
        string prefix = Prefix();
        if (analysis.IsEnabled) Analyze();
        if (!manual && Map.At(CaretOffset-1) is CodeMap.Kind.Comment or CodeMap.Kind.Literal or CodeMap.Kind.Property) return;
        var suggestions = Candidates(manual ? "" : prefix).ToArray();
        if (suggestions.Length == 0) return;
        popup = new CompletionWindow(TextArea) { StartOffset = CaretOffset-prefix.Length,
            CloseWhenCaretAtBeginning = !manual, Width = 275, MaxHeight = 225, FontSize = 14 };
        foreach (string word in suggestions) popup.CompletionList.CompletionData.Add(new Suggestion(word));
        popup.Closed += (_,_) => popup = null;
        popup.Show();
        popup?.CompletionList.SelectItem(prefix);
    }

    sealed class Suggestion(string word) : ICompletionData
    {
        public ImageSource? Image => null;
        public string Text => word;
        public object Content => word;
        public object? Description => null;
        public double Priority => 0;
        public void Complete(TextArea area, ISegment segment,EventArgs e) =>
            area.Document.Replace(segment,word);
    }

    sealed class Indentation(CodeEditor editor) : DefaultIndentationStrategy
    {
        public override void IndentLine(TextDocument document,DocumentLine line)
        {
            if (line.PreviousLine is not { } prev) return;
            string previous = document.GetText(prev);
            string indent = previous[..(previous.Length-previous.TrimStart().Length)];
            string current = document.GetText(line);
            string extra = "";
            if (CodeMap.OpensBlock(editor.mode,previous))
            {
                extra = editor.Options.IndentationString;
                if (current.TrimStart() is [')' or ']' or '}', ..])
                {
                    string nl = document.GetText(prev.EndOffset,prev.DelimiterLength);
                    document.Replace(line.Offset,current.Length-current.TrimStart().Length,indent+extra+nl+indent);
                    editor.CaretOffset = line.Offset+indent.Length+extra.Length;
                    return;
                }
            }
            document.Replace(line.Offset,current.Length-current.TrimStart().Length,indent+extra);
        }
    }

    sealed class Painter(CodeEditor editor) : DocumentColorizingTransformer
    {
        static readonly Brush[] colors = [Ink(0xc7a8ff),Ink(0xf0c48a),Ink(0x8ebe96),Ink(0xf598b2),
            Ink(0x62dfd1),Ink(0x91c6ff),Ink(0xffdd91)];
        static readonly Brush error = Ink(0x733743), pair = Ink(0x39638e);

        protected override void ColorizeLine(DocumentLine line)
        {
            if (line.Length == 0) return;
            if (editor.Errors.Contains(line.LineNumber))
                ChangeLinePart(line.Offset,line.EndOffset,e => e.TextRunProperties.SetBackgroundBrush(error));
            if (editor.pendingMap) return;
            var map = editor.Map;
            for (int i = map.FirstToken(line.Offset); i < map.Tokens.Count && map.Tokens[i].Start < line.EndOffset; ++i)
            {
                var token = map.Tokens[i];
                ChangeLinePart(Math.Max(line.Offset,token.Start),Math.Min(line.EndOffset,token.End),
                    e => e.TextRunProperties.SetForegroundBrush(colors[(int)token.Style]));
            }
            Highlight(editor.match.Start);
            Highlight(editor.match.End);
            void Highlight(int index)
            {
                if (index >= line.Offset && index < line.EndOffset)
                    ChangeLinePart(index,index+1,e => e.TextRunProperties.SetBackgroundBrush(pair));
            }
        }
    }
}
