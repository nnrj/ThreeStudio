namespace ThreeCore;

// Keep the serialized list and the event dispatcher in the same order. The
// parent link determines geometry and visibility independently of that order.
public static class ControlTree
{
    public static ControlLayout.Bounds Inner(Widget w)
    {
        var (side,top) = w.Kind switch {
            "Panel" => (2,2), "GroupBox" => (8,24), "TabControl" => (6,32),
            _ => throw new InvalidDataException($"Not a container: {w.Id}")
        };
        return new(side,top,w.Width-2*side,w.Height-top-side);
    }

    public static ControlLayout.Bounds Area(IFormLayout form, string? parent)
    {
        if (parent == null) return new(0,0,form.Width,form.Height);
        var w = form.Controls.FirstOrDefault(c => c.Id == parent)
            ?? throw new InvalidDataException($"Unknown parent on {form.Id}: {parent}");
        return Inner(w);
    }

    public static bool Siblings(Widget a, Widget b) =>
        !a.IsBar && !b.IsBar && a.Parent == b.Parent && a.Page == b.Page;

    // The first roots.Length entries of a snapshot are the selected controls.
    public static Widget[] Branch(IFormLayout form, Widget[] roots)
    {
        var result = new List<Widget>(roots);
        var children = form.Controls.ToLookup(c => c.Parent);
        var seen = roots.Select(w => w.Id).ToHashSet();
        for (int i = 0; i < result.Count; ++i)
            foreach (var child in children[result[i].Id])
            {
                if (!seen.Add(child.Id)) throw new InvalidDataException("Cyclic or overlapping selection.");
                result.Add(child);
            }
        return result.ToArray();
    }

    public static void Validate(IFormLayout form)
    {
        var map = form.Controls.ToDictionary(c => c.Id);
        var bars = new HashSet<string>();
        foreach (var c in form.Controls)
        {
            if (c.IsBar && (c.Parent != null || !bars.Add(c.Kind)))
                throw new InvalidDataException($"Only one {c.Kind} per form, at the top level.");
            if (c.Kind is "MenuBar" or "ToolBar" or "TabControl") ValidateItems(c);
            if (c.IsContainer && (Inner(c).Width < 4 || Inner(c).Height < 2))
                throw new InvalidDataException($"Container is too small: {c.Id}");
            var bounds = new ControlLayout.Bounds(0,0,form.Width,form.Height);
            int pages = 1;
            if (c.Parent != null)
            {
                if (!map.TryGetValue(c.Parent,out var parent) || !parent.IsContainer)
                    throw new InvalidDataException($"Invalid parent for {c.Id}: {c.Parent}");
                bounds = Inner(parent);
                if (parent.Kind == "TabControl") pages = parent.Text.Split('|').Length;
            }
            if (c.Page < 0 || c.Page >= pages)
                throw new InvalidDataException($"Invalid page for {c.Id}. Expected 0 to {pages-1}.");
            if (c.IsBar) continue; // Bar geometry is derived from the window, independent of its content area.
            if (c.X < 0 || c.Y < 0 || c.Width < 4 || c.Height < 2 || c.Width > bounds.Width || c.Height > bounds.Height ||
                c.X > bounds.Width-c.Width || c.Y > bounds.Height-c.Height)
                throw new InvalidDataException($"Component outside {c.Parent ?? form.Id}: {c.Id}");
        }
        if (Branch(form,form.Controls.Where(c => c.Parent == null).ToArray()).Length != map.Count)
            throw new InvalidDataException("Circular container references.");
    }

    static void ValidateItems(Widget c)
    {
        var items = c.Text.Split('|');
        if (items.Length > 128 || items.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 256 || s.Contains('\r') || s.Contains('\n')))
            throw new InvalidDataException($"Expected 1–128 nonempty entries in {c.Id}.");
        if (c.Kind == "TabControl")
        {
            if (c.Value < 0 || c.Value >= items.Length) throw new InvalidDataException($"Invalid active tab: {c.Id}");
            return;
        }
        if (c.Kind == "MenuBar")
        {
            foreach (var item in items)
            {
                var pair = item.Split('>');
                if (pair.Length != 2 || pair.Any(string.IsNullOrWhiteSpace))
                    throw new InvalidDataException("Expected menu entries like File>Open|File>Save|Help>About.");
            }
        }
        if (items.All(i => IsSeparator(c,i))) throw new InvalidDataException($"No commands in {c.Id}.");
    }

    public static bool IsSeparator(Widget c, string entry) =>
        c.Kind == "MenuBar" ? entry.EndsWith(">-",StringComparison.Ordinal) : entry == "-";

    public static void SizeBar(IFormLayout form, Widget c)
    {
        c.X = c.Y = 0;
        c.Width = form.Width;
        c.Height = c.Kind switch { "ToolBar" => 36, "MenuBar" => 26, _ => 24 };
    }
}
