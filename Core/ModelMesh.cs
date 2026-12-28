using System.Globalization;
using System.Numerics;

namespace ThreeCore;

// Project assets are read at build/preview time. The native runtime receives
// only normalized geometry and colours, never a file name to open.
public sealed partial class ModelMesh
{
    const int MaxItems = 200_000, MaxBytes = 32 * 1024 * 1024;
    const uint Blue = 0x4388d6;
    readonly List<Vector3> vertices = [];
    readonly HashSet<(int A,int B)> edges = [];
    readonly List<(int A,int B,int C,uint Rgb)> faces = [];
    public int VertexCount => vertices.Count;
    public int EdgeCount => edges.Count;
    public int TriangleCount => faces.Count;

    internal static string AssetPath(string directory,string asset)
    {
        if (string.IsNullOrWhiteSpace(asset) || Path.IsPathRooted(asset) || asset.Contains(':'))
            throw new InvalidDataException("Use a project-relative model path.");
        string root = Path.GetFullPath(directory);
        string relative = Path.GetRelativePath(root,Path.GetFullPath(asset,root));
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith("..\\",StringComparison.Ordinal))
            throw new InvalidDataException("Model must be inside the project.");
        string current = root;
        foreach (string part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current,part);
            if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Linked model paths are not supported.");
        }
        if (new FileInfo(current).Length > MaxBytes) throw new InvalidDataException("Model file exceeds 32 MiB.");
        return current;
    }

    public static ModelMesh Load(string directory,string asset)
    {
        var mesh = new ModelMesh();
        if (asset.Length == 0)
            mesh.ReadObj(["v -1 -1 -1","v -1 1 -1","v 1 1 -1","v 1 -1 -1","v -1 -1 1","v -1 1 1",
                "v 1 1 1","v 1 -1 1","f 1 2 3 4","f 8 7 6 5","f 1 5 6 2","f 4 3 7 8","f 2 6 7 3","f 1 4 8 5"]);
        else
        {
            string path = AssetPath(directory,asset);
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".obj": mesh.ReadObj(File.ReadLines(path)); break;
                case ".glb": case ".gltf": mesh.ReadGltf(path); break;
                default: throw new InvalidDataException("Model3D expects .obj, .glb or .gltf.");
            }
        }
        if (mesh.EdgeCount == 0) throw new InvalidDataException("Model contains no visible geometry.");
        var min = mesh.vertices.Aggregate(Vector3.Min);
        var max = mesh.vertices.Aggregate(Vector3.Max);
        Vector3 span = max-min;
        float scale = Math.Max(1e-20f,Math.Max(span.X,Math.Max(span.Y,span.Z))/2);
        for (int i = 0; i < mesh.VertexCount; i++) mesh.vertices[i] = ((mesh.vertices[i]-min)-span/2)/scale;
        return mesh;
    }

    void Vertex(Vector3 point)
    {
        if (!float.IsFinite(point.LengthSquared()) || vertices.Count >= MaxItems)
            throw new InvalidDataException("Invalid or oversized vertex data.");
        vertices.Add(point);
    }
    void Edge(int a,int b)
    {
        if (a != b) edges.Add((Math.Min(a,b),Math.Max(a,b)));
        if (edges.Count > 3*MaxItems) throw new InvalidDataException("Too many edges.");
    }
    void Face(int a,int b,int c,uint rgb)
    {
        if (faces.Count >= MaxItems) throw new InvalidDataException("Too many triangles.");
        if (a != b && b != c && a != c) faces.Add((a,b,c,rgb));
    }

    void ReadObj(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            if (line.Length > 1024*1024) throw new InvalidDataException("Oversized OBJ line.");
            var fields = line.Split('#',2)[0].Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0) continue;
            if (fields[0] == "v" && fields.Length >= 4)
            {
                float Read(int i) => float.Parse(fields[i],CultureInfo.InvariantCulture);
                Vertex(new(Read(1),Read(2),Read(3)));
            }
            else if (fields[0] is "l" or "f")
            {
                bool face = fields[0] == "f";
                if (fields.Length < (face ? 4 : 3)) throw new InvalidDataException("Incomplete OBJ face or line.");
                int Index(string field)
                {
                    int v = int.Parse(field.Split('/')[0],CultureInfo.InvariantCulture);
                    int i = v < 0 ? vertices.Count+v : v-1;
                    if ((uint)i >= vertices.Count) throw new InvalidDataException("Invalid OBJ vertex index.");
                    return i;
                }
                int first = Index(fields[1]), previous = first;
                for (int i = 2; i < fields.Length; ++i)
                {
                    int next = Index(fields[i]);
                    Edge(previous,next);
                    if (face && i > 2) Face(first,previous,next,Blue);
                    previous = next;
                }
                if (face) Edge(previous,first);
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(VertexCount);
        writer.Write(EdgeCount);
        writer.Write(TriangleCount);
        foreach (var v in vertices) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
        foreach (var e in edges) { writer.Write(e.A); writer.Write(e.B); }
        foreach (var t in faces) { writer.Write(t.A); writer.Write(t.B); writer.Write(t.C); writer.Write(t.Rgb); }
    }
}
