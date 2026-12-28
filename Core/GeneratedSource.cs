using System.Text;
using System.Text.RegularExpressions;

namespace ThreeCore;

public record SourceDiagnostic(string File, int Line, int Column, string Message);

public sealed class CompilationException(Exception inner, IReadOnlyList<SourceDiagnostic> diagnostics)
    : Exception(inner.Message, inner)
{
    public IReadOnlyList<SourceDiagnostic> Diagnostics { get; } = diagnostics;
}

// Each SDK embeds event code into one translation unit. Keep track of the user's
// line numbers even when the compiler only knows about the generated wrapper.
public sealed class GeneratedSource
{
    readonly record struct Section(string File, int Start, int Count);
    readonly List<Section> sections = [];
    readonly bool namedLines;
    public string Text { get; }

    public GeneratedSource(Project p, string template)
    {
        const string marker = "/*CODE*/";
        int pos = template.IndexOf(marker,StringComparison.Ordinal);
        if (pos < 0) throw new InvalidDataException("Missing SDK source marker.");
        namedLines = p.Language is "c" or "cpp" or "csharp";
        var output = new StringBuilder(template[..pos]);
        int line = 1 + template.AsSpan(0,pos).Count('\n');
        foreach (var (file,code) in p.Sources())
        {
            if (sections.Count != 0)
            {
                output.Append("\n\n");
                line += 2;
                if (namedLines)
                {
                    output.Append("#line 1 \"").Append(file).Append("\"\n");
                    line++;
                }
            }
            int newlines = code.AsSpan().Count('\n');
            sections.Add(new(file,line,newlines+1));
            line += newlines;
            output.Append(p.Language == "vb6" ? ClassicBasic.Translate(p,file,code) : code);
        }
        output.Append(template.AsSpan(pos+marker.Length));
        Text = output.ToString();
    }

    static readonly Regex Microsoft = new(@"^(?:.*[\\/])?(?<file>[\w-]+\.\w+)\((?<line>\d+)(?:,(?<col>\d+))?\)\s*:\s*(?<message>.*)$");
    static readonly Regex Colon = new(@"^(?:.*[\\/])?(?<file>[\w-]+\.\w+):(?<line>\d+):(?:(?<col>\d+)(?::|$))?\s*(?<message>.*)$");
    static readonly Regex Python = new(@"^File ""(?<file>app\.py)"", line (?<line>\d+)");

    public IReadOnlyList<SourceDiagnostic> Diagnostics(string raw, string generatedFile)
    {
        var result = new List<SourceDiagnostic>();
        var lines = raw.ReplaceLineEndings("\n").Split('\n');
        string lastError = "";
        foreach (string original in lines)
        {
            string text = original.Trim();
            if (text.StartsWith("error",StringComparison.Ordinal)) lastError = text;
            if (text.StartsWith("warning",StringComparison.Ordinal)) lastError = "";
            if (text.StartsWith("--> ")) text = text[4..];
            var match = Microsoft.Match(text);
            if (!match.Success) match = Colon.Match(text);
            if (!match.Success) match = Python.Match(text);
            if (!match.Success || !int.TryParse(match.Groups["line"].Value, out int line) || line < 1) continue;
            int.TryParse(match.Groups["col"].Value, out int column);
            string file = match.Groups["file"].Value;
            string message = match.Groups["message"].Value;
            if (message.StartsWith("warning",StringComparison.OrdinalIgnoreCase)) continue;
            if (file == "app.py") message = lines[^1].Trim();
            if (message == "") message = lastError;
            if (message == "") continue;

            if (namedLines)
            {
                var section = sections.Find(s => s.File.Equals(file,StringComparison.OrdinalIgnoreCase));
                if (line > section.Count) continue;
                file = section.File;
            }
            else
            {
                if (!file.Equals(generatedFile,StringComparison.OrdinalIgnoreCase)) continue;
                var section = sections.Find(s => line >= s.Start && line < s.Start+s.Count);
                if (section.Count == 0) continue;
                file = section.File;
                line = line - section.Start + 1;
            }
            result.Add(new(file,line,Math.Max(1,column),message));
        }
        return result;
    }
}
