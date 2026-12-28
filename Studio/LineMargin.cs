using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Studio;

// Use the TextBox layout so scrolling, blank lines, IME input and font fallback
// use exactly the same line positions as the editable text.
public sealed class LineMargin : FrameworkElement
{
    public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(
        nameof(Editor), typeof(TextBox), typeof(LineMargin), new PropertyMetadata(null, Changed));

    public TextBox? Editor
    {
        get => (TextBox?)GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    static readonly Typeface Face = new("Consolas");
    static readonly Brush BackgroundBrush = new SolidColorBrush(Color.FromRgb(21,30,44));
    static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(141,158,184));
    static readonly Brush Error = new SolidColorBrush(Color.FromRgb(255,137,132));
    readonly HashSet<int> errors = [];

    public void ShowErrors(IEnumerable<int> lines)
    {
        errors.Clear();
        errors.UnionWith(lines);
        InvalidateVisual();
    }

    public LineMargin()
    {
        Width = 54;
        ClipToBounds = true;
        IsHitTestVisible = false;
    }

    static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var margin = (LineMargin)sender;
        if (e.OldValue is TextBox old)
        {
            old.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(margin.Refresh));
            old.SelectionChanged -= margin.Refresh;
            old.TextChanged -= margin.Refresh;
        }
        if (e.NewValue is TextBox editor)
        {
            editor.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(margin.Refresh));
            editor.SelectionChanged += margin.Refresh;
            editor.TextChanged += margin.Refresh;
        }
        margin.InvalidateVisual();
    }
    void Refresh(object sender, RoutedEventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(BackgroundBrush,null,new Rect(RenderSize));
        if (Editor is not { IsVisible: true } editor || editor.LineCount <= 0) return;
        int first = editor.GetFirstVisibleLineIndex();
        int last = editor.GetLastVisibleLineIndex();
        if (first < 0 || last < first) return;
        int current = editor.GetLineIndexFromCharacterIndex(editor.CaretIndex);
        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (int i = first; i <= last; ++i)
        {
            int index = editor.GetCharacterIndexFromLineIndex(i);
            if (index < 0) continue;
            var r = editor.GetRectFromCharacterIndex(index);
            if (r.IsEmpty) continue;
            bool error = errors.Contains(i+1);
            if (error) dc.DrawRectangle(Error,null,new Rect(0,r.Top,3,r.Height));
            var number = new FormattedText((i + 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Face, 13, error ? Error : i == current ? Brushes.White : Muted, scale);
            dc.DrawText(number, new Point(RenderSize.Width - number.Width - 11, r.Top + (r.Height - number.Height)/2));
        }
    }
}
