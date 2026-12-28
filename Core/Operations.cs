using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThreeCore;

public static class StudioVersion
{
    public static string Current { get; } = typeof(StudioVersion).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false)
        .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion.Split('+')[0];
}

// Both the designer and automation use these edits. A batch changes only a private candidate until validated.
public static class Operations
{
    public static object Discover() => new
    {
        schema = 1, version = StudioVersion.Current, languages = Languages.All.Select(l => new { l.Id, l.Name, l.Extension }),
        locales = StudioSettings.Locales,
        examples = ProjectStore.Samples,
        transport = "three json accepts a single request. three serve accepts UTF-8 JSON Lines over stdin/stdout, optional string or integer id. Stateful debugging requires serve or StudioApi.",
        components = Project.Kinds,
        operations = new Dictionary<string,string>
        {
            ["project.create"] = "name, language, sample?, template? (empty, sample or forms)",
            ["example.create"] = "name (see examples). Creates a writable project copy including its test steps.",
            ["project.get"] = "returns project, code and revision",
            ["project.copy"] = "destination (new project folder, includes model assets)",
            ["project.restore"] = "snapshot (previous project.get result, same language), requires current baseRevision. Restores declared layout and source files, preserves excluded files.",
            ["model.import"] = "id (Model3D), path (local OBJ, glTF 2.0 or GLB). Imports an asset and saves the project. Modes 0 wireframe, 1 solid, 2 solid with edges.",
            ["form.add"] = "id, title?, width?, height? (secondary window, default size 420x280)",
            ["form.set"] = "form? (default MainForm), title?, width?, height?, id? (rename secondary), name?, version? (main only)",
            ["form.remove"] = "id (removes secondary window, its controls and incoming button links, keeps event source)",
            ["component.add"] = "form? (default MainForm), kind, id?, parent?, page?, x?, y?, width?, height?, text?, enabled?, anchorX?, anchorY?, stretchX?, stretchY?, value?, handler?, targetForm?",
            ["component.set"] = "id, properties { id?, parent?, page?, x?, y?, width?, height?, text?, enabled?, anchorX?, anchorY?, stretchX?, stretchY?, value?, handler?, targetForm? }",
            ["component.remove"] = "id",
            ["layout.arrange"] = "ids[], action (see layout.actions, first ID is the alignment and size reference)",
            ["layout.move"] = "ids[], dx? and/or dy? (translate), or form?, parent?, page?, x? and y? (transfer a subtree, keep IDs)",
            ["layout.copy"] = "ids[], form?, parent?, page?, x? and y? (absolute top left, default offset)",
            ["layout.remove"] = "ids[] (remove controls, keep event code)",
            ["layout.anchor"] = "ids[], anchorX? and/or anchorY?",
            ["event.bind"] = "id, file? (create a missing handler in this file, the form module or main)",
            ["module.add"] = "file, form?, code? (additional source file, optional default for new handlers on a form)",
            ["module.remove"] = "file (exclude a module from the build, leave saved source on disk)",
            ["code.set"] = "code, file? (replace a source file, default main)",
            ["code.replace"] = "oldText, newText, file?, all? (exact text, unique unless all=true)",
            ["code.analyze"] = "file?, prefix? (event locations, completions, folds and matching brackets, zero-based UTF-16 offsets)",
            ["settings.get"] = "local settings, no token values",
            ["settings.set"] = "locale?, inno?, endpoint?, model?, keyVariable? (local user profile)",
            ["assistant.propose"] = "prompt (send current project to the configured provider, return reviewable project.apply request, no writes)",
            ["debug.start"] = "ids? (start an interactive event debug session, optionally stop only at specified controls)",
            ["debug.status"] = "waitMs? (0..30000) returns current phase, controls, forms and source location at a pause",
            ["debug.step"] = "advance to next event boundary",
            ["debug.continue"] = "continue to next breakpoint",
            ["debug.pause"] = "pause at the next event boundary",
            ["debug.breakpoints"] = "ids (replace event breakpoints for this session)",
            ["debug.stop"] = "end the debug session",
            ["project.apply"] = "commands [{op,args},...] (atomic edit batch)",
            ["project.check"] = "validate a project or preflight args.commands",
            ["preview.run"] = "form? (default MainForm), native preview with button links but no user code",
            ["build.run"] = "build Windows x64 output", ["app.run"] = "build and launch",
            ["app.test"] = "steps [{op:setText,id,text}, {op:click,id,index? (required for menu or toolbar)}, {op:setValue,id,value}, {op:expect,id,properties}, {op:expectForm,id,visible}, {op:closeForm,id}]",
            ["debug.run"] = "build, launch and trace control events", ["package.zip"] = "portable archive",
            ["package.build"] = "portable archive and installer, iscc?", ["tools.list"] = "iscc?"
        },
        containers = new { parent = "Panel, GroupBox or TabControl ID on the same form. Empty string or @form for root. Use local x/y inside the content area.",
            padding = "Panel 2, GroupBox 8 with top 24, TabControl 6 with top 32 (logical pixels).",
            tabs = "TabControl text Page 1|Page 2, initial value and child page are zero-based. setValue changes pages.",
            bars = "One MenuBar (File>Open|File>-|File>Save|Help>About), ToolBar (Open|-|Save) and StatusBar per form. Auto-docked. One handler per menu or toolbar. Read command index using value (zero-based, separators count). Set status text via the text setter." },
        layout = new { actions = ControlLayout.Actions, ids = "Distinct sibling IDs from one parent and page. Container copy and delete include all descendants. spaceX and spaceY need three or more controls and keep the endpoints.",
            anchorX = "left, center, right, stretch", anchorY = "top, center, bottom, stretch",
            resize = "form.set width and height apply anchors. Old stretchX and stretchY are still supported." },
        forms = "MainForm is the main window. Controls have project-wide unique IDs. Button targetForm opens a form after its handler, @hide hides its own secondary window. Use an empty string to clear.",
        sources = "code is the main source. moduleCode maps additional filenames to source. Use plain names with the same extension as main, e.g. Options.rs. Build order is main then modules in project order, in one scope.",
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
                case "form.add":
                case "form.set":
                    bool adding = op == "form.add";
                    IFormLayout form;
                    if (adding)
                    {
                        string newId = String(args, "id");
                        var extra = new ExtraForm { Id = newId, Title = newId };
                        (p.Forms ??= []).Add(extra);
                        form = extra;
                    }
                    else form = p.Form(args["form"]?.GetValue<string>() ?? Project.Main);
                    int oldWidth = form.Width, oldHeight = form.Height;
                    foreach (var (key, value) in args)
                    {
                        if (value == null) throw new InvalidDataException(key);
                        switch (key)
                        {
                            case "form" when !adding: break;
                            case "id" when adding: break;
                            case "id" when form is ExtraForm secondary:
                                string id = value.GetValue<string>();
                                foreach (var link in p.AllControls().Where(w => w.TargetForm == secondary.Id)) link.TargetForm = id;
                                foreach (var m in p.Modules ?? []) if (m.Form == secondary.Id) m.Form = id;
                                secondary.Id = id;
                                break;
                            case "title": form.Title = value.GetValue<string>(); break;
                            case "name" when form == p: p.Name = value.GetValue<string>(); break;
                            case "version" when form == p: p.Version = value.GetValue<string>(); break;
                            case "width": form.Width = value.GetValue<int>(); break;
                            case "height": form.Height = value.GetValue<int>(); break;
                            default: throw new InvalidDataException("Unknown form property: " + key);
                        }
                    }
                    if (!adding && (oldWidth != form.Width || oldHeight != form.Height))
                        ControlLayout.ResizeForm(form,oldWidth,oldHeight);
                    break;
                case "form.remove":
                    if (p.Form(String(args,"id")) is not ExtraForm removed)
                        throw new InvalidDataException("Cannot remove MainForm.");
                    p.Forms!.Remove(removed);
                    if (p.Forms.Count == 0) p.Forms = null;
                    foreach (var link in p.AllControls().Where(w => w.TargetForm == removed.Id)) link.TargetForm = null;
                    foreach (var m in p.Modules ?? []) if (m.Form == removed.Id) m.Form = null;
                    break;
                case "component.add":
                    string kind = String(args, "kind");
                    if (!Project.Kinds.Contains(kind)) throw new InvalidDataException("Unknown component: " + kind);
                    var c = Project.MakeWidget(kind, args["id"]?.GetValue<string>() ?? p.NextId(kind), 16, 16);
                    SetProperties(c, args, adding: true);
                    var host = p.Form(args["form"]?.GetValue<string>() ?? Project.Main);
                    if (c.IsBar) ControlTree.SizeBar(host,c);
                    host.Controls.Add(c);
                    break;
                case "component.set":
                    var w = p.Find(String(args,"id"));
                    var owner = p.Layouts().First(f => f.Controls.Contains(w));
                    var original = w.Copy();
                    SetProperties(w,Obj(args["properties"]),adding:false);
                    if (w.IsBar) ControlTree.SizeBar(owner,w);
                    if (w.IsContainer)
                    {
                        if (w.Id != original.Id)
                            foreach (var child in owner.Controls.Where(item => item.Parent == original.Id)) child.Parent = w.Id;
                        ControlLayout.ResizeChildren(owner,w.Id,w.Width-original.Width,w.Height-original.Height);
                    }
                    break;
                case "component.remove":
                    var itemToRemove = p.Find(String(args,"id"));
                    var layout = p.Layouts().First(f => f.Controls.Contains(itemToRemove));
                    var branch = ControlTree.Branch(layout,[itemToRemove]).ToHashSet();
                    layout.Controls.RemoveAll(branch.Contains);
                    break;
                case "layout.arrange" or "layout.move" or "layout.copy" or "layout.remove" or "layout.anchor":
                    EditLayout(p,op,args);
                    break;
                case "event.bind":
                    Languages.Bind(p, p.Find(String(args, "id")), args["file"]?.GetValue<string>());
                    break;
                case "module.add":
                    (p.Modules ??= []).Add(new CodeModule {
                        File = String(args,"file"), Form = args["form"]?.GetValue<string>(),
                        Code = args["code"]?.GetValue<string>() ?? ""
                    });
                    break;
                case "module.remove":
                    var module = p.Module(String(args,"file"));
                    p.Modules!.Remove(module);
                    if (p.Modules.Count == 0) p.Modules = null;
                    break;
                case "code.set":
                    p.SetCode(args["file"]?.GetValue<string>() ?? p.SourceFile,String(args, "code"));
                    break;
                case "code.replace":
                    string file = args["file"]?.GetValue<string>() ?? p.SourceFile;
                    string text = p.ReadCode(file), oldText = String(args,"oldText");
                    if (oldText.Length == 0) throw new InvalidDataException("oldText cannot be empty.");
                    int start = text.IndexOf(oldText,StringComparison.Ordinal);
                    if (start < 0) throw new InvalidDataException("Source text not found.");
                    if (args["all"]?.GetValue<bool>() != true && text.LastIndexOf(oldText,StringComparison.Ordinal) != start)
                        throw new InvalidDataException("Ambiguous source match. Include surrounding text or set all=true.");
                    p.SetCode(file,text.Replace(oldText,String(args,"newText"),StringComparison.Ordinal));
                    break;
                default:
                    throw new InvalidDataException("Unknown edit: " + op);
            }
        }
        p.Validate();
        return p;
    }

    static void EditLayout(Project p, string op, JsonObject args)
    {
        var ids = args["ids"]?.AsArray().Select(n => n?.GetValue<string>() ?? "").ToArray()
            ?? throw new InvalidDataException("Missing control IDs.");
        var (form,items) = ControlLayout.Group(p,ids);
        int? Number(string key) => args[key]?.GetValue<int>();
        void Allow(params string[] keys)
        {
            foreach (var (key,value) in args)
                if (value == null || (key != "ids" && !keys.Contains(key)))
                    throw new InvalidDataException($"Invalid argument for {op}: {key}");
        }
        var branch = ControlTree.Branch(form,items);
        void RemoveGroup()
        {
            var chosen = branch.ToHashSet();
            form.Controls.RemoveAll(chosen.Contains);
        }
        switch (op)
        {
            case "layout.arrange":
                Allow("action");
                ControlLayout.Arrange(form,items,String(args,"action"));
                break;
            case "layout.move" when !args.ContainsKey("form") && !args.ContainsKey("parent") && !args.ContainsKey("page"):
                Allow("dx","dy");
                if (args["dx"] == null && args["dy"] == null) throw new InvalidDataException("Expected dx or dy.");
                ControlLayout.Move(form,items,Number("dx") ?? 0,Number("dy") ?? 0);
                break;
            case "layout.move":
            case "layout.copy":
                Allow("form","parent","page","x","y");
                var destination = args["form"] == null ? form : p.Form(String(args,"form"));
                string? parent = args["parent"] == null ? (destination == form ? items[0].Parent : null)
                    : ParentId(String(args,"parent"));
                int page = Number("page") ?? (destination == form && parent == items[0].Parent ? items[0].Page : 0);
                bool cut = op == "layout.move";
                if (cut)
                {
                    if (destination == form && parent == items[0].Parent && page == items[0].Page)
                        throw new InvalidDataException("Use dx or dy to move within the same container.");
                    RemoveGroup();
                }
                ControlLayout.Paste(p,destination,branch,items.Length,parent,page,cut,Number("x"),Number("y"));
                break;
            case "layout.remove":
                Allow();
                RemoveGroup();
                break;
            case "layout.anchor":
                Allow("anchorX","anchorY");
                if (items[0].IsBar) throw new InvalidDataException("Bars dock automatically.");
                string? x = args["anchorX"]?.GetValue<string>(), y = args["anchorY"]?.GetValue<string>();
                if (x == null && y == null) throw new InvalidDataException("Expected anchorX or anchorY.");
                foreach (var c in items) c.SetAnchors(x,y);
                break;
        }
    }

    static string? ParentId(string value) => value is "" or "@form" ? null : value;

    static void SetProperties(Widget w, JsonObject properties, bool adding)
    {
        foreach (string axis in new[] { "X","Y" })
            if (properties["anchor"+axis] != null && properties["stretch"+axis]?.GetValue<bool>() == true)
                throw new InvalidDataException("Conflicting anchors on axis " + axis);
        foreach (var (key, val) in properties)
        {
            if (val == null) throw new InvalidDataException("Null property: " + key);
            switch (key)
            {
                case "kind" when adding: break;
                case "form" when adding: break;
                case "parent":
                    w.Parent = ParentId(val.GetValue<string>());
                    if (!properties.ContainsKey("page")) w.Page = 0;
                    break;
                case "page": w.Page = val.GetValue<int>(); break;
                case "id": w.Id = val.GetValue<string>(); break;
                case "targetForm": w.TargetForm = val.GetValue<string>() is { Length: > 0 } id ? id : null; break;
                case "text": w.Text = val.GetValue<string>(); break;
                case "handler": w.Handler = val.GetValue<string>(); break;
                case "value": w.Value = val.GetValue<int>(); break;
                case "x": w.X = val.GetValue<int>(); break;
                case "y": w.Y = val.GetValue<int>(); break;
                case "width": w.Width = val.GetValue<int>(); break;
                case "height": w.Height = val.GetValue<int>(); break;
                case "enabled": w.Enabled = val.GetValue<bool>(); break;
                case "anchorX": w.SetAnchors(val.GetValue<string>(),null); break;
                case "anchorY": w.SetAnchors(null,val.GetValue<string>()); break;
                case "stretchX":
                    if (properties["anchorX"] == null) { w.StretchX = val.GetValue<bool>(); w.AnchorX = null; }
                    break;
                case "stretchY":
                    if (properties["anchorY"] == null) { w.StretchY = val.GetValue<bool>(); w.AnchorY = null; }
                    break;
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
        if (op is "settings.get" or "settings.set")
        {
            var settings = StudioSettings.Load();
            if (op == "settings.set") settings.Update(args);
            return settings;
        }
        if (op == "tools.list") return await Tools.Discover(inno, cancel);
        string directory = ProjectStore.DirectoryFor(String(request, "project"));
        Project p;
        if (op == "example.create")
            p = ProjectStore.CreateSample(String(args,"name"),directory);
        else if (op == "project.create")
        {
            string template = args["template"]?.GetValue<string>() ?? (args["sample"]?.GetValue<bool>() == true ? "sample" : "empty");
            if (template is not ("empty" or "sample" or "forms")) throw new InvalidDataException("Unknown template: " + template);
            p = Project.Create(args["name"]?.GetValue<string>() ?? "MyApp", args["language"]?.GetValue<string>() ?? "cpp",
                template == "sample", template == "forms");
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
                case "project.restore":
                    if (request["baseRevision"] == null) throw new InvalidDataException("Supply baseRevision for restore.");
                    var snapshot = Obj(args["snapshot"]);
                    var restored = Wire.Parse(Obj(snapshot["project"]).ToJsonString());
                    restored.Validate();
                    if (restored.Language != p.Language) throw new InvalidDataException("Cannot change the language of an existing project.");
                    restored.Code = String(snapshot,"code");
                    foreach (var module in restored.Modules ?? [])
                        module.Code = String(Obj(snapshot["moduleCode"]),module.File);
                    ProjectStore.Save(directory,restored,revision);
                    p = restored;
                    break;
                case "assistant.propose":
                    var commands = await Assistant.Propose(StudioSettings.Load(),p,String(args,"prompt"),cancel);
                    return new { op = "project.apply", project = directory, baseRevision = revision, args = new { commands } };
                case "code.analyze":
                    return SourceInfo.Analyze(p,args["file"]?.GetValue<string>() ?? p.SourceFile,args["prefix"]?.GetValue<string>() ?? "");
                case "project.copy":
                    string destination = ProjectStore.DirectoryFor(String(args,"destination"));
                    p = ProjectStore.SaveCopy(directory,destination,p);
                    directory = destination;
                    break;
                case "model.import":
                    p = ProjectStore.ImportModel(directory,p,String(args,"id"),String(args,"path"),revision);
                    break;
                case "preview.run": return new { exitCode = await Builder.Preview(p,directory,cancel,args["form"]?.GetValue<string>() ?? Project.Main) };
                case "project.apply":
                case "project.check":
                    if (args["commands"] is JsonArray batch) p = Apply(p, batch);
                    else if (op == "project.apply" || args.ContainsKey("commands")) throw new InvalidDataException("Expected commands array.");
                    if (op == "project.apply") ProjectStore.Save(directory, p, revision);
                    else return new { valid = true, candidate = p, code = p.Code, moduleCode = p.ModuleCode(), baseRevision = revision };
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
        return new { project = p, code = p.Code, moduleCode = p.ModuleCode(), revision = Wire.Revision(p), directory };
    }
}

public sealed class StudioSettings
{
    public string Locale { get; set; } = "auto";
    public string Inno { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
    public string KeyVariable { get; set; } = "";
    public static readonly string[] Locales = ["auto","en","zh-Hans","zh-Hant","ja","fr","ru"];
    static string Location => Path.Combine(Environment.GetEnvironmentVariable("THREESTUDIO_PROFILE") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ThreeStudio"),"settings.json");

    public void Update(JsonObject changes)
    {
        foreach (var (key,node) in changes)
        {
            string text = node?.GetValue<string>().Trim() ?? throw new InvalidDataException(key);
            switch (key)
            {
                case "locale": Locale = text; break;
                case "inno": Inno = text; break;
                case "endpoint": Endpoint = text; break;
                case "model": Model = text; break;
                case "keyVariable": KeyVariable = text; break;
                default: throw new InvalidDataException("Unknown setting: " + key);
            }
        }
        Save();
    }

    public static StudioSettings Load()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<StudioSettings>(File.ReadAllText(Location),Wire.Json);
            if (saved is not { Inno: not null, Endpoint: not null, Model: not null, KeyVariable: not null }) return new();
            if (!Locales.Contains(saved.Locale)) saved.Locale = "auto";
            return saved;
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public void Save()
    {
        if (!Locales.Contains(Locale)) throw new InvalidDataException("Unsupported locale.");
        if (Inno.Length > 0 && Tools.Inno(Inno) == null) throw new FileNotFoundException("ISCC.exe");
        if (KeyVariable.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(KeyVariable, @"\A[a-zA-Z_][a-zA-Z0-9_]*\z"))
            throw new InvalidDataException("Use the environment variable name for the API key.");
        if (Endpoint.Length > 0) Assistant.ValidateEndpoint(Endpoint);
        Directory.CreateDirectory(Path.GetDirectoryName(Location)!);
        string temp = Location + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Wire.Json));
        File.Move(temp, Location, true);
    }
}
