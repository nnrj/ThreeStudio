using System.Text;
using System.Text.RegularExpressions;

namespace ThreeCore;

// A small source front end for classic form event modules. Never rewrite the
// user's .bas files. Keep one output line per input line for diagnostics.
internal static class ClassicBasic
{
    const RegexOptions IgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex Header = new(@"^\s*(?:Option\s+Explicit\b|Attribute\s+VB_\w+\s*=|Rem(?:\s|$))", IgnoreCase);
    static readonly Regex Statement = new(@"^\s*(?:Call\s+)?MsgBox\s+(?<value>.+)$",IgnoreCase);
    static readonly Regex Tokens = new("""
        "(?:[^"]|"")*" | '.*$ |
        \bUnload\s+(?<unload>\w+)\b |
        \b(?<type>As\s+)(?<name>Integer|Long|Variant|Currency)\b |
        \b(?<function>Trim|LTrim|RTrim|Left|Right|Mid|UCase|LCase|Chr|Str|Space|String|Format|Environ)\$ |
        \b(?:(?<owner>\w+)\.)?(?<object>\w+)\.(?<property>Caption|Text|ListIndex|Value|Enabled|SetFocus|Show|Hide|Visible)\b
        """,IgnoreCase | RegexOptions.IgnorePatternWhitespace);

    public static string Translate(Project project,string file,string source)
    {
        var controls = project.AllControls().ToDictionary(c => c.Id,StringComparer.OrdinalIgnoreCase);
        var forms = project.Layouts().ToDictionary(f => f.Id,StringComparer.OrdinalIgnoreCase);
        var output = new StringBuilder();
        int number = 0;
        foreach (string line in source.ReplaceLineEndings("\n").Split('\n'))
        {
            if (++number > 1) output.Append('\n');
            if (Header.IsMatch(line)) { output.Append("' ").Append(line); continue; }
            string comment = "";
            string body = Tokens.Replace(line,m =>
            {
                if (m.Value[0] == '"') return m.Value;
                if (m.Value[0] == '\'') { comment = m.Value; return ""; }
                if (m.Groups["type"].Success)
                    return m.Groups["type"].Value + (m.Groups["name"].Value.ToUpperInvariant() switch
                    {
                        "INTEGER" => "Short", "LONG" => "Integer", "CURRENCY" => "Decimal", _ => "Object"
                    });
                if (m.Groups["function"].Success) return "Microsoft.VisualBasic." + m.Groups["function"].Value;
                string Reference(string id)
                {
                    if (id.Equals("Me",StringComparison.OrdinalIgnoreCase)) return "ClassicOwner";
                    if (forms.TryGetValue(id,out var target)) return "\"" + target.Id + "\"";
                    throw Error("Unknown form " + id);
                }
                if (m.Groups["unload"].Success) return "ClassicUnload(" + Reference(m.Groups["unload"].Value) + ")";
                string id = m.Groups["object"].Value, prop = m.Groups["property"].Value;
                if (prop.ToUpperInvariant() is "SHOW" or "HIDE" or "VISIBLE")
                    return "ClassicItem(" + Reference(id) + ")." + prop;
                if (!controls.TryGetValue(id,out var widget)) return m.Value;
                if (m.Groups["owner"].Success)
                {
                    string owner = m.Groups["owner"].Value;
                    if (!owner.Equals("Me",StringComparison.OrdinalIgnoreCase) &&
                        (!forms.TryGetValue(owner,out var form) || !form.Controls.Contains(widget)))
                        throw Error("Unknown control " + owner + "." + id);
                }
                return "ClassicItem(\"" + widget.Id + "\")." + prop;
            });
            var message = Statement.Match(body);
            if (message.Success) body = "Message(CStr(" + message.Groups["value"].Value + "))";
            output.Append(body).Append(comment);
        }
        return output.ToString();

        CompilationException Error(string message)
        {
            var description = $"{file}({number}) · {message}";
            return new(new InvalidDataException(description),[new(file,number,1,message)]);
        }
    }
}
