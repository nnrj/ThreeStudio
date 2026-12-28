using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ThreeCore;

public sealed class Widget
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "Button";
    public string Text { get; set; } = "";
    public int X { get; set; } = 24;
    public int Y { get; set; } = 24;
    public int Width { get; set; } = 112;
    public int Height { get; set; } = 32;
    public int Value { get; set; }
    public bool Enabled { get; set; } = true;
    public bool StretchX { get; set; }
    public bool StretchY { get; set; }
    public string Handler { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetForm { get; set; }
    [JsonIgnore] public string Event => Kind switch
    {
        "Slider" or "TextBox" or "TextArea" or "DatePicker" => "change",
        "ComboBox" or "ListBox" => "select",
        "ProgressBar" or "Separator" => "",
        _ => "click"
    };
    public Widget Copy() => (Widget)MemberwiseClone();
}

// The original top-level form stays in place. Older single-window projects keep
// their exact JSON shape and revision until the user adds a secondary form.
public interface IFormLayout
{
    string Id { get; }
    string Title { get; set; }
    int Width { get; set; }
    int Height { get; set; }
    List<Widget> Controls { get; }
}

public sealed class ExtraForm : IFormLayout
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public int Width { get; set; } = 420;
    public int Height { get; set; } = 280;
    public List<Widget> Controls { get; set; } = [];

    public ExtraForm Copy()
    {
        var copy = (ExtraForm)MemberwiseClone();
        copy.Controls = Controls.Select(w => w.Copy()).ToList();
        return copy;
    }
}

public sealed class Project : IFormLayout
{
    public const string Main = "MainForm";
    public const string Hide = "@hide";
    [JsonIgnore] public string Id => Main;
    public int Schema { get; set; } = 1;
    public string Name { get; set; } = "MyApp";
    public string Language { get; set; } = "cpp";
    public string Version { get; set; } = "1.0.0";
    public string Title { get; set; } = "MyApp";
    public int Width { get; set; } = 580;
    public int Height { get; set; } = 380;
    public List<Widget> Controls { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ExtraForm>? Forms { get; set; }
    [JsonIgnore] public string Code { get; set; } = "";
    [JsonIgnore] public string SourceFile => "main." + Languages.ById(Language).Extension;
    public Project Copy()
    {
        var copy = (Project)MemberwiseClone();
        copy.Controls = Controls.Select(w => w.Copy()).ToList();
        copy.Forms = Forms?.Select(f => f.Copy()).ToList();
        return copy;
    }

    public IEnumerable<IFormLayout> Layouts()
    {
        yield return this;
        if (Forms != null)
            foreach (var form in Forms) yield return form;
    }

    // This order is also the native control index and the dispatch table order.
    public IEnumerable<Widget> AllControls() => Layouts().SelectMany(form => form.Controls);
    public IFormLayout Form(string id) => Layouts().FirstOrDefault(f => f.Id == id)
        ?? throw new InvalidDataException($"Unknown form: {id}");
    public string NextFormId()
    {
        int n = 1;
        while (Layouts().Any(f => f.Id.Equals("Form" + n, StringComparison.OrdinalIgnoreCase))) n++;
        return "Form" + n;
    }

    public static readonly string[] Kinds = ["Label", "Button", "TextBox", "TextArea", "CheckBox", "RadioButton",
        "ComboBox", "ListBox", "Slider", "ProgressBar", "DatePicker", "Separator", "Canvas", "Model3D"];

    public static Widget MakeWidget(string kind, string id, int x, int y)
    {
        var (w,h) = kind switch
        {
            "TextArea" or "ListBox" => (220, 104),
            "Canvas" or "Model3D" => (224, 160),
            "Separator" => (200, 4),
            "Label" or "RadioButton" or "CheckBox" => (156, 26),
            "Button" => (108, 34),
            "ProgressBar" => (200, 20),
            _ => (180, 30)
        };
        string text = kind switch
        {
            "ListBox" or "ComboBox" => "One|Two|Three",
            "Label" or "Button" or "RadioButton" or "CheckBox" => id,
            _ => ""
        };
        return new Widget { Id = id, Kind = kind, Text = text, X = x, Y = y, Width = w, Height = h,
            Value = kind is "ProgressBar" or "Slider" ? 45 : 0 };
    }

    public static Project Create(string name, string language, bool sample, bool twoForms = false)
    {
        sample |= twoForms;
        var p = new Project { Name = name, Title = name, Language = language };
        p.Code = Languages.InitialCode(language, sample);
        if (sample)
        {
            p.Controls = [
                new() { Kind = "Label", Id = "title", Text = "Hello, ThreeStudio", X = 36, Y = 32, Width = 300, Height = 36 },
                new() { Kind = "Separator", Id = "line", X = 36, Y = 80, Width = 508, Height = 4, StretchX = true },
                new() { Kind = "Label", Id = "prompt", Text = "Your name", X = 36, Y = 104, Width = 220, Height = 28 },
                new() { Kind = "TextBox", Id = "name", Text = "World", X = 36, Y = 140, Width = 344, Height = 36 },
                new() { Kind = "Button", Id = "go", Text = "Say hello", X = 396, Y = 140, Width = 148, Height = 36, Handler = "on_go" },
                new() { Kind = "Label", Id = "output", Text = "…", X = 36, Y = 204, Width = 508, Height = 40, StretchX = true }
            ];
            p.Height = 284;
            if (twoForms)
            {
                p.Height = 212;
                p.Find("go").TargetForm = "ResultForm";
                var output = p.Find("output");
                p.Controls.Remove(output);
                output.X = 24;
                output.Y = 24;
                output.Width = 372;
                p.Forms = [
                    new() { Id = "ResultForm", Title = "Result", Width = 420, Height = 148, Controls = [
                        output, new() { Kind = "Button", Id = "back", Text = "Back", X = 24, Y = 86,
                                         Width = 128, Height = 36, TargetForm = Hide }
                    ] }
                ];
            }
        }
        p.Validate();
        return p;
    }

    public string NextId(string kind)
    {
        var prefix = char.ToLowerInvariant(kind[0]) + kind[1..];
        int n = 1;
        while (AllControls().Any(c => c.Id.Equals(prefix + n, StringComparison.OrdinalIgnoreCase))) n++;
        return prefix + n;
    }

    public Widget Find(string id) => AllControls().FirstOrDefault(w => w.Id == id)
        ?? throw new InvalidDataException($"Unknown component: {id}");

    public void Validate()
    {
        Languages.ById(Language);
        if (Schema != 1 || Forms?.Count >= 32) throw new InvalidDataException("Expected schema 1 and up to 32 forms.");
        if (!Regex.IsMatch(Name ?? "", @"\A[A-Za-z][A-Za-z0-9_-]{0,63}\z") ||
            Regex.IsMatch(Name!, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$", RegexOptions.IgnoreCase))
            throw new InvalidDataException("Use an ASCII app name starting with a letter (A-Z, 0-9, _ or -).");
        if (!Regex.IsMatch(Version ?? "", @"\A[0-9]{1,5}(\.[0-9]{1,5}){1,3}\z"))
            throw new InvalidDataException("Expected version: 1.0.0");
        var formIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var form in Layouts())
        {
            if (form == null || form.Controls == null || form.Id == null ||
                !Regex.IsMatch(form.Id, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z") || !formIds.Add(form.Id))
                throw new InvalidDataException("Invalid form or duplicate form ID.");
            if (form.Width is < 160 or > 4096 || form.Height is < 96 or > 4096 ||
                form.Title == null || form.Title.Contains('\0'))
                throw new InvalidDataException($"Invalid form {form.Id}. Width 160–4096, height 96–4096.");
        }
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var form in Layouts())
        foreach (var c in form.Controls)
        {
            if (ids.Count == 1024) throw new InvalidDataException("At most 1024 controls per project.");
            if (c is null || !Kinds.Contains(c.Kind) || c.Text is null || c.Text.Contains('\0') || c.Handler is null)
                throw new InvalidDataException("Invalid component, text or handler.");
            if (c.Id == null || !Regex.IsMatch(c.Id, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z") || !ids.Add(c.Id))
                throw new InvalidDataException($"Invalid or duplicate identifier: {c.Id}");
            if (c.Handler.Length != 0 && (c.Event == "" || !Regex.IsMatch(c.Handler, @"\A[A-Za-z_][A-Za-z0-9_]{0,79}\z")))
                throw new InvalidDataException($"Invalid event handler: {c.Handler}");
            if (c.X < 0 || c.Y < 0 || c.Width < 4 || c.Height < 2 || c.Width > form.Width || c.Height > form.Height ||
                c.X > form.Width - c.Width || c.Y > form.Height - c.Height)
                throw new InvalidDataException($"Component outside {form.Id}: {c.Id}");
            if (c.TargetForm is { Length: > 0 } target &&
                (c.Kind != "Button" || target == form.Id ||
                 (target == Hide ? form == this : !Layouts().Any(f => f.Id == target))))
                throw new InvalidDataException($"Invalid button target: {form.Id}.{c.Id} → {target}");
        }
        if (Code is null || Code.Contains('\0')) throw new InvalidDataException("Invalid source.");
    }
}

public static class Wire
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, PropertyNameCaseInsensitive = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    public static readonly JsonSerializerOptions Compact = new(Json) { WriteIndented = false };
    public static string Describe(Project p) => JsonSerializer.Serialize(p, Json);
    public static string Revision(Project p) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(Describe(p) + "\n" + p.Code)));
    public static Project Parse(string text) => JsonSerializer.Deserialize<Project>(text, Json)
        ?? throw new InvalidDataException("Empty project.");
}

public static class ProjectStore
{
    public const string FileName = "project.three";
    static readonly UTF8Encoding Utf8 = new(false, true);

    public static string DirectoryFor(string path) => Path.GetFullPath(File.Exists(path)
        ? Path.GetDirectoryName(Path.GetFullPath(path))! : path);

    public static Project Load(string directory)
    {
        var p = Wire.Parse(File.ReadAllText(Path.Combine(directory, FileName), Utf8));
        p.Code = File.ReadAllText(Path.Combine(directory, p.SourceFile), Utf8);
        p.Validate();
        return p;
    }

    public static void Save(string directory, Project p, string? expectedRevision)
    {
        p.Validate();
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileName);
        string code = Path.Combine(directory, p.SourceFile);
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        if (expectedRevision == null)
        {
            if (File.Exists(path) || File.Exists(code)) throw new IOException("This folder already contains a project or source file.");
        }
        else if (!File.Exists(path) || Wire.Revision(Load(directory)) != expectedRevision)
            throw new IOException("Project changed on disk. Reopen it or save a copy.");
        string token = Guid.NewGuid().ToString("N");
        string backup = code + "." + token + ".bak";
        string layoutTmp = path + "." + token;
        string codeTmp = code + "." + token;
        bool existing = File.Exists(code);
        try
        {
            File.WriteAllText(layoutTmp, Wire.Describe(p) + "\n", Utf8);
            File.WriteAllText(codeTmp, p.Code, Utf8);
            if (existing) File.Replace(codeTmp, code, backup);
            else File.Move(codeTmp, code);
            try { File.Move(layoutTmp, path, true); }
            catch
            {
                if (existing) File.Move(backup, code, true);
                else File.Delete(code);
                throw;
            }
            if (existing) File.Delete(backup);
        }
        finally
        {
            File.Delete(layoutTmp);
            File.Delete(codeTmp);
        }
    }
}
