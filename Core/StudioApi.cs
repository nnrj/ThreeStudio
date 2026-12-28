using System.Text.Json;
using System.Text.Json.Nodes;

namespace ThreeCore;

/// <summary>Local automation session. Calls are serialized. Dispose to stop an attached debug process.</summary>
public sealed class StudioApi : IAsyncDisposable
{
    readonly SemaphoreSlim gate = new(1,1);
    EventSession? debugger;
    bool disposed;

    public async Task<object> ExecuteAsync(JsonObject request,Action<string>? log = null,CancellationToken cancel = default)
    {
        await gate.WaitAsync(cancel);
        try
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            log ??= _ => {};
            string op = Operations.String(request,"op");
            if (!op.StartsWith("debug.",StringComparison.Ordinal) || op == "debug.run")
                return await Operations.Execute(request,log,cancel);
            var args = request["args"]?.AsObject() ?? [];
            if (op == "debug.start")
            {
                if (debugger != null)
                {
                    if (!debugger.Finished) throw new InvalidOperationException("Stop the current debug session first.");
                    await debugger.DisposeAsync();
                    debugger = null;
                }
                string directory = ProjectStore.DirectoryFor(Operations.String(request,"project"));
                var project = ProjectStore.Load(directory);
                string revision = Wire.Revision(project);
                if (request["baseRevision"] is JsonNode expected && expected.GetValue<string>() != revision)
                    throw new InvalidOperationException("Revision conflict.");
                var ids = EventSession.ReadBreakpoints(project,args);
                var output = await Builder.Build(project,directory,"build",null,log,cancel);
                cancel.ThrowIfCancellationRequested();
                debugger = new EventSession(project,output.Exe,ids);
                return new { revision, output, status = debugger.Snapshot() };
            }
            var session = debugger ?? throw new InvalidOperationException("Call debug.start in this session first.");
            if (op == "debug.stop")
            {
                await session.DisposeAsync();
                debugger = null;
                return new { state = "stopped" };
            }
            return await session.Command(op,args,cancel);
        }
        finally { gate.Release(); }
    }

    /// <summary>Process one UTF-8 JSON Lines record. Errors are returned in that record's envelope.</summary>
    public async Task<string> SendAsync(string json,Action<string>? log = null,CancellationToken cancel = default)
    {
        JsonNode? id = null;
        try
        {
            var request = Operations.Obj(JsonNode.Parse(json.TrimStart('\uFEFF')));
            if (request["id"] != null)
            {
                if (request["id"] is not JsonValue value || (!value.TryGetValue<string>(out _) && !value.TryGetValue<long>(out _)))
                    throw new InvalidDataException("id must be an integer or a string.");
                id = value;
            }
            var result = await ExecuteAsync(request,log,cancel);
            return JsonSerializer.Serialize(new { id, ok = true, result },Wire.Compact);
        }
        catch (CompilationException e)
        {
            return JsonSerializer.Serialize(new { id, ok = false, error = e.Message, diagnostics = e.Diagnostics },Wire.Compact);
        }
        catch (Exception e)
        {
            return JsonSerializer.Serialize(new { id, ok = false, error = e.Message },Wire.Compact);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            disposed = true;
            if (debugger != null) await debugger.DisposeAsync();
            debugger = null;
        }
        finally { gate.Release(); }
    }
}

internal sealed class EventSession : IAsyncDisposable
{
    readonly object sync = new();
    readonly CancellationTokenSource stop = new();
    readonly Project project;
    readonly Task<int> process;
    HashSet<string> ids;
    bool step;
    TaskCompletionSource? resume;
    TaskCompletionSource next = Signal();
    JsonObject? snapshot;
    int sequence;
    static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public EventSession(Project project,string exe,HashSet<string> ids)
    {
        this.project = project;
        this.ids = ids;
        step = ids.Count == 0;
        process = Builder.Debug(exe,OnEvent,stop.Token);
    }

    public static HashSet<string> ReadBreakpoints(Project project,JsonObject args)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (args["ids"] == null) return ids;
        foreach (var item in args["ids"]!.AsArray())
        {
            var control = project.Find(item?.GetValue<string>() ?? "");
            if (control.Handler == "" && string.IsNullOrEmpty(control.TargetForm))
                throw new InvalidDataException("No event binding for " + control.Id);
            ids.Add(control.Id);
        }
        return ids;
    }

    public bool Finished => process.IsCompleted;
    Task OnEvent(string line)
    {
        var state = Operations.Obj(JsonNode.Parse(line));
        lock (sync)
        {
            if (!step && (Operations.String(state,"phase") != "before" || !ids.Contains(Operations.String(state,"id"))))
                return Task.CompletedTask;
            snapshot = state;
            ++sequence;
            resume = Signal();
            next.TrySetResult();
            return resume.Task;
        }
    }

    public object Snapshot()
    {
        lock (sync)
        {
            if (Finished) return new { state = "exited", exitCode = process.IsCompletedSuccessfully ? (int?)process.Result : null,
                error = process.Exception?.GetBaseException().Message };
            return new { state = resume == null ? "running" : "paused", sequence, ids = ids.ToArray(), snapshot,
                location = snapshot == null ? null : SourceInfo.Location(project,Operations.String(snapshot,"handler")) };
        }
    }

    public async Task<object> Command(string op,JsonObject args,CancellationToken cancel)
    {
        int delay = args["waitMs"]?.GetValue<int>() ?? 0;
        if (delay is < 0 or > 30000) throw new InvalidDataException("waitMs must be 0..30000.");
        Task change;
        lock (sync)
        {
            if (Finished) return Snapshot();
            switch (op)
            {
                case "debug.status": break;
                case "debug.breakpoints":
                    if (args["ids"] == null) throw new InvalidDataException("Supply an ids array.");
                    ids = ReadBreakpoints(project,args);
                    break;
                case "debug.pause": step = true; break;
                case "debug.step":
                case "debug.continue":
                    if (resume == null) throw new InvalidOperationException("The debugger is running.");
                    step = op == "debug.step";
                    next = Signal();
                    snapshot = null;
                    resume.TrySetResult();
                    resume = null;
                    break;
                default: throw new InvalidDataException("Unknown debug command: " + op);
            }
            change = next.Task;
        }
        if (delay != 0)
        {
            try { await Task.WhenAny(process,change).WaitAsync(TimeSpan.FromMilliseconds(delay),cancel); }
            catch (TimeoutException) { }
        }
        return Snapshot();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await stop.CancelAsync();
            await process;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        finally { stop.Dispose(); }
    }
}
