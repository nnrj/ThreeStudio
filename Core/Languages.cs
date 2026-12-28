using System.Text;
using System.Text.RegularExpressions;

namespace ThreeCore;

public record Language(string Id, string Name, string Extension, string Pattern, string Hello, string Example);

public static class Languages
{
    public static readonly Language[] All =
    [
        new("cpp", "C++20", "cpp", "void @()\n{\n    %\n}\n",
            "std::string text = \"Hello, \";\n    text += ui_get_text(\"name\");\n    ui_set_text(\"output\", text.c_str());",
            "ui_message(\"Hello!\");"),
        new("c", "C17", "c", "void @(void)\n{\n    %\n}\n",
            "char text[4096];\n    snprintf(text, sizeof(text), \"Hello, %s\", ui_get_text(\"name\"));\n    ui_set_text(\"output\", text);",
            "ui_message(\"Hello!\");"),
        new("rust", "Rust", "rs", "fn @() {\n    %\n}\n",
            "set_text(\"output\", &format!(\"Hello, {}\", text(\"name\")));", "message(\"Hello!\");"),
        new("asm", "Assembly · MASM x64", "asm", "@ PROC\n    sub rsp, 40\n    %\n    add rsp, 40\n    ret\n@ ENDP\n",
            "lea rcx, nameId\n    call ui_get_text\n    mov rdx, rax\n    lea rcx, outputId\n    call ui_set_text",
            "lea rcx, greeting\n    call ui_message"),
        new("python", "Python 3", "py", "def @():\n    %\n",
            "set_text('output', 'Hello, ' + text('name'))", "message('Hello!')"),
        new("vbnet", "VB.NET", "vb", "Private Sub @()\n    %\nEnd Sub\n",
            "SetText(\"output\", \"Hello, \" & TextOf(\"name\"))", "Message(\"Hello!\")"),
        new("vb6", "VB6 · Classic Basic subset", "bas", "Private Sub @()\n    %\nEnd Sub\n",
            "output.Caption = \"Hello, \" & name.Text", "MsgBox \"Hello!\""),
        new("csharp", "C#", "cs", "static void @()\n{\n    %\n}\n",
            "SetText(\"output\", \"Hello, \" + TextOf(\"name\"));", "Message(\"Hello!\");"),
        new("java", "Java 22+", "java", "static void @() throws Throwable {\n    %\n}\n",
            "setText(\"output\", \"Hello, \" + text(\"name\"));", "message(\"Hello!\");")
    ];

    public static Language ById(string id) => All.SingleOrDefault(l => l.Id == id)
        ?? throw new InvalidDataException($"Unknown language: {id}");

    public static string InitialCode(string language, bool sample)
    {
        var l = ById(language);
        string header = language switch
        {
            "cpp" => "#include <string>\n#include \"ThreeUI.h\"\n\n",
            "c" => "#include <stdio.h>\n#include \"ThreeUI.h\"\n\n",
            "asm" => ".data\n    greeting db 'Hello!',0\n    nameId db 'name',0\n    outputId db 'output',0\n.code\n\n",
            "vb6" => "Option Explicit\n\n",
            _ => ""
        };
        return header + (sample ? l.Pattern.Replace("@", "on_go").Replace("%", l.Hello) : "");
    }

    // Older callers use a character offset into the main editor buffer.
    public static int HandlerOffset(Project p, string handler) =>
        FindHandler(p,handler) is { } match && match.File == p.SourceFile ? match.Offset : -1;

    public static (string File,int Offset)? FindHandler(Project p, string handler)
    {
        if (handler.Length == 0) return null;
        var name = "(?<handler>" + Regex.Escape(handler) + ")";
        string signature = p.Language switch
        {
            "vbnet" or "vb6" => @"(?i)(?:(?:public|private|friend|shared|static)\s+)*sub\s+" + name + @"\s*\(",
            "asm" => name + @"\s+(?i:proc)\b",
            "rust" => @"(?:pub\s+)?fn\s+" + name + @"\s*\(",
            "python" => @"def\s+" + name + @"\s*\(",
            _ => @"(?:(?:static|public|private|internal|inline|final)\s+)*void\s+" + name + @"\s*\("
        };
        // An earlier file may refer to a handler defined in a later one.
        if (p.Language is "c" or "cpp") signature += @"(?!\s*(?:void\s*)?\)\s*;)";
        var definition = new Regex(@"^[ \t]*" + signature, RegexOptions.Multiline);
        foreach (var (file,code) in p.Sources())
        {
            var match = definition.Match(code);
            if (match.Success) return (file,match.Groups["handler"].Index);
        }
        // Also accept custom signatures such as macro declarations.
        foreach (var (file,code) in p.Sources())
        {
            var match = Regex.Match(code, @"\b" + Regex.Escape(handler) + @"\b");
            if (match.Success) return (file,match.Index);
        }
        return null;
    }

    public static void Bind(Project p, Widget c) => Bind(p,c,null);

    public static void Bind(Project p, Widget c, string? file)
    {
        if (c.Event == "") throw new InvalidDataException("This component has no default event.");
        file ??= p.FileFor(p.Layouts().First(f => f.Controls.Contains(c)).Id);
        var code = p.ReadCode(file).TrimEnd();
        if (c.Handler == "") c.Handler = p.Language == "vb6" ? c.Id + (c.Event == "change" ? "_Change" : "_Click") : "on_" + c.Id;
        var l = ById(p.Language);
        if (FindHandler(p,c.Handler) == null)
            p.SetCode(file,(code.Length == 0 ? "" : code + "\n\n") + l.Pattern.Replace("@", c.Handler).Replace("%", l.Example));
    }

    public static string Generate(Project p, string sdk) => GenerateWithLocations(p,sdk).Text;

    public static string Template(string language, string sdk)
    {
        ById(language);
        string template = File.ReadAllText(Path.Combine(sdk, language + ".in"));
        if (language == "vb6")
        {
            var common = File.ReadAllText(Path.Combine(sdk, "vbnet.in"));
            template = "Imports Microsoft.VisualBasic\n" + common.Replace("/*CODE*/",template);
        }
        return template;
    }

    public static GeneratedSource GenerateWithLocations(Project p, string sdk)
    {
        string template = Template(p.Language,sdk);
        var dispatch = new StringBuilder();
        int index = 0;
        foreach (var form in p.Layouts())
        foreach (var control in form.Controls)
        {
            int i = index++;
            var name = control.Handler;
            if (name == "") continue;
            dispatch.AppendLine(p.Language switch
            {
                "rust" => $"        {i} => {name}(),",
                "asm" => $"    cmp ecx, {i}\n    jne next_{i}\n    jmp {name}\nnext_{i}:",
                "python" => $"    if index == {i}: {name}()",
                "vbnet" => $"        Case {i}\n            {name}()",
                "vb6" => $"        Case {i}\n            Dim priorForm{i} As String = ClassicOwner\n            Try\n                ClassicOwner = \"{form.Id}\"\n                {name}()\n            Finally\n                ClassicOwner = priorForm{i}\n            End Try",
                _ => $"        case {i}: {name}(); break;"
            });
        }
        return new GeneratedSource(p,template.Replace("/*DISPATCH*/", dispatch.ToString()));
    }
}
