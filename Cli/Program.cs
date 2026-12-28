using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ThreeCore;

Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
bool json = args.FirstOrDefault() == "json" || args.Contains("--json");
try
{
    if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
    {
        Console.WriteLine($"""
            ThreeStudio {StudioVersion.Current} · Windows x64
            three new <directory> [--name MyApp] [--lang cpp] [--sample | --template forms]
            three example <directory> --name TextMeter|LineTidy|ListMaker|CaseTools|ShapeLab
            three inspect|check|preview|build|run|debug|zip|package <directory> [--iscc PATH]
            three add-form <directory> --id Options [--title Options] [--width 420 --height 280]
            three remove-form <directory> --id Options
            three add <directory> --kind Button --id go --x 16 --y 20 --text OK [--form MainForm] [--parent tabs --page 0] [--targetForm Options]
            three set <directory> --id go --text "Go"
            three import-model <directory> --id model --path view.glb
            three save-copy <directory> --destination NewFolder
            three restore <directory> --snapshot snapshot.json --revision CURRENT_REVISION
            three arrange <directory> --ids one,two,three --action left
            three move <directory> --ids one,two --dx 8 --dy -4
            three move <directory> --ids one,two --form Options [--x 24 --y 16]
            three copy <directory> --ids one,two [--form Options] [--x 24 --y 16]
            three anchor <directory> --ids one,two [--anchorX right] [--anchorY bottom]
            three remove <directory> --ids one,two
            three form <directory> [--form MainForm] --title Hello --width 640
            three preview <directory> [--form Options]
            three add-module <directory> --source Options.cpp [--form Options] [--file existing.cpp]
            three remove-module <directory> --source Options.cpp
            three bind <directory> --id go [--source Options.cpp]
            three remove <directory> --id go
            three code <directory> --file events.cpp [--source Options.cpp]
            three replace <directory> --oldText "one" --newText "two" [--all true] [--source Options.cpp]
            three analyze <directory> [--source Options.cpp] [--prefix ui_]
            three test <directory> --steps steps.json
            three tools | discover
            three settings [--locale auto] [--inno PATH] [--endpoint URL] [--model NAME] [--keyVariable ENV_NAME]
            three ask <directory> --prompt "..."   Send this project to your configured provider for a proposal
            three json [request.json | -]     One UTF-8 request from file or stdin
            three serve                      JSON Lines session over stdin/stdout, no network listener
            Use --json for structured responses. Logs go to stderr.
            Languages: cpp, c, rust, asm (MASM x64), python, vbnet, vb6 (Classic Basic subset), csharp, java
            """);
        return 0;
    }
    if (args[0] == "serve")
    {
        await using var session = new StudioApi();
        while (!stop.IsCancellationRequested && await Console.In.ReadLineAsync(stop.Token) is { } line)
        {
            string reply = await session.SendAsync(line,Console.Error.WriteLine,stop.Token);
            await Console.Out.WriteLineAsync(reply);
            await Console.Out.FlushAsync(stop.Token);
        }
        return 0;
    }
    JsonObject request;
    if (args[0] == "json")
    {
        string input = args.Length < 2 || args[1] == "-" ? await Console.In.ReadToEndAsync(stop.Token)
            : await File.ReadAllTextAsync(args[1], stop.Token);
        request = Operations.Obj(JsonNode.Parse(input.TrimStart('\uFEFF')));
    }
    else request = Parse(args);
    object result = await Operations.Execute(request, Console.Error.WriteLine, stop.Token);
    Console.WriteLine(json ? JsonSerializer.Serialize(new { ok = true, result }, Wire.Compact)
                           : JsonSerializer.Serialize(result, Wire.Json));
    return 0;
}
catch (CompilationException error)
{
    if (json) Console.WriteLine(JsonSerializer.Serialize(new { ok = false, error = error.Message, diagnostics = error.Diagnostics }, Wire.Compact));
    else
    {
        Console.Error.WriteLine(error.Message);
        foreach (var item in error.Diagnostics) Console.Error.WriteLine($"{item.File}({item.Line},{item.Column})  {item.Message}");
    }
    return 1;
}
catch (Exception error)
{
    if (json) Console.WriteLine(JsonSerializer.Serialize(new { ok = false, error = error.Message }, Wire.Compact));
    else Console.Error.WriteLine(error.Message);
    return error is OperationCanceledException ? 130 : 1;
}

static JsonObject Parse(string[] tokens)
{
    string op = tokens[0] switch
    {
        "new" => "project.create", "example" => "example.create", "inspect" => "project.get", "check" => "project.check",
        "import-model" => "model.import", "save-copy" => "project.copy",
        "restore" => "project.restore",
        "add" => "component.add", "set" => "component.set", "remove" => "component.remove",
        "arrange" => "layout.arrange", "move" => "layout.move", "copy" => "layout.copy", "anchor" => "layout.anchor",
        "form" => "form.set", "add-form" => "form.add", "remove-form" => "form.remove",
        "add-module" => "module.add", "remove-module" => "module.remove",
        "bind" => "event.bind", "code" => "code.set",
        "replace" => "code.replace", "analyze" => "code.analyze", "ask" => "assistant.propose",
        "settings" => "settings.get",
        "test" => "app.test",
        "preview" => "preview.run", "build" => "build.run", "run" => "app.run", "debug" => "debug.run",
        "zip" => "package.zip", "package" => "package.build", "tools" => "tools.list",
        "discover" => "discover", _ => throw new ArgumentException("Unknown command. See three --help")
    };
    bool project = op is not ("discover" or "tools.list" or "settings.get");
    if (project && (tokens.Length < 2 || tokens[1].StartsWith("--"))) throw new ArgumentException("Expected project directory.");
    var values = new JsonObject();
    for (int i = project ? 2 : 1; i < tokens.Length; i++)
    {
        if (tokens[i] == "--json") continue;
        if (tokens[i] == "--sample") { values["sample"] = true; continue; }
        if (!tokens[i].StartsWith("--") || i + 1 == tokens.Length) throw new ArgumentException("Invalid option: " + tokens[i]);
        string name = tokens[i][2..];
        string value = tokens[++i];
        switch (name)
        {
            case "lang": values["language"] = value; break;
            case "source": values["file"] = value; break;
            case "file": values["code"] = File.ReadAllText(value); break;
            case "steps": values["steps"] = JsonNode.Parse(File.ReadAllText(value)); break;
            case "snapshot":
                var snapshot = Operations.Obj(JsonNode.Parse(File.ReadAllText(value)));
                values[name] = snapshot["result"]?.DeepClone() ?? snapshot;
                break;
            case "ids": values[name] = JsonSerializer.SerializeToNode(value.Split(',',StringSplitOptions.TrimEntries)); break;
            case "page": case "dx": case "dy": case "x": case "y": case "width": case "height": case "value": values[name] = int.Parse(value); break;
            case "stretchX": case "stretchY": case "enabled": case "all": values[name] = bool.Parse(value); break;
            default: values[name] = value; break;
        }
    }
    string? revision = values["revision"]?.GetValue<string>();
    values.Remove("revision");
    if (op == "settings.get" && values.Count != 0) op = "settings.set";
    if (op == "component.remove" && values.ContainsKey("ids")) op = "layout.remove";
    if (op == "component.set")
    {
        string id = Operations.String(values, "id");
        values.Remove("id");
        values = new JsonObject { ["id"] = id, ["properties"] = values };
    }
    return new JsonObject { ["op"] = op, ["project"] = project ? tokens[1] : null, ["args"] = values, ["baseRevision"] = revision };
}
