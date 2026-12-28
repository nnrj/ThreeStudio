using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    static bool ExtendSelection => (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;

    Widget[] SelectedWidgets() => ControlLayout.Group(project,selection).Items;

    void Select(string? id) => SelectControls(id == null ? [] : [id]);

    void SelectControls(string[] ids)
    {
        Flush();
        if (!selection.SequenceEqual(ids))
        {
            selection = ids;
            Render();
            PropertyScroll.ScrollToTop();
        }
        Artboard.Focus();
    }

    void SelectAllControls()
    {
        Flush();
        SelectControls(ActiveForm.Controls.Select(w => w.Id).ToArray());
    }

    void Outline(Grid frame, string id)
    {
        bool primary = id == selected;
        frame.Children.Add(new Rectangle {
            Stroke = ColorOf("Accent"), StrokeThickness = primary ? 1.6 : 1.3,
            StrokeDashArray = primary ? null : new DoubleCollection([4,2]),
            Fill = selection.Length > 1 ? new SolidColorBrush(Color.FromArgb(20,54,94,220)) : null,
            Margin = new Thickness(-2), IsHitTestVisible = false
        });
        if (selection.Length > 1)
        {
            frame.Children.Add(new Rectangle {
                Fill = primary ? ColorOf("Accent") : Brushes.White, Stroke = ColorOf("Accent"),
                Width = 8, Height = 8, StrokeThickness = 1.4, IsHitTestVisible = false,
                Margin = new Thickness(-5,-5,0,0), VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left
            });
            return;
        }
        var handle = new Rectangle { Width = 10, Height = 10, Fill = Brushes.White, Stroke = ColorOf("Accent"),
            StrokeThickness = 2, Cursor = Cursors.SizeNWSE, Margin = new Thickness(0,0,-5,-5),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        handle.MouseLeftButtonDown += (_,e) =>
        {
            e.Handled = true;
            Guard(() => StartWidget(id,e.GetPosition(Artboard),false,false,resize:true));
        };
        frame.Children.Add(handle);
    }

    sealed class Drag(Point start)
    {
        public Point Start { get; } = start;
        public string? Id;
        public bool Sizing, Moved, Extend;
        public Project? Candidate;
        public Widget[] Original = [], Preview = [], Neighbors = [];
        public ControlLayout.Bounds Bounds;
        public Line? VerticalGuide, HorizontalGuide;
        public Rectangle? Box;
        public string[] Hits = [];
    }
    Drag? drag;

    internal void StartWidget(string id, Point pt, bool extend, bool open, bool resize = false)
    {
        bool wasPrimary = selected == id;
        Flush();
        if (wasPrimary && selected != null) id = selected;
        if (extend)
        {
            SelectControls(selection.Contains(id) ? selection.Where(s => s != id).ToArray() : [..selection,id]);
            return;
        }
        if (open || !selection.Contains(id)) Select(id);
        if (open) { OpenEvent(id); return; }
        Artboard.Focus();
        drag = new(pt) { Id = id, Sizing = resize };
        Artboard.CaptureMouse();
    }

    void SelectForm(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled) Guard(() => StartMarquee(e.GetPosition(Artboard), ExtendSelection));
        e.Handled = true;
    }

    internal void StartMarquee(Point pt, bool extend)
    {
        Flush();
        Artboard.Focus();
        drag = new(pt) { Extend = extend, Hits = extend ? selection : [] };
        Artboard.CaptureMouse();
    }

    void ShowMarquee(Drag d, Point pt)
    {
        if (d.Box == null)
        {
            d.Box = new Rectangle { Stroke = ColorOf("Accent"), StrokeThickness = 1,
                Fill = new SolidColorBrush(Color.FromArgb(29,54,94,220)), IsHitTestVisible = false };
            Panel.SetZIndex(d.Box,3);
            Artboard.Children.Add(d.Box);
        }
        var rect = new Rect(d.Start,pt);
        Canvas.SetLeft(d.Box,rect.X);
        Canvas.SetTop(d.Box,rect.Y);
        d.Box.Width = rect.Width;
        d.Box.Height = rect.Height;
        var hits = new List<string>();
        if (d.Extend) hits.AddRange(selection);
        var included = hits.ToHashSet();
        foreach (var c in ActiveForm.Controls)
        {
            if (rect.IntersectsWith(new Rect(c.X,c.Y,c.Width,c.Height)) && included.Add(c.Id))
                hits.Add(c.Id);
            visuals[c.Id].Background = included.Contains(c.Id) ? ColorOf("Wash") : Brushes.Transparent;
        }
        d.Hits = hits.ToArray();
        SelectionInfo.Text = string.Format(T("SelectedCount"),hits.Count);
    }

    void MoveWidget(object sender, MouseEventArgs e)
    {
        if (drag != null && e.LeftButton == MouseButtonState.Pressed) DragTo(e.GetPosition(Artboard));
    }

    internal void DragTo(Point pt)
    {
        if (drag is not Drag d) return;
        var delta = pt-d.Start;
        if (!d.Moved && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        d.Moved = true;
        if (d.Id == null) { ShowMarquee(d,pt); return; }
        if (d.Candidate == null)
        {
            d.Candidate = project.Copy();
            d.Original = SelectedWidgets();
            d.Preview = ControlLayout.Group(d.Candidate,selection).Items;
            d.Bounds = ControlLayout.Extent(d.Original);
            var ids = selection.ToHashSet();
            d.Neighbors = ActiveForm.Controls.Where(w => !ids.Contains(w.Id)).ToArray();
        }
        var first = d.Original[0];
        int dx = AxisDelta(d,delta.X,true,ref d.VerticalGuide);
        int dy = AxisDelta(d,delta.Y,false,ref d.HorizontalGuide);
        if (d.Sizing)
        {
            var w = d.Preview[0];
            w.Width = first.Width+dx;
            w.Height = first.Height+dy;
        }
        else
        {
            for (int i = 0; i < d.Preview.Length; ++i)
            {
                d.Preview[i].X = d.Original[i].X;
                d.Preview[i].Y = d.Original[i].Y;
            }
            ControlLayout.Move(ActiveForm,d.Preview,dx,dy);
        }
        foreach (var c in d.Preview) Place(visuals[c.Id],c);
        SelectionInfo.Text = d.Preview.Length == 1 ? LocationText(d.Preview[0]) : GroupInfo(d.Preview);
    }

    // Examine the pointer's unsnapped position on each axis. A nearby guide
    // takes priority over the grid, even when the target is off the grid.
    int AxisDelta(Drag d, double delta, bool xAxis, ref Line? guide)
    {
        if (guide != null) guide.Visibility = Visibility.Hidden;
        if (Math.Abs(delta) < .5) return 0;
        int start = xAxis ? d.Bounds.X : d.Bounds.Y;
        int length = xAxis ? d.Bounds.Width : d.Bounds.Height;
        int limit = xAxis ? ActiveForm.Width : ActiveForm.Height;
        int min = d.Sizing ? (xAxis ? 4 : 2)-length : -start;
        int max = limit-start-length;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return Math.Clamp((int)Math.Round(delta),min,max);
        int basis = d.Sizing ? length : xAxis ? d.Original[0].X : d.Original[0].Y;
        int result = Math.Clamp(GridPoint(basis+delta)-basis,min,max);
        if (Guides.IsChecked != true) return result;
        double scale = Paper.LayoutTransform.Value.M11;
        double nearest = Math.Min(10,4/scale);
        double? position = null;
        void Match(double from, double to)
        {
            int shift = (int)Math.Round(to-from);
            double distance = Math.Abs(shift-delta);
            if (shift < min || shift > max || distance > nearest || (position != null && distance == nearest)) return;
            nearest = distance;
            result = shift;
            position = to;
        }
        foreach (var w in d.Neighbors)
        {
            int a = xAxis ? w.X : w.Y, b = a+(xAxis ? w.Width : w.Height);
            if (!d.Sizing)
            {
                Match(start,a);
                Match(start,b);
                Match(start+length/2.0,(a+b)/2.0);
            }
            Match(start+length,b);
            Match(start+length,a);
        }
        if (!d.Sizing) Match(start+length/2.0,limit/2.0);
        if (position is double line)
        {
            if (guide == null)
            {
                guide = new Line { Stroke = new SolidColorBrush(Color.FromRgb(183,50,156)), StrokeThickness = 1/scale,
                    StrokeDashArray = new DoubleCollection([5,3]), IsHitTestVisible = false };
                Panel.SetZIndex(guide,4);
                Artboard.Children.Add(guide);
            }
            guide.X1 = xAxis ? line : 0;
            guide.X2 = xAxis ? line : ActiveForm.Width;
            guide.Y1 = xAxis ? 0 : line;
            guide.Y2 = xAxis ? ActiveForm.Height : line;
            guide.Visibility = Visibility.Visible;
        }
        return result;
    }

    void FinishMove(object sender, MouseButtonEventArgs e)
    {
        if (drag == null) return;
        e.Handled = true;
        Guard(() => { DragTo(e.GetPosition(Artboard)); EndDrag(); });
    }

    internal void EndDrag()
    {
        if (drag is not Drag d) return;
        drag = null;
        Artboard.ReleaseMouseCapture();
        if (d.VerticalGuide != null) Artboard.Children.Remove(d.VerticalGuide);
        if (d.HorizontalGuide != null) Artboard.Children.Remove(d.HorizontalGuide);
        if (d.Id == null)
        {
            if (d.Box != null) Artboard.Children.Remove(d.Box);
            foreach (var v in visuals.Values) v.Background = Brushes.Transparent;
            SelectControls(d.Hits);
            SelectionInfo.Text = selection.Length switch {
                0 => $"{formId}    {ActiveForm.Width} × {ActiveForm.Height}",
                1 => LocationText(project.Find(selection[0])), _ => GroupInfo(SelectedWidgets()) };
        }
        else if (d.Candidate != null) Commit(d.Candidate);
        else if (selection.Length > 1) Select(d.Id);
    }

    internal void CancelDrag()
    {
        if (drag == null) return;
        drag = null;
        Artboard.ReleaseMouseCapture();
        DrawForm();
    }

    void LostCapture(object sender, MouseEventArgs e) => CancelDrag();

    static string GroupInfo(Widget[] group)
    {
        var area = ControlLayout.Extent(group);
        return $"{string.Format(T("SelectedCount"),group.Length)}    X {area.X}   Y {area.Y}    {area.Width} × {area.Height}";
    }
}
