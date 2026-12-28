using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThreeCore;

public static partial class ProjectStore
{
    public static readonly string[] Samples = ["TextMeter","LineTidy","ListMaker","CaseTools","ShapeLab"];

    public static Project CreateSample(string name,string destination,string? root = null)
    {
        if (!Samples.Contains(name)) throw new InvalidDataException("Unknown example: " + name);
        string folder = Path.Combine(root ?? AppContext.BaseDirectory,"Examples",name);
        var sample = Load(folder);
        return SaveCopy(folder,destination,sample);
    }

    // Copy only models referenced by the layout. Flatten asset paths, embed
    // external glTF buffers and stage the files with the new project.
    public static Project SaveCopy(string source,string destination,Project original)
    {
        var next = original.Copy();
        var assets = new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        string steps = SourcePath(source,"steps.json");
        if (File.Exists(steps) && !File.Exists(Path.Combine(destination,"steps.json")))
            assets["steps.json"] = File.ReadAllBytes(steps);
        var names = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var control in next.AllControls().Where(c => c.Kind == "Model3D" && c.Text != ""))
        {
            string path = ModelMesh.AssetPath(source,control.Text);
            if (!names.TryGetValue(path,out string? name))
            {
                name = StageModel(destination,path,assets);
                names.Add(path,name);
            }
            control.Text = name;
        }
        SaveWithAssets(destination,next,null,assets);
        return next;
    }

    public static Project ImportModel(string directory,Project original,string id,string path,string revision)
    {
        var next = original.Copy();
        var target = next.Find(id);
        if (target.Kind != "Model3D") throw new InvalidDataException("Select a Model3D component.");
        path = Path.GetFullPath(path);
        var assets = new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        string relative = Path.GetRelativePath(directory,path);
        if (Path.IsPathRooted(relative) || relative.StartsWith("..\\",StringComparison.Ordinal))
            target.Text = StageModel(directory,path,assets);
        else
        {
            ModelMesh.Load(directory,relative);
            target.Text = relative.Replace('\\','/');
        }
        SaveWithAssets(directory,next,revision,assets);
        return next;
    }

    static string StageModel(string destination,string path,Dictionary<string,byte[]> assets)
    {
        string parent = Path.GetDirectoryName(path)!;
        string file = Path.GetFileName(path);
        ModelMesh.Load(parent,file);
        string name = file;
        for (int i = 2; assets.ContainsKey(name) || Path.Exists(Path.Combine(destination,name)); ++i)
            name = Path.GetFileNameWithoutExtension(file) + "-" + i + Path.GetExtension(file);
        var data = File.ReadAllBytes(path);
        if (file.EndsWith(".gltf",StringComparison.OrdinalIgnoreCase))
        {
            var document = JsonNode.Parse(data)!.AsObject();
            bool changed = false;
            foreach (var buffer in document["buffers"]!.AsArray())
            {
                var uri = buffer!["uri"]!.GetValue<string>();
                if (uri.StartsWith("data:",StringComparison.OrdinalIgnoreCase)) continue;
                string binary = ModelMesh.AssetPath(parent,Uri.UnescapeDataString(uri));
                buffer["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(File.ReadAllBytes(binary));
                changed = true;
            }
            if (changed) data = JsonSerializer.SerializeToUtf8Bytes(document);
        }
        if (data.Length > 32*1024*1024 || assets.Values.Sum(x => (long)x.Length) + data.Length > 128*1024*1024)
            throw new InvalidDataException("Model import exceeds the project size limit.");
        assets.Add(name,data);
        return name;
    }
}
