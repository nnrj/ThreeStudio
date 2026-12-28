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
        var first = selected == null ? null : project.Find(selected);
        SelectControls(ActiveForm.Controls.Where(w => !w.IsBar && w.Parent == first?.Parent &&
            w.Page == (first?.Page ?? 0)).Select(w => w.Id).ToArray());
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
        if (project.Find(id).IsBar) return;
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
            Guard(() => StartWidget(id,e.GetPosition(Artboard),false,false,resize:true,capture:true));
        };
        frame.Children.Add(handle);
    }

    sealed class Drag(Point start)
    {
        public Point Start { get; } = start;
        public string? Id, Parent;
        public int Page;
        public ControlLayout.Bounds Area;
        public Canvas Layer = null!;
        public Point Origin;
        public bool Sizing, Moved, Extend;
        public Project? Candidate;
        public Widget[] Original = [], Preview = [], Neighbors = [];
        public Widget[] OriginalBranch = [], PreviewBranch = [];
        public ControlLayout.Bounds Bounds;
        public Line? VerticalGuide, HorizontalGuide;
        public Rectangle? Box;
        public string[] Hits = [];
    }
    Drag? drag;

    // Programmatic gestures supply their own points. Only an actual pointer
    // event should capture the desktop mouse or read its modifier state.
    internal void StartWidget(string id, Point pt, bool extend, bool open, bool resize = false, bool capture = false)
    {
        bool wasPrimary = selected == id;
        Flush();
        if (wasPrimary && selected != null) id = selected;
        var w = project.Find(id);
        if (w.IsBar)
        {
            Select(id);
            if (open) OpenEvent(id);
            return;
        }
        if (extend && (selected == null || ControlTree.Siblings(w,project.Find(selected))))
        {
            SelectControls(selection.Contains(id) ? selection.Where(s => s != id).ToArray() : [..selection,id]);
            return;
        }
        if (open || !selection.Contains(id)) Select(id);
        if (open) { OpenEvent(id); return; }
        Artboard.Focus();
        drag = new(pt) { Id = id, Sizing = resize, Layer = Surface(w.Parent), Area = ControlTree.Area(ActiveForm,w.Parent) };
        if (capture) Artboard.CaptureMouse();
    }

    void SelectForm(object sender, MouseButtonEventArgs e)
    {
        if (!e.Handled) Guard(() => StartMarquee(e.GetPosition(Artboard), ExtendSelection,capture:true));
        e.Handled = true;
    }

    internal void StartMarquee(Point pt, bool extend, string? parent = null, bool capture = false)
    {
        Flush();
        Artboard.Focus();
        var layer = Surface(parent);
        int page = parent == null ? 0 : PageOf(project.Find(parent));
        if (selected != null && (project.Find(selected).IsBar || project.Find(selected).Parent != parent ||
            project.Find(selected).Page != page)) extend = false;
        drag = new(pt) { Parent = parent, Page = page, Layer = layer, Origin = Artboard.TranslatePoint(pt,layer),
            Extend = extend, Hits = extend ? selection : parent == null ? [] : [parent] };
        if (capture) Artboard.CaptureMouse();
    }

    void ShowMarquee(Drag d, Point pt)
    {
        if (d.Box == null)
        {
            d.Box = new Rectangle { Stroke = ColorOf("Accent"), StrokeThickness = 1,
                Fill = new SolidColorBrush(Color.FromArgb(29,54,94,220)), IsHitTestVisible = false };
            Panel.SetZIndex(d.Box,3);
            d.Layer.Children.Add(d.Box);
        }
        var rect = new Rect(d.Origin,d.Origin+(pt-d.Start));
        Canvas.SetLeft(d.Box,rect.X);
        Canvas.SetTop(d.Box,rect.Y);
        d.Box.Width = rect.Width;
        d.Box.Height = rect.Height;
        var hits = new List<string>();
        if (d.Extend) hits.AddRange(selection);
        var included = hits.ToHashSet();
        foreach (var c in ActiveForm.Controls)
        {
            if (c.IsBar || c.Parent != d.Parent || c.Page != d.Page) continue;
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
            if (d.Sizing && d.Original[0].IsContainer)
            {
                d.OriginalBranch = ControlTree.Branch(ActiveForm,d.Original);
                d.PreviewBranch = ControlTree.Branch(d.Candidate.Form(formId),d.Preview);
            }
            d.Bounds = ControlLayout.Extent(d.Original);
            var ids = selection.ToHashSet();
            d.Neighbors = ActiveForm.Controls.Where(w => !ids.Contains(w.Id) && ControlTree.Siblings(w,d.Original[0])).ToArray();
        }
        var first = d.Original[0];
        int dx = AxisDelta(d,delta.X,true,ref d.VerticalGuide);
        int dy = AxisDelta(d,delta.Y,false,ref d.HorizontalGuide);
        if (d.Sizing)
        {
            var w = d.Preview[0];
            if (w.IsContainer)
            {
                // Compute every frame from the original bounds. Relative
                // half-pixel shifts must not accumulate as the pointer moves.
                for (int i = 1; i < d.PreviewBranch.Length; ++i)
                {
                    var a = d.OriginalBranch[i];
                    var b = d.PreviewBranch[i];
                    (b.X,b.Y,b.Width,b.Height) = (a.X,a.Y,a.Width,a.Height);
                }
                ControlLayout.ResizeChildren(d.Candidate.Form(formId),w.Id,dx,dy);
            }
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
        var changed = d.PreviewBranch.Length > 0 ? d.PreviewBranch : d.Preview;
        foreach (var c in changed)
            if (c.Width > 0 && c.Height > 0) Place(visuals[c.Id],c);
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
        int limit = xAxis ? d.Area.Width : d.Area.Height;
        var first = d.Original[0];
        int minimum = xAxis ? 4 : 2;
        if (d.Sizing && first.IsContainer)
        {
            var inner = ControlTree.Inner(first);
            minimum += xAxis ? first.Width-inner.Width : first.Height-inner.Height;
        }
        int min = d.Sizing ? minimum-length : -start;
        int max = limit-start-length;
        if (Artboard.IsMouseCaptured && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return Math.Clamp((int)Math.Round(delta),min,max);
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
                d.Layer.Children.Add(guide);
            }
            guide.X1 = xAxis ? line : 0;
            guide.X2 = xAxis ? line : d.Area.Width;
            guide.Y1 = xAxis ? 0 : line;
            guide.Y2 = xAxis ? d.Area.Height : line;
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
        if (d.VerticalGuide != null) d.Layer.Children.Remove(d.VerticalGuide);
        if (d.HorizontalGuide != null) d.Layer.Children.Remove(d.HorizontalGuide);
        if (d.Id == null)
        {
            if (d.Box != null) d.Layer.Children.Remove(d.Box);
            foreach (var v in visuals.Values) v.Background = Brushes.Transparent;
            SelectControls(d.Hits);
            SelectionInfo.Text = selection.Length switch {
                0 => $"{formId}    {ActiveForm.Width} × {ActiveForm.Height}",
                1 => LocationText(project.Find(selection[0])), _ => GroupInfo(SelectedWidgets()) };
        }
        else if (d.Candidate != null)
        {
            try { Commit(d.Candidate); }
            catch { DrawForm(); throw; }
        }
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
