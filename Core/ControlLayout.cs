namespace ThreeCore;

public sealed class LayoutSpaceException() : InvalidOperationException(
    "Not enough room for this layout. Enlarge the form or adjust the selection.") { }

// All coordinates here are logical pixels. The designer uses the same functions
// on temporary drag previews that the CLI runs on the private project candidate.
public static class ControlLayout
{
    public readonly record struct Bounds(int X, int Y, int Width, int Height);
    public static Bounds Extent(IReadOnlyList<Widget> controls)
    {
        int x = controls.Min(c => c.X), y = controls.Min(c => c.Y);
        return new(x,y,controls.Max(c => c.X+c.Width)-x,controls.Max(c => c.Y+c.Height)-y);
    }

    public static (IFormLayout Form, Widget[] Items) Group(Project project, string[] ids)
    {
        if (ids.Length == 0 || ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length)
            throw new InvalidDataException("Expected distinct control IDs.");
        var form = project.Layouts().FirstOrDefault(f => f.Controls.Any(c => c.Id == ids[0]))
            ?? throw new InvalidDataException("Unknown component: " + ids[0]);
        var byId = form.Controls.ToDictionary(c => c.Id);
        return (form,ids.Select(id => byId.TryGetValue(id,out var c) ? c :
            throw new InvalidDataException("All selected controls must belong to " + form.Id + ": " + id)).ToArray());
    }

    public static void Move(IFormLayout form, IReadOnlyList<Widget> items, int dx, int dy)
    {
        var area = Extent(items);
        if (area.Width > form.Width || area.Height > form.Height) throw new LayoutSpaceException();
        dx = Math.Clamp(dx,-area.X,form.Width-area.Width-area.X);
        dy = Math.Clamp(dy,-area.Y,form.Height-area.Height-area.Y);
        foreach (var c in items) { c.X += dx; c.Y += dy; }
    }

    public static void ResizeForm(IFormLayout form, int oldWidth, int oldHeight)
    {
        int dx = form.Width-oldWidth, dy = form.Height-oldHeight;
        foreach (var c in form.Controls)
        {
            switch (c.Horizontal)
            {
                case "stretch": c.Width += dx; break;
                case "center": c.X += dx/2; break;
                case "right": c.X += dx; break;
            }
            switch (c.Vertical)
            {
                case "stretch": c.Height += dy; break;
                case "center": c.Y += dy/2; break;
                case "bottom": c.Y += dy; break;
            }
        }
    }

    public static readonly string[] Actions = [
        "left","centerX","right","top","centerY","bottom",
        "spaceX","spaceY","width","height","size","formCenterX","formCenterY"
    ];

    public static void Arrange(IFormLayout form, Widget[] items, string action)
    {
        if (action is "formCenterX" or "formCenterY")
        {
            var area = Extent(items);
            Move(form,items,action == "formCenterX" ? (form.Width-area.Width)/2-area.X : 0,
                action == "formCenterY" ? (form.Height-area.Height)/2-area.Y : 0);
            return;
        }
        if (items.Length < 2) throw new InvalidDataException("Select at least two controls.");
        if (action is "spaceX" or "spaceY")
        {
            Distribute(items,action == "spaceX");
            return;
        }
        var first = items[0];
        foreach (var c in items.Skip(1))
        {
            switch (action)
            {
                case "left": c.X = first.X; break;
                case "centerX": c.X = first.X+(first.Width-c.Width)/2; break;
                case "right": c.X = first.X+first.Width-c.Width; break;
                case "top": c.Y = first.Y; break;
                case "centerY": c.Y = first.Y+(first.Height-c.Height)/2; break;
                case "bottom": c.Y = first.Y+first.Height-c.Height; break;
                case "width": c.Width = first.Width; break;
                case "height": c.Height = first.Height; break;
                case "size": c.Width = first.Width; c.Height = first.Height; break;
                default: throw new InvalidDataException("Unknown layout action: " + action);
            }
            if (c.X < 0 || c.Y < 0 || c.X+c.Width > form.Width || c.Y+c.Height > form.Height)
                throw new LayoutSpaceException();
        }
    }

    static void Distribute(Widget[] items, bool horizontal)
    {
        if (items.Length < 3) throw new InvalidDataException("Select at least three controls.");
        int At(Widget c) => horizontal ? c.X : c.Y;
        int Length(Widget c) => horizontal ? c.Width : c.Height;
        var ordered = items.OrderBy(At).ToArray();
        int gaps = ordered.Length-1;
        int free = At(ordered[^1])+Length(ordered[^1])-At(ordered[0])-ordered.Sum(Length);
        if (free < 0) throw new LayoutSpaceException();
        // Round cumulative gaps so fractional pixels never move either endpoint.
        int cursor = At(ordered[0]);
        for (int i = 1; i < gaps; ++i)
        {
            cursor += Length(ordered[i-1]);
            int pos = cursor + (i*free+gaps/2)/gaps;
            if (horizontal) ordered[i].X = pos;
            else ordered[i].Y = pos;
        }
    }

    // Copy selection snapshots, never the live objects. Keep the original event
    // bindings. Invalid self-links or @hide on the main window are cleared.
    public static Widget[] Paste(Project project, IFormLayout destination, IReadOnlyList<Widget> source,
        bool cut = false, int? x = null, int? y = null)
    {
        if (source.Count == 0) throw new InvalidDataException("Empty selection.");
        var copies = source.Select(c => c.Copy()).ToArray();
        var area = Extent(copies);
        int limitX = destination.Width-area.Width, limitY = destination.Height-area.Height;
        if (limitX < 0 || limitY < 0) throw new LayoutSpaceException();
        if (x.HasValue || y.HasValue)
        {
            if (x == null || y == null || x < 0 || x > limitX || y < 0 || y > limitY)
                throw new LayoutSpaceException();
        }
        else
        {
            int offset = cut ? 0 : 16;
            x = Math.Min(limitX,area.X+offset);
            y = Math.Min(limitY,area.Y+offset);
            // Avoid stacking repeated pastes at the same corner. Prefer the
            // usual diagonal offset, then search other grid positions.
            var occupied = destination.Controls.Select(c => (c.X,c.Y)).ToHashSet();
            bool Taken(int left, int top) => occupied.Contains((left+copies[0].X-area.X,top+copies[0].Y-area.Y));
            if (Taken(x.Value,y.Value))
            {
                var positions = Enumerable.Range(1,Math.Max(limitX,limitY)/16)
                    .Select(i => (Math.Min(limitX,x.Value+i*16),Math.Min(limitY,y.Value+i*16)))
                    .Concat(from top in Enumerable.Range(0,limitY/8+1)
                            from left in Enumerable.Range(0,limitX/8+1) select (left*8,top*8));
                foreach (var (left,top) in positions)
                {
                    if (Taken(left,top)) continue;
                    x = left; y = top;
                    break;
                }
            }
        }
        Move(destination,copies,x.Value-area.X,y.Value-area.Y);
        var used = project.AllControls().Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var c in copies)
        {
            if (!cut || !used.Add(c.Id))
            {
                string stem = c.Id[..Math.Min(c.Id.Length,56)] + "Copy";
                string id = stem;
                for (int n = 2; !used.Add(id); ++n) id = stem+n;
                c.Id = id;
            }
            if (c.TargetForm == destination.Id || (c.TargetForm == Project.Hide && destination == project) ||
                (c.TargetForm != null && c.TargetForm != Project.Hide && !project.Layouts().Any(f => f.Id == c.TargetForm)))
                c.TargetForm = null;
            destination.Controls.Add(c);
        }
        return copies;
    }
}
