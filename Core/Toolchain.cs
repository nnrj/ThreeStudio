using System.Diagnostics;
using System.IO.Compression;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;

namespace ThreeCore;

public static class Tools
{
    public static string Sdk => Path.Combine(AppContext.BaseDirectory, "sdk");
    static readonly string Framework = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        "Microsoft.NET", "Framework64", "v4.0.30319");
    static readonly string VsWhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        "Microsoft Visual Studio", "Installer", "vswhere.exe");

    static string? Find(string exe, string? path = null)
    {
        foreach (string dir in (path ?? Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string value = dir.Trim(' ', '"');
            if (!Path.IsPathFullyQualified(value)) continue;
            string file = Path.Combine(value, exe);
            if (File.Exists(file)) return file;
        }
        return null;
    }

    public static string? Inno(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var file = Directory.Exists(configured) ? Path.Combine(configured, "ISCC.exe") : configured;
            return File.Exists(file) ? Path.GetFullPath(file) : null;
        }
        var path = Find("ISCC.exe");
        if (path != null) return path;
        foreach (var baseDir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs") })
            foreach (int version in new[] { 7, 6 })
            {
                string candidate = Path.Combine(baseDir, $"Inno Setup {version}", "ISCC.exe");
                if (File.Exists(candidate)) return candidate;
            }
        return null;
    }

    static async Task<Dictionary<string,string>> VisualStudio(CancellationToken cancel)
    {
        Dictionary<string,string> env = new(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(VsWhere))
        {
            var root = (await Execute(VsWhere, ["-utf8", "-latest", "-prerelease", "-products", "*", "-requires",
                "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath"], Sdk, null, cancel)).Trim();
            string vcvars = Path.Combine(root, "VC", "Auxiliary", "Build", "vcvars64.bat");
            if (root.Length > 0 && File.Exists(vcvars))
            {
                env["THREESTUDIO_VCVARS"] = vcvars;
                string result = await Execute(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    [], Sdk, env, cancel, commandShell: true);
                foreach (string line in result.Split('\n'))
                {
                    int split = line.IndexOf('=');
                    if (split > 0) env[line[..split]] = line[(split + 1)..].TrimEnd('\r');
                }
            }
        }
        return env;
    }

    internal static async Task<string> Execute(string tool, IEnumerable<string> args, string dir,
        Dictionary<string,string>? env, CancellationToken cancel, bool commandShell = false)
    {
        var info = new ProcessStartInfo(tool)
        {
            WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        if (commandShell)
        {
            // Only the fixed vcvars invocation is interpreted by a shell.
            info.Arguments = "/d /c \"chcp 65001 >nul && call \"%THREESTUDIO_VCVARS%\" >nul && set\"";
        }
        else foreach (string arg in args) info.ArgumentList.Add(arg);
        if (env != null) foreach (var (key, value) in env) info.Environment[key] = value;
        info.Environment["VSLANG"] = "1033";
        info.Environment["PYTHONUTF8"] = "1";
        using var process = Process.Start(info) ?? throw new IOException(tool);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(cancel); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            await process.WaitForExitAsync();
            throw;
        }
        string output = (await stdout + await stderr).Trim();
        if (process.ExitCode != 0) throw new InvalidOperationException($"{Path.GetFileName(tool)} [{process.ExitCode}]\n{output}");
        return output;
    }

    public static async Task<Dictionary<string,string?>> Discover(string? inno, CancellationToken cancel)
    {
        var env = await VisualStudio(cancel);
        var path = env.GetValueOrDefault("PATH");
        return new()
        {
            ["cl"] = Find("cl.exe", path), ["ml64"] = Find("ml64.exe", path), ["link"] = Find("link.exe", path),
            ["rustc"] = Find("rustc.exe"), ["python"] = Find("python.exe"), ["pythonw"] = Find("pythonw.exe"),
            ["javac"] = Find("javac.exe"), ["javaw"] = Find("javaw.exe"), ["csc"] = Find("csc.exe", Framework),
            ["vbc"] = Find("vbc.exe", Framework), ["iscc"] = Inno(inno)
        };
    }

    internal static async Task Compile(Project p, string work, string output, Action<string> log, CancellationToken cancel)
    {
        string exe = Path.Combine(output, p.Name + ".exe");
        string sdk = Sdk;
        var generated = Languages.GenerateWithLocations(p, sdk);
        string source = p.Language switch
        {
            "java" => "App.java", "python" => Path.Combine(output, "app.py"), "vb6" => "app.vb",
            _ => "app." + Languages.ById(p.Language).Extension
        };
        bool native = p.Language is "c" or "cpp" or "asm" or "rust";
        // Link outside the published directory. Only the native executable,
        // with its Windows manifest embedded, belongs in a standalone build.
        string linked = Path.Combine(work, p.Name + ".exe");
        var env = native ? await VisualStudio(cancel) : null;
        string? path = env?.GetValueOrDefault("PATH");
        async Task Run(string name, params string[] args)
        {
            string? searchPath = name is "csc" or "vbc" ? Framework : path;
            string tool = Find(name + ".exe", searchPath) ?? throw new FileNotFoundException("Missing: " + name + ".exe");
            log(Path.GetFileName(tool) + " · " + p.SourceFile);
            try
            {
                string result = await Execute(tool, args, work, env, cancel);
                if (!string.IsNullOrEmpty(result)) log(result);
            }
            catch (InvalidOperationException error)
            {
                var locations = generated.Diagnostics(error.Message,Path.GetFileName(source));
                if (locations.Count == 0) throw;
                throw new CompilationException(error, locations);
            }
        }
        await File.WriteAllTextAsync(Path.Combine(work, source), generated.Text, new UTF8Encoding(p.Language is "vbnet" or "vb6" or "csharp"), cancel);
        string start = Path.Combine(sdk, "start.obj"), lib = Path.Combine(sdk, "ThreeUI.lib");
        switch (p.Language)
        {
            case "cpp":
            case "c":
                await Run("cl", "/nologo", "/O1", "/MT", "/utf-8", "/EHsc", "/I" + sdk,
                    p.Language == "cpp" ? "/std:c++20" : "/std:c17", source, start, lib,
                    "/link", "/SUBSYSTEM:WINDOWS", "/MANIFEST:EMBED", "/OUT:" + linked);
                break;
            case "asm":
                await Run("ml64", "/nologo", "/c", source);
                await Run("link", "/nologo", "/SUBSYSTEM:WINDOWS", "/MANIFEST:EMBED", "/OUT:" + linked, "app.obj", start, lib);
                break;
            case "rust":
                await Run("rustc", source, "--edition", "2021", "-C", "opt-level=s", "-C", "panic=abort",
                    "-C", "target-feature=+crt-static", "-C", "strip=debuginfo", "-C", "link-arg=/MANIFEST:EMBED",
                    "-L", "native=" + sdk, "-o", linked);
                break;
            case "python":
                await Run("python", "-I", "-c", "import sys; compile(open(sys.argv[1], 'rb').read(), 'app.py', 'exec')", source);
                File.Copy(Path.Combine(sdk, "PythonHost.exe"), exe);
                break;
            case "java":
                await Run("javac", "--release", "22", "-encoding", "UTF-8", "-d", output, source);
                File.Copy(Path.Combine(sdk, "JavaHost.exe"), exe);
                break;
            case "vbnet":
            case "vb6":
            case "csharp":
                await Run(p.Language == "csharp" ? "csc" : "vbc", "/nologo", "/platform:x64", "/target:winexe", "/out:" + exe, source);
                break;
        }
        string runtime = native ? exe : Path.Combine(output, "ThreeUI.dll");
        if (native) File.Move(linked,exe);
        else File.Copy(Path.Combine(sdk, "ThreeUI.dll"), runtime);
        NativeForm.Embed(runtime, p, Path.GetDirectoryName(work)!);
    }
}

public record Artifact(string Exe, string? Zip, string? Installer);

public static class Builder
{
    public static async Task<int> Preview(Project p, string directory, CancellationToken cancel, string form = Project.Main)
    {
        p.Validate();
        string file = Path.Combine(Path.GetTempPath(), "ThreePreview-" + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(Path.Combine(Tools.Sdk, "PreviewHost.exe"), file);
        try
        {
            NativeForm.Embed(file,p,directory,form);
            using var process = Start(file);
            using var stop = cancel.Register(() => { if (!process.HasExited) process.Kill(true); });
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally { File.Delete(file); }
    }

    public static async Task<Artifact> Build(Project p, string directory, string product, string? inno,
        Action<string> log, CancellationToken cancel)
    {
        p.Validate();
        directory = Path.GetFullPath(directory);
        string token = Guid.NewGuid().ToString("N");
        string work = Path.Combine(directory, ".three-tmp-" + token);
        string stage = Path.Combine(work, "release");
        string output = Path.Combine(stage, "bin");
        string dest = Path.Combine(directory, "out", $"{p.Name}-{p.Version}-{token[..8]}");
        string baseName = p.Name + "-" + p.Version + "-x64";
        string? zip = null, setup = null;
        Directory.CreateDirectory(output);
        try
        {
            await Tools.Compile(p, work, output, log, cancel);
            cancel.ThrowIfCancellationRequested();
            if (product is "package" or "zip")
            {
                // Name the bundled component explicitly so this doesn't license the user's own code.
                File.WriteAllBytes(Path.Combine(output, "ThreeUI-LICENSE.txt"), NativeForm.License);
                zip = baseName + ".zip";
                ZipFile.CreateFromDirectory(output, Path.Combine(stage, zip));
            }
            if (product == "package")
            {
                string iscc = Tools.Inno(inno) ?? throw new FileNotFoundException("ISCC.exe · Inno Setup");
                setup = baseName + "-Setup.exe";
                var script = $$"""
                    [Setup]
                    AppId=ThreeStudio.{{p.Name}}
                    AppName={{p.Name}}
                    AppVersion={{p.Version}}
                    DefaultDirName={userpf}\{{p.Name}}
                    DisableDirPage=no
                    PrivilegesRequired=lowest
                    ArchitecturesAllowed=x64compatible
                    ArchitecturesInstallIn64BitMode=x64compatible
                    OutputDir=release
                    OutputBaseFilename={{baseName}}-Setup
                    Compression=lzma2
                    WizardStyle=modern
                    [Files]
                    Source: "release\bin\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
                    [Icons]
                    Name: "{autoprograms}\{{p.Name}}"; Filename: "{app}\{{p.Name}}.exe"
                    """;
                File.WriteAllText(Path.Combine(work,"app.iss"), script, Encoding.UTF8);
                log("ISCC.exe · " + setup);
                await Tools.Execute(iscc, ["/Q","app.iss"], work, null, cancel);
                if (!File.Exists(Path.Combine(stage,setup))) throw new IOException(setup);
            }
            cancel.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            Directory.Move(stage, dest);
            return new(Path.Combine(dest, "bin", p.Name + ".exe"), zip == null ? null : Path.Combine(dest,zip),
                       setup == null ? null : Path.Combine(dest,setup));
        }
        finally { if (Directory.Exists(work)) Directory.Delete(work, true); }
    }

    public static Process Start(string exe, string? pipe = null, bool testing = false)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false };
        info.Environment.Remove("THREESTUDIO_DEBUG_PIPE");
        info.Environment.Remove("THREESTUDIO_TEST");
        if (pipe != null) info.Environment["THREESTUDIO_DEBUG_PIPE"] = pipe;
        if (testing) info.Environment["THREESTUDIO_TEST"] = "1";
        return Process.Start(info) ?? throw new IOException(exe);
    }

    public static async Task<int> Debug(string exe, Func<string, Task> onEvent, CancellationToken cancel)
    {
        string name = "ThreeStudio-" + Guid.NewGuid().ToString("N");
        using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var app = Start(exe, name);
        using var running = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var finished = app.WaitForExitAsync();
        try
        {
            var connect = pipe.WaitForConnectionAsync(running.Token);
            if (await Task.WhenAny(finished,connect) == connect)
            {
                await connect;
                using var reader = new StreamReader(pipe,Encoding.UTF8,leaveOpen:true);
                try
                {
                    while (await reader.ReadLineAsync(cancel) is { } info)
                    {
                        var step = onEvent(info).WaitAsync(cancel);
                        if (await Task.WhenAny(step,finished) == finished) break;
                        await step;
                        await pipe.WriteAsync(new byte[] { 1 },cancel);
                    }
                }
                catch (IOException) when (app.HasExited || !pipe.IsConnected) { }
            }
            await finished.WaitAsync(cancel);
            return app.ExitCode;
        }
        finally
        {
            // Cancelled reads can unwind before a registered process-kill callback
            // runs. Own the lifetime here and wait until the EXE has been released.
            await running.CancelAsync();
            if (!app.HasExited)
            {
                try { app.Kill(true); }
                catch (InvalidOperationException) when (app.HasExited) { }
            }
            await finished;
        }
    }

    public static async Task<JsonObject> Test(Project project, string exe, JsonArray steps, CancellationToken cancel)
    {
        string name = "ThreeStudio-" + Guid.NewGuid().ToString("N");
        using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var app = Start(exe, name, testing: true);
        using var time = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        time.CancelAfter(TimeSpan.FromSeconds(30));
        using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
        using var writer = new BinaryWriter(pipe, Encoding.UTF8, leaveOpen: true);
        async Task<JsonObject> State()
        {
            string line = await reader.ReadLineAsync(time.Token) ?? throw new IOException("Application closed during test.");
            return Operations.Obj(JsonNode.Parse(line));
        }
        try
        {
            var connect = pipe.WaitForConnectionAsync(time.Token);
            if (await Task.WhenAny(connect,app.WaitForExitAsync(time.Token)) != connect)
                throw new IOException("Application failed to connect.");
            await connect;
            var state = await State();
            var layouts = project.Layouts().ToList();
            var controls = project.AllControls().ToList();
            foreach (var node in steps)
            {
                var step = Operations.Obj(node);
                var op = Operations.String(step,"op");
                var id = Operations.String(step,"id");
                if (op is "expectForm" or "closeForm")
                {
                    var form = project.Form(id);
                    var visible = state["forms"]![id]!["visible"]!.GetValue<bool>();
                    if (op == "expectForm")
                    {
                        var expected = step["visible"]?.GetValue<bool>() ?? throw new InvalidDataException("Missing visible.");
                        if (visible != expected) throw new InvalidDataException($"{id}.visible: expected {expected}, got {visible}");
                    }
                    else
                    {
                        if (form == project || !visible) throw new InvalidDataException($"Not an open secondary form: {id}");
                        writer.Write(4);
                        writer.Write(layouts.IndexOf(form));
                        writer.Write(0);
                        state = await State();
                    }
                    continue;
                }
                var w = project.Find(id);
                if (op == "expect")
                {
                    var actual = Operations.Obj(state["controls"]?[id]);
                    var expected = Operations.Obj(step["properties"]);
                    foreach (var (key,value) in expected)
                        if (!actual.ContainsKey(key) || !JsonNode.DeepEquals(actual[key],value))
                            throw new InvalidDataException($"{id}.{key}: expected {value}, got {actual[key]}");
                    continue;
                }
                var owner = layouts.First(f => f.Controls.Contains(w));
                if (!state["forms"]![owner.Id]!["visible"]!.GetValue<bool>())
                    throw new InvalidDataException($"Cannot interact with {id} on hidden form {owner.Id}.");
                if (state["controls"]![id]!["visible"]!.GetValue<bool>() == false)
                    throw new InvalidDataException($"Cannot interact with {id} on an inactive page.");
                int action = op switch
                {
                    "setText" when w.Kind is "TextBox" or "TextArea" => 1,
                    "click" when w.Kind is "Button" or "CheckBox" or "RadioButton" or "Canvas" or "Model3D" => 2,
                    "setValue" when w.Kind is "Slider" or "ListBox" or "ComboBox" or "TabControl" or "Model3D" => 3,
                    "click" when w.Kind is "MenuBar" or "ToolBar" => 5,
                    _ => throw new InvalidDataException($"Unsupported step {op} for {w.Kind}")
                };
                int arg = action switch {
                    3 => step["value"]!.GetValue<int>(),
                    5 => step["index"]?.GetValue<int>() ?? throw new InvalidDataException("Specify a command index."),
                    _ => 0
                };
                if (w.Kind == "Model3D" && arg is < 0 or > 2) throw new InvalidDataException("Model3D mode must be 0, 1 or 2.");
                if (action == 5 || w.Kind == "TabControl")
                {
                    var entries = w.Text.Split('|');
                    if (arg < 0 || arg >= entries.Length || (action == 5 && ControlTree.IsSeparator(w,entries[arg])))
                        throw new InvalidDataException($"Invalid index for {id}: {arg}");
                }
                writer.Write(action);
                writer.Write(controls.IndexOf(w));
                if (action == 1)
                {
                    var bytes = Encoding.UTF8.GetBytes(Operations.String(step,"text"));
                    if (bytes.Length > 4*1024*1024) throw new InvalidDataException("Test input exceeds 4 MiB.");
                    writer.Write(bytes.Length);
                    await pipe.WriteAsync(bytes,time.Token);
                }
                else writer.Write(arg);
                state = await State();
            }
            writer.Write(0);
            await app.WaitForExitAsync(time.Token);
            if (app.ExitCode != 0) throw new IOException($"Application exit: {app.ExitCode}");
            return state;
        }
        finally
        {
            if (!app.HasExited)
            {
                app.Kill(true);
                await app.WaitForExitAsync();
            }
        }
    }
}
