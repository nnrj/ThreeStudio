using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThreeCore;

// Both the designer and automation use these edits. A batch changes only a private candidate until validated.
public static class Operations
{
    public static object Discover() => new
    {
        schema = 1, languages = Languages.All.Select(l => new { l.Id, l.Name, l.Extension }),
        components = Project.Kinds,
        operations = new Dictionary<string,string>
        {
            ["project.create"] = "name, language, sample?",
            ["project.get"] = "returns project, code and revision",
            ["form.set"] = "title?, name?, width?, height?, version?",
            ["component.add"] = "kind, id?, x?, y?, width?, height?, text?, enabled?, stretchX?, stretchY?, value?, handler?",
            ["component.set"] = "id, properties { id?, x?, y?, width?, height?, text?, enabled?, stretchX?, stretchY?, value?, handler? }",
            ["component.remove"] = "id",
            ["event.bind"] = "id (create a default handler if missing)",
            ["code.set"] = "code (event source for current language)",
            ["project.apply"] = "commands [{op,args},...] (atomic edit batch)",
            ["project.check"] = "validate a project or preflight args.commands",
            ["preview.run"] = "native preview without compiling or executing event source",
            ["build.run"] = "build Windows x64 output", ["app.run"] = "build and launch",
            ["app.test"] = "steps [{op:setText,id,text}, {op:click,id}, {op:setValue,id,value}, {op:expect,id,properties}]",
            ["debug.run"] = "build, launch and trace control events", ["package.zip"] = "portable archive",
            ["package.build"] = "portable archive and installer, iscc?", ["tools.list"] = "iscc?"
        },
        example = new { op = "component.add", project = "Hello", args = new { kind = "Button", id = "ok", text = "OK" } },
        writes = "Supply baseRevision from project.get to guard against stale changes."
    };

    public static JsonObject Obj(JsonNode? n) => n as JsonObject ?? throw new InvalidDataException("Expected a JSON object.");
    public static string String(JsonObject obj, string name) => obj[name]?.GetValue<string>()
        ?? throw new InvalidDataException("Missing: " + name);

    public static JsonObject Command(string op, object args) =>
        new() { ["op"] = op, ["args"] = JsonSerializer.SerializeToNode(args, Wire.Json) };

    public static Project Apply(Project source, JsonArray commands)
    {
        var p = source.Copy();
        foreach (var item in commands)
        {
            var command = Obj(item);
            var args = Obj(command["args"]);
            string op = String(command, "op");
            switch (op)
            {
                case "form.set":
                    foreach (var (key, value) in args)
                    {
                        if (value == null) throw new InvalidDataException(key);
                        switch (key)
                        {
                            case "title": p.Title = value.GetValue<string>(); break;
                            case "name": p.Name = value.GetValue<string>(); break;
                            case "version": p.Version = value.GetValue<string>(); break;
                            case "width": p.Width = value.GetValue<int>(); break;
                            case "height": p.Height = value.GetValue<int>(); break;
                            default: throw new InvalidDataException("Unknown form property: " + key);
                        }
                    }
                    break;
                case "component.add":
                    string kind = String(args, "kind");
                    if (!Project.Kinds.Contains(kind)) throw new InvalidDataException("Unknown component: " + kind);
                    var c = Project.MakeWidget(kind, args["id"]?.GetValue<string>() ?? p.NextId(kind), 16, 16);
                    SetProperties(c, args, adding: true);
                    p.Controls.Add(c);
                    break;
                case "component.set":
                    SetProperties(p.Find(String(args, "id")), Obj(args["properties"]), adding: false);
                    break;
                case "component.remove":
                    p.Controls.Remove(p.Find(String(args, "id")));
                    break;
                case "event.bind":
                    Languages.Bind(p, p.Find(String(args, "id")));
                    break;
                case "code.set":
                    p.Code = String(args, "code");
                    break;
                default:
                    throw new InvalidDataException("Unknown edit: " + op);
            }
        }
        p.Validate();
        return p;
    }

    static void SetProperties(Widget w, JsonObject properties, bool adding)
    {
        foreach (var (key, val) in properties)
        {
            if (val == null) throw new InvalidDataException("Null property: " + key);
            switch (key)
            {
                case "kind" when adding: break;
                case "id": w.Id = val.GetValue<string>(); break;
                case "text": w.Text = val.GetValue<string>(); break;
                case "handler": w.Handler = val.GetValue<string>(); break;
                case "value": w.Value = val.GetValue<int>(); break;
                case "x": w.X = val.GetValue<int>(); break;
                case "y": w.Y = val.GetValue<int>(); break;
                case "width": w.Width = val.GetValue<int>(); break;
                case "height": w.Height = val.GetValue<int>(); break;
                case "enabled": w.Enabled = val.GetValue<bool>(); break;
                case "stretchX": w.StretchX = val.GetValue<bool>(); break;
                case "stretchY": w.StretchY = val.GetValue<bool>(); break;
                default: throw new InvalidDataException("Unknown component property: " + key);
            }
        }
    }

    public static async Task<object> Execute(JsonObject request, Action<string> log, CancellationToken cancel)
    {
        string op = String(request, "op");
        var args = request["args"] == null ? new JsonObject() : Obj(request["args"]);
        string? inno = args["iscc"]?.GetValue<string>() ?? StudioSettings.Load().Inno;
        if (op == "discover") return Discover();
        if (op == "tools.list") return await Tools.Discover(inno, cancel);
        string directory = ProjectStore.DirectoryFor(String(request, "project"));
        Project p;
        if (op == "project.create")
        {
            p = Project.Create(args["name"]?.GetValue<string>() ?? "MyApp", args["language"]?.GetValue<string>() ?? "cpp",
                args["sample"]?.GetValue<bool>() ?? false);
            ProjectStore.Save(directory, p, null);
        }
        else
        {
            p = ProjectStore.Load(directory);
            string revision = Wire.Revision(p);
            if (request["baseRevision"] is JsonNode expected && expected.GetValue<string>() != revision)
                throw new InvalidOperationException("Revision conflict.");
            switch (op)
            {
                case "project.get": break;
                case "preview.run": return new { exitCode = await Builder.Preview(p,directory,cancel) };
                case "project.apply":
                case "project.check":
                    if (args["commands"] is JsonArray batch) p = Apply(p, batch);
                    else if (op == "project.apply" || args.ContainsKey("commands")) throw new InvalidDataException("Expected commands array.");
                    if (op == "project.apply") ProjectStore.Save(directory, p, revision);
                    else return new { valid = true, candidate = p, code = p.Code, baseRevision = revision };
                    break;
                case "build.run":
                case "app.run":
                case "app.test":
                case "debug.run":
                case "package.zip":
                case "package.build":
                    string product = op switch { "package.build" => "package", "package.zip" => "zip", _ => "build" };
                    var output = await Builder.Build(p, directory, product, inno, log, cancel);
                    if (op == "app.test")
                    {
                        var steps = args["steps"] as JsonArray ?? throw new InvalidDataException("Expected steps array.");
                        var state = await Builder.Test(p,output.Exe,steps,cancel);
                        return new { output, state, passed = true };
                    }
                    if (op == "app.run")
                    {
                        using var app = Builder.Start(output.Exe);
                        return new { output, pid = app.Id };
                    }
                    if (op == "debug.run")
                    {
                        int exitCode = await Builder.Debug(output.Exe, info => { log(info); return Task.CompletedTask; }, cancel);
                        return new { output, exitCode };
                    }
                    return output;
                default:
                    p = Apply(p, new JsonArray(request.DeepClone()));
                    ProjectStore.Save(directory, p, revision);
                    break;
            }
        }
        return new { project = p, code = p.Code, revision = Wire.Revision(p), directory };
    }
}

public sealed class StudioSettings
{
    public string Locale { get; set; } = "auto";
    public string Inno { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
    public string KeyVariable { get; set; } = "";
    static string Location => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ThreeStudio", "settings.json");

    public static StudioSettings Load()
    {
        try { return JsonSerializer.Deserialize<StudioSettings>(File.ReadAllText(Location), Wire.Json) ?? new(); }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Location)!);
        string temp = Location + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Wire.Json));
        File.Move(temp, Location, true);
    }
}
