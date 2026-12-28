using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ThreeCore;

public sealed class CodeModule
{
    public string File { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Form { get; set; }
    [JsonIgnore] public string Code { get; set; } = "";
    // An existing file opened by the designer but not yet saved to the project.
    // Never accept a baseline supplied by a JSON edit.
    internal (string Path, string Text)? Imported { get; set; }
    public CodeModule Copy() => (CodeModule)MemberwiseClone();
}

public sealed partial class Project
{
    // Only file names and optional form associations appear in project.three.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CodeModule>? Modules { get; set; }

    public IEnumerable<(string File, string Code)> Sources()
    {
        yield return (SourceFile, Code);
        if (Modules != null)
            foreach (var module in Modules) yield return (module.File, module.Code);
    }

    public Dictionary<string,string> ModuleCode() =>
        Modules?.ToDictionary(m => m.File, m => m.Code) ?? [];

    public CodeModule Module(string file) => Modules?.Find(m => m.File == file)
        ?? throw new InvalidDataException("Unknown module: " + file);
    public string FileFor(string form) => Modules?.Find(m => m.Form == form)?.File ?? SourceFile;
    public string ReadCode(string file) => file == SourceFile ? Code : Module(file).Code;
    public void SetCode(string file, string code)
    {
        if (file == SourceFile) Code = code;
        else Module(file).Code = code;
    }

    public void RestoreSources(Project from)
    {
        Code = from.Code;
        foreach (var module in Modules ?? [])
        {
            var original = from.Modules?.Find(m => m.File.Equals(module.File,StringComparison.OrdinalIgnoreCase));
            if (original == null) continue;
            module.Code = original.Code;
            module.Imported = original.Imported;
        }
    }

    public static void CheckFileName(string file, string language)
    {
        // Keep all modules next to project.three, including on Windows with its
        // case-insensitive paths, device names and alternate data streams.
        if (string.IsNullOrEmpty(file) || !Regex.IsMatch(file, @"\A[A-Za-z_][A-Za-z0-9_-]{0,63}\.[a-z]+\z") ||
            Path.GetExtension(file) != "." + Languages.ById(language).Extension ||
            Regex.IsMatch(file, @"\A(?:main|CON|PRN|AUX|NUL|COM\d|LPT\d)\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("Invalid module file name: " + file);
    }

    void ValidateSources()
    {
        if (Code == null || Code.Contains('\0')) throw new InvalidDataException("Invalid source.");
        if (Modules == null) return;
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var forms = new HashSet<string>();
        foreach (var m in Modules)
        {
            if (m == null || m.Code == null || m.Code.Contains('\0')) throw new InvalidDataException("Invalid module.");
            CheckFileName(m.File, Language);
            if (!files.Add(m.File)) throw new InvalidDataException("Duplicate module: " + m.File);
            if (m.Form == null) continue;
            Form(m.Form);
            if (!forms.Add(m.Form)) throw new InvalidDataException("Form already has a module: " + m.Form);
        }
    }
}
