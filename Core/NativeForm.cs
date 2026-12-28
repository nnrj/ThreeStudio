using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace ThreeCore;

public static class NativeForm
{
    // Keep the ThreeUI notice with standalone EXEs and DLLs, even outside a package.
    internal static readonly byte[] License = ReadLicense();

    static byte[] ReadLicense()
    {
        using var file = typeof(NativeForm).Assembly.GetManifestResourceStream("ThreeStudio.LICENSE")
            ?? throw new InvalidDataException("Missing ThreeStudio license.");
        var bytes = new byte[checked((int)file.Length)];
        file.ReadExactly(bytes);
        return bytes;
    }

    // Runtime resources are written only to a freshly built staging binary.
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr BeginUpdateResource(string file, bool delete);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool UpdateResource(IntPtr handle, IntPtr type, IntPtr id, ushort language, byte[] data, uint size);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EndUpdateResource(IntPtr handle, bool discard);

    public static void Embed(string file, Project p, string directory, string startupForm = Project.Main)
    {
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        void WriteString(string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
        // Private runtime format. The editable project schema is independent of it.
        writer.Write(3);
        var indices = p.AllControls().Select((w,i) => (w.Id,i)).ToDictionary(pair => pair.Id,pair => pair.i);
        var layouts = p.Layouts().ToList();
        writer.Write(layouts.Count);
        writer.Write(layouts.IndexOf(p.Form(startupForm)));
        foreach (var layout in layouts)
        {
            WriteString(layout.Id);
            WriteString(layout.Title);
            writer.Write(layout.Width);
            writer.Write(layout.Height);
            writer.Write(layout.Controls.Count);
            foreach (var control in layout.Controls) WriteControl(control);
        }
        void WriteControl(Widget c)
        {
            WriteString(c.Kind);
            WriteString(c.Id);
            WriteString(c.Handler);
            WriteString(c.TargetForm ?? "");
            WriteString(c.Text.ReplaceLineEndings("\r\n"));
            writer.Write(c.X);
            writer.Write(c.Y);
            writer.Write(c.Width);
            writer.Write(c.Height);
            writer.Write(c.Value);
            int xFlags = c.Horizontal switch { "stretch" => 2, "right" => 8, "center" => 16, _ => 0 };
            int yFlags = c.Vertical switch { "stretch" => 4, "bottom" => 32, "center" => 64, _ => 0 };
            writer.Write((c.Enabled ? 1 : 0) | xFlags | yFlags);
            writer.Write(c.Parent == null ? -1 : indices[c.Parent]);
            writer.Write(c.Page);
            var inset = c.IsContainer ? ControlTree.Inner(c) : default;
            writer.Write(inset.X);
            writer.Write(inset.Y);
            if (c.Kind == "Model3D") WriteMesh(writer, directory, c.Text);
            else writer.Write(0);
        }
        var bytes = memory.ToArray();
        var handle = BeginUpdateResource(file, false);
        if (handle == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        if (!UpdateResource(handle, 10, 501, 0, bytes, (uint)bytes.Length) ||
            !UpdateResource(handle, 10, 502, 0, License, (uint)License.Length))
        {
            var error = new System.ComponentModel.Win32Exception();
            EndUpdateResource(handle, true);
            throw error;
        }
        if (!EndUpdateResource(handle, false)) throw new System.ComponentModel.Win32Exception();
    }

    static void WriteMesh(BinaryWriter writer, string directory, string asset)
    {
        string[] cube = ["v -1 -1 -1", "v -1 1 -1", "v 1 1 -1", "v 1 -1 -1", "v -1 -1 1", "v -1 1 1",
            "v 1 1 1", "v 1 -1 1", "f 1 2 3 4", "f 5 6 7 8", "f 1 2 6 5", "f 3 4 8 7"];
        IEnumerable<string> lines = cube;
        if (asset.Length > 0)
        {
            string relative = Path.GetRelativePath(directory, Path.GetFullPath(asset, directory));
            if (Path.IsPathRooted(relative) || relative.StartsWith("..") || !relative.EndsWith(".obj", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Model3D expects a project-relative .obj file.");
            lines = File.ReadLines(Path.Combine(directory, relative));
        }
        List<Vector3> vertices = [];
        HashSet<(int, int)> edges = [];
        foreach (string line in lines)
        {
            var fields = line.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 3) continue;
            if (fields[0] == "v" && fields.Length >= 4)
            {
                float Read(int i) => float.Parse(fields[i], CultureInfo.InvariantCulture);
                var v = new Vector3(Read(1), Read(2), Read(3));
                if (!float.IsFinite(v.Length()) || vertices.Count >= 200000) throw new InvalidDataException("Invalid or oversized OBJ.");
                vertices.Add(v);
            }
            if (fields[0] is "l" or "f")
            {
                int Index(int i)
                {
                    var v = int.Parse(fields[i].Split('/')[0], CultureInfo.InvariantCulture);
                    int n = v < 0 ? vertices.Count + v : v - 1;
                    if (n < 0 || n >= vertices.Count) throw new InvalidDataException("Invalid OBJ vertex.");
                    return n;
                }
                for (int i = 1; i < fields.Length - (fields[0] == "l" ? 1 : 0); i++)
                {
                    int a = Index(i), b = Index(i + 1 == fields.Length ? 1 : i + 1);
                    edges.Add((Math.Min(a, b), Math.Max(a, b)));
                    if (edges.Count > 200000) throw new InvalidDataException("Too many OBJ edges.");
                }
            }
        }
        if (edges.Count == 0) throw new InvalidDataException("No OBJ faces or lines.");
        var min = vertices.Aggregate(Vector3.Min);
        var max = vertices.Aggregate(Vector3.Max);
        var span = max - min;
        float scale = Math.Max(.000001f, Math.Max(span.X, Math.Max(span.Y, span.Z)) / 2);
        writer.Write(edges.Count);
        void Write(int i)
        {
            var v = (vertices[i] - (min + max) / 2) / scale;
            writer.Write(v.X);
            writer.Write(v.Y);
            writer.Write(v.Z);
        }
        foreach (var (a, b) in edges) { Write(a); Write(b); }
    }
}
