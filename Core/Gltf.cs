using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace ThreeCore;

public sealed partial class ModelMesh
{
    // Static triangle geometry from glTF 2.0. Buffers never resolve network URIs.
    void ReadGltf(string path)
    {
        try
        {
            ReadOnlyMemory<byte> data = File.ReadAllBytes(path);
            ReadOnlyMemory<byte> binary = default;
            if (path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))
            {
                int offset = 0;
                uint Word()
                {
                    if (data.Length-offset < 4) throw new InvalidDataException("Truncated GLB.");
                    uint value = BinaryPrimitives.ReadUInt32LittleEndian(data.Span[offset..]);
                    offset += 4;
                    return value;
                }
                if (Word() != 0x46546c67 || Word() != 2 || Word() != data.Length)
                    throw new InvalidDataException("Expected a GLB 2.0 file.");
                ReadOnlyMemory<byte> json = default;
                while (offset < data.Length)
                {
                    int length = checked((int)Word());
                    uint kind = Word();
                    if ((length & 3) != 0 || length > data.Length-offset)
                        throw new InvalidDataException("Invalid GLB chunk.");
                    if (kind == 0x4e4f534a && json.IsEmpty && offset == 20) json = data.Slice(offset,length);
                    else if (kind == 0x004e4942 && binary.IsEmpty) binary = data.Slice(offset,length);
                    offset += length;
                }
                data = json;
            }
            using var document = JsonDocument.Parse(data);
            new Scene(this,document.RootElement,Path.GetDirectoryName(path)!,binary,
                path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase)).Load();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or IndexOutOfRangeException or
            ArgumentException or FormatException or OverflowException or InvalidOperationException)
        {
            throw new InvalidDataException("Invalid glTF geometry: " + e.Message,e);
        }
    }

    readonly record struct Accessor(ReadOnlyMemory<byte> Data,int Count,int Stride,int Component)
    {
        public ReadOnlySpan<byte> At(int i) => Data.Span[(i*Stride)..];
        public int Index(int i) => Component switch
        {
            5121 => At(i)[0],
            5123 => BinaryPrimitives.ReadUInt16LittleEndian(At(i)),
            5125 => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(At(i))),
            _ => throw new InvalidDataException("Invalid glTF index type.")
        };
    }

    sealed class Scene(ModelMesh model,JsonElement root,string directory,ReadOnlyMemory<byte> binary,bool glb)
    {
        readonly List<ReadOnlyMemory<byte>> buffers = [];
        readonly HashSet<int> visited = [];
        static int Number(JsonElement e,string key,int fallback = 0) => e.TryGetProperty(key,out var prop) ? prop.GetInt32() : fallback;
        static IEnumerable<JsonElement> Items(JsonElement e,string key) =>
            e.TryGetProperty(key,out var array) ? array.EnumerateArray() : [];
        static float[] Floats(JsonElement prop,int length)
        {
            if (prop.GetArrayLength() != length) throw new InvalidDataException("Invalid glTF vector.");
            var values = prop.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            if (!values.All(float.IsFinite)) throw new InvalidDataException("Invalid glTF number.");
            return values;
        }

        public void Load()
        {
            if (root.GetProperty("asset").GetProperty("version").GetString() != "2.0")
                throw new InvalidDataException("Expected glTF 2.0.");
            if (Items(root,"extensionsRequired").Any())
                throw new InvalidDataException("Export uncompressed glTF without required extensions.");
            int remaining = MaxBytes;
            foreach (var buffer in Items(root,"buffers"))
            {
                int length = Number(buffer,"byteLength");
                if (length <= 0 || length > remaining || buffers.Count >= 128)
                    throw new InvalidDataException("Invalid or oversized glTF buffers.");
                remaining -= length;
                ReadOnlyMemory<byte> bytes;
                if (!buffer.TryGetProperty("uri",out var path) && buffers.Count == 0) bytes = binary;
                else if (path.GetString() is { } uri &&
                    (uri.StartsWith("data:application/octet-stream;base64,",StringComparison.OrdinalIgnoreCase) ||
                     uri.StartsWith("data:application/gltf-buffer;base64,",StringComparison.OrdinalIgnoreCase)))
                    bytes = Convert.FromBase64String(uri[(uri.IndexOf(',')+1)..]);
                else
                {
                    if (glb) throw new InvalidDataException("Use a self-contained GLB file.");
                    string name = Uri.UnescapeDataString(path.GetString() ?? "");
                    if (!name.EndsWith(".bin",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("glTF needs an embedded buffer or a local .bin file.");
                    string file = AssetPath(directory,name);
                    if (new FileInfo(file).Length != length) throw new InvalidDataException("glTF buffer size mismatch.");
                    bytes = File.ReadAllBytes(file);
                }
                if (bytes.Length < length || bytes.Length > length+3) throw new InvalidDataException("Invalid glTF buffer length.");
                buffers.Add(bytes[..length]);
            }
            if (root.TryGetProperty("scenes",out var scenes) && scenes.GetArrayLength() > 0)
            {
                var scene = scenes[Number(root,"scene")];
                foreach (var node in Items(scene,"nodes")) Visit(node.GetInt32(),Matrix4x4.Identity,0);
            }
            else if (root.TryGetProperty("nodes",out var nodes) && nodes.GetArrayLength() > 0)
            {
                var children = nodes.EnumerateArray().SelectMany(n => Items(n,"children")).Select(c => c.GetInt32()).ToHashSet();
                for (int i = 0; i < nodes.GetArrayLength(); ++i) if (!children.Contains(i)) Visit(i,Matrix4x4.Identity,0);
            }
            else foreach (var mesh in Items(root,"meshes")) ReadMesh(mesh,Matrix4x4.Identity);
        }

        void Visit(int id,Matrix4x4 parent,int depth)
        {
            if (depth >= 128 || visited.Count >= 32768 || !visited.Add(id))
                throw new InvalidDataException("Invalid glTF node hierarchy.");
            var node = root.GetProperty("nodes")[id];
            if (node.TryGetProperty("skin",out _)) throw new InvalidDataException("Skinned meshes require a static export.");
            Matrix4x4 local;
            // glTF stores column-major transforms. System.Numerics uses row vectors.
            if (node.TryGetProperty("matrix",out var matrix))
            {
                var v = Floats(matrix,16);
                local = new(v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7],v[8],v[9],v[10],v[11],v[12],v[13],v[14],v[15]);
            }
            else
            {
                local = Matrix4x4.Identity;
                if (node.TryGetProperty("scale",out var scale)) local = Matrix4x4.CreateScale(new Vector3(Floats(scale,3)));
                if (node.TryGetProperty("rotation",out var rotation))
                {
                    var v = Floats(rotation,4);
                    local *= Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new(v[0],v[1],v[2],v[3])));
                }
                if (node.TryGetProperty("translation",out var t)) local *= Matrix4x4.CreateTranslation(new Vector3(Floats(t,3)));
            }
            var world = local*parent;
            if (node.TryGetProperty("mesh",out var index)) ReadMesh(root.GetProperty("meshes")[index.GetInt32()],world);
            foreach (var child in Items(node,"children")) Visit(child.GetInt32(),world,depth+1);
        }

        Accessor View(int index,bool positions)
        {
            var accessor = root.GetProperty("accessors")[index];
            int component = Number(accessor,"componentType");
            string? type = accessor.GetProperty("type").GetString();
            if (positions ? type != "VEC3" || component != 5126 : type != "SCALAR" || component is not (5121 or 5123 or 5125))
                throw new InvalidDataException("Expected float glTF positions and unsigned triangle indices.");
            if (accessor.TryGetProperty("sparse",out _)) throw new InvalidDataException("Sparse glTF accessors are not supported.");
            int size = positions ? 12 : component == 5121 ? 1 : component == 5123 ? 2 : 4;
            int count = Number(accessor,"count"), start = Number(accessor,"byteOffset");
            var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
            int offset = Number(view,"byteOffset"), length = Number(view,"byteLength"), stride = Number(view,"byteStride",size);
            var buffer = buffers[view.GetProperty("buffer").GetInt32()];
            if (count <= 0 || count > (positions ? MaxItems : 3*MaxItems) || start < 0 || offset < 0 ||
                stride < size || stride > 252 || length <= 0 || offset > buffer.Length-length ||
                start+(long)(count-1)*stride+size > length)
                throw new InvalidDataException("glTF accessor outside its buffer view.");
            return new(buffer.Slice(offset+start,length-start),count,stride,component);
        }

        uint Color(JsonElement primitive)
        {
            if (!primitive.TryGetProperty("material",out var index) ||
                !root.GetProperty("materials")[index.GetInt32()].TryGetProperty("pbrMetallicRoughness",out var material) ||
                !material.TryGetProperty("baseColorFactor",out var color)) return Blue;
            var rgba = Floats(color,4);
            static uint Channel(float f) => (uint)MathF.Round(255*MathF.Pow(Math.Clamp(f,0,1),1/2.2f));
            return Channel(rgba[0])<<16 | Channel(rgba[1])<<8 | Channel(rgba[2]);
        }

        void ReadMesh(JsonElement mesh,Matrix4x4 world)
        {
            foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                if (Number(primitive,"mode",4) != 4) throw new InvalidDataException("Export glTF in triangle mode.");
                int first = model.VertexCount;
                var positions = View(primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32(),true);
                for (int i = 0; i < positions.Count; ++i)
                {
                    var bytes = positions.At(i);
                    var p = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(bytes),
                        BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]),BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));
                    model.Vertex(Vector3.Transform(p,world));
                }
                Accessor? indices = primitive.TryGetProperty("indices",out var element) ? View(element.GetInt32(),false) : null;
                int count = indices?.Count ?? positions.Count;
                if (count % 3 != 0) throw new InvalidDataException("Incomplete glTF triangle.");
                int Index(int i)
                {
                    int index = indices?.Index(i) ?? i;
                    if ((uint)index >= positions.Count) throw new InvalidDataException("Invalid glTF vertex index.");
                    return first+index;
                }
                uint rgb = Color(primitive);
                for (int i = 0; i < count; i += 3)
                {
                    int a = Index(i), b = Index(i+1), c = Index(i+2);
                    model.Face(a,b,c,rgb);
                    model.Edge(a,b);
                    model.Edge(b,c);
                    model.Edge(c,a);
                }
            }
        }
    }
}
