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
        var items = ids.Select(id => byId.TryGetValue(id,out var c) ? c :
            throw new InvalidDataException("All selected controls must belong to " + form.Id + ": " + id)).ToArray();
        if (items.Skip(1).Any(c => !ControlTree.Siblings(items[0],c)))
            throw new InvalidDataException("Select controls in one container and on one page.");
        return (form,items);
    }

    public static void Move(IFormLayout form, IReadOnlyList<Widget> items, int dx, int dy)
    {
        var bounds = ControlTree.Area(form,items[0].Parent);
        if (items[0].IsBar) throw new InvalidDataException("Bars dock automatically.");
        var area = Extent(items);
        if (area.Width > bounds.Width || area.Height > bounds.Height) throw new LayoutSpaceException();
        dx = Math.Clamp(dx,-area.X,bounds.Width-area.Width-area.X);
        dy = Math.Clamp(dy,-area.Y,bounds.Height-area.Height-area.Y);
        foreach (var c in items) { c.X += dx; c.Y += dy; }
    }

    public static void ResizeForm(IFormLayout form, int oldWidth, int oldHeight) =>
        ResizeChildren(form,null,form.Width-oldWidth,form.Height-oldHeight);

    public static void ResizeChildren(IFormLayout form, string? parent, int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        var byParent = form.Controls.ToLookup(c => c.Parent);
        var seen = new HashSet<Widget>();
        var queue = new Queue<(string? id,int x,int y)>();
        queue.Enqueue((parent,dx,dy));
        while (queue.TryDequeue(out var change))
        foreach (var c in byParent[change.id])
        {
            if (!seen.Add(c)) throw new InvalidDataException("Circular container references.");
            if (c.IsBar) { ControlTree.SizeBar(form,c); continue; }
            int dw = c.Horizontal == "stretch" ? change.x : 0;
            int dh = c.Vertical == "stretch" ? change.y : 0;
            c.Width += dw;
            c.Height += dh;
            c.X += c.Horizontal switch { "center" => change.x/2, "right" => change.x, _ => 0 };
            c.Y += c.Vertical switch { "center" => change.y/2, "bottom" => change.y, _ => 0 };
            if (c.IsContainer && (dw != 0 || dh != 0)) queue.Enqueue((c.Id,dw,dh));
        }
    }

    public static readonly string[] Actions = [
        "left","centerX","right","top","centerY","bottom",
        "spaceX","spaceY","width","height","size","formCenterX","formCenterY"
    ];

    public static void Arrange(IFormLayout form, Widget[] items, string action)
    {
        var bounds = ControlTree.Area(form,items[0].Parent);
        if (action is "formCenterX" or "formCenterY")
        {
            var area = Extent(items);
            Move(form,items,action == "formCenterX" ? (bounds.Width-area.Width)/2-area.X : 0,
                action == "formCenterY" ? (bounds.Height-area.Height)/2-area.Y : 0);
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
            int width = c.Width, height = c.Height;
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
            if (c.IsContainer) ResizeChildren(form,c.Id,c.Width-width,c.Height-height);
            if (c.X < 0 || c.Y < 0 || c.X+c.Width > bounds.Width || c.Y+c.Height > bounds.Height)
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
        int rootCount, string? parent, int page, bool cut = false, int? x = null, int? y = null)
    {
        if (source.Count == 0) throw new InvalidDataException("Empty selection.");
        var copies = source.Select(c => c.Copy()).ToArray();
        var roots = copies[..rootCount];
        var bounds = ControlTree.Area(destination,parent);
        var area = Extent(roots);
        foreach (var root in roots) { root.Parent = parent; root.Page = page; }
        int limitX = bounds.Width-area.Width, limitY = bounds.Height-area.Height;
        if (roots[0].IsBar)
        {
            if (parent != null || page != 0 || x != null || y != null) throw new InvalidDataException("Bars dock automatically.");
            SizeAndInsertBar(project,destination,roots[0],cut);
            return roots;
        }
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
            var occupied = destination.Controls.Where(c => c.Parent == parent && c.Page == page && !c.IsBar).Select(c => (c.X,c.Y)).ToHashSet();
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
        Move(destination,roots,x.Value-area.X,y.Value-area.Y);
        var used = project.AllControls().Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string,string>();
        for (int i = 0; i < copies.Length; ++i)
        {
            var c = copies[i];
            if (i >= rootCount) c.Parent = names[c.Parent!];
            c.Id = Allocate(used,c.Id,cut);
            names[source[i].Id] = c.Id;
            if (c.TargetForm == destination.Id || (c.TargetForm == Project.Hide && destination == project) ||
                (c.TargetForm != null && c.TargetForm != Project.Hide && !project.Layouts().Any(f => f.Id == c.TargetForm)))
                c.TargetForm = null;
            destination.Controls.Add(c);
        }
        return roots;
    }

    static void SizeAndInsertBar(Project p, IFormLayout form, Widget bar, bool cut)
    {
        var used = p.AllControls().Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bar.Id = Allocate(used,bar.Id,cut);
        ControlTree.SizeBar(form,bar);
        form.Controls.Add(bar);
    }

    static string Allocate(HashSet<string> used, string original, bool cut)
    {
        if (cut && used.Add(original)) return original;
        string stem = original[..Math.Min(original.Length,56)] + "Copy";
        string id = stem;
        for (int n = 2; !used.Add(id); ++n) id = stem+n;
        return id;
    }
}
