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
    [JsonIgnore] public string Event => Kind switch
    {
        "Slider" or "TextBox" or "TextArea" or "DatePicker" => "change",
        "ComboBox" or "ListBox" => "select",
        "ProgressBar" or "Separator" => "",
        _ => "click"
    };
    public Widget Copy() => (Widget)MemberwiseClone();
}

public sealed class Project
{
    public int Schema { get; set; } = 1;
    public string Name { get; set; } = "MyApp";
    public string Language { get; set; } = "cpp";
    public string Version { get; set; } = "1.0.0";
    public string Title { get; set; } = "MyApp";
    public int Width { get; set; } = 580;
    public int Height { get; set; } = 380;
    public List<Widget> Controls { get; set; } = [];
    [JsonIgnore] public string Code { get; set; } = "";
    [JsonIgnore] public string SourceFile => "main." + Languages.ById(Language).Extension;
    public Project Copy()
    {
        var copy = (Project)MemberwiseClone();
        copy.Controls = Controls.Select(w => w.Copy()).ToList();
        return copy;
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

    public static Project Create(string name, string language, bool sample)
    {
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
        }
        p.Validate();
        return p;
    }

    public string NextId(string kind)
    {
        var prefix = char.ToLowerInvariant(kind[0]) + kind[1..];
        int n = 1;
        while (Controls.Any(c => c.Id.Equals(prefix + n, StringComparison.OrdinalIgnoreCase))) n++;
        return prefix + n;
    }

    public Widget Find(string id) => Controls.FirstOrDefault(w => w.Id == id)
        ?? throw new InvalidDataException($"Unknown component: {id}");

    public void Validate()
    {
        Languages.ById(Language);
        if (Schema != 1 || Controls is null || Controls.Count > 1024) throw new InvalidDataException("Invalid project schema or control count.");
        if (!Regex.IsMatch(Name ?? "", @"\A[A-Za-z][A-Za-z0-9_-]{0,63}\z") ||
            Regex.IsMatch(Name!, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$", RegexOptions.IgnoreCase))
            throw new InvalidDataException("Use an ASCII app name starting with a letter (A-Z, 0-9, _ or -).");
        if (!Regex.IsMatch(Version ?? "", @"\A[0-9]{1,5}(\.[0-9]{1,5}){1,3}\z"))
            throw new InvalidDataException("Expected version: 1.0.0");
        if (Width is < 160 or > 4096 || Height is < 96 or > 4096 || Title == null || Title.Contains('\0'))
            throw new InvalidDataException("Invalid form. Width 160–4096, height 96–4096.");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in Controls)
        {
            if (c is null || !Kinds.Contains(c.Kind) || c.Text is null || c.Text.Contains('\0') || c.Handler is null)
                throw new InvalidDataException("Invalid component, text or handler.");
            if (c.Id == null || !Regex.IsMatch(c.Id, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z") || !ids.Add(c.Id))
                throw new InvalidDataException($"Invalid or duplicate identifier: {c.Id}");
            if (c.Handler.Length != 0 && (c.Event == "" || !Regex.IsMatch(c.Handler, @"\A[A-Za-z_][A-Za-z0-9_]{0,79}\z")))
                throw new InvalidDataException($"Invalid event handler: {c.Handler}");
            if (c.X < 0 || c.Y < 0 || c.Width < 4 || c.Height < 2 || c.Width > Width || c.Height > Height ||
                c.X > Width - c.Width || c.Y > Height - c.Height)
                throw new InvalidDataException($"Component outside form: {c.Id}");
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
