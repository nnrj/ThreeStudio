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
        writer.Write(4);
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
            if (c.Kind == "Model3D")
            {
                ModelMesh.Load(directory,c.Text).Write(writer);
                if (memory.Length > 128 * 1024 * 1024) throw new InvalidDataException("Combined models exceed 128 MiB.");
            }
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
}
