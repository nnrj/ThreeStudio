namespace ThreeCore;

// UTF-16 offsets into the original file, including its exact line delimiters.
// This is a lexical aid for editing incomplete files, independent of the compiler.
public sealed class CodeMap
{
    public enum Kind { Keyword, Literal, Comment, Number, Api, Property, Call }
    public readonly record struct Token(int Start, int End, Kind Style);
    public readonly record struct Region(int Start, int End);
    public List<Token> Tokens { get; } = [];
    public List<Region> Folds { get; } = [];
    public Dictionary<int,int> Brackets { get; } = [];
    public HashSet<string> Words { get; }
    public string Mode { get; }
    public string Comment => Mode switch
    {
        "python" => "#", "vbnet" or "vb6" => "'", "asm" => ";", "json" => "", _ => "//"
    };
    readonly HashSet<string> keywords;
    readonly HashSet<string> api;

    public CodeMap(string mode, string text)
    {
        Mode = mode;
        var comparer = mode is "vbnet" or "vb6" or "asm" ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        keywords = new(KeywordList(mode).Split(' ',StringSplitOptions.RemoveEmptyEntries),comparer);
        api = new(Methods(mode),comparer);
        Words = new(keywords,comparer);
        Words.UnionWith(api);
        if (mode == "json") Words.UnionWith("schema name language title width height controls forms modules id type text x y handler parent items anchor file form".Split(' '));
        Scan(text);
    }

    static string KeywordList(string mode)
    {
        const string common = "if else for while do return break continue switch case default void const static int float double char long short unsigned struct enum true false ";
        return mode switch
        {
            "json" => "true false null",
            "asm" => "PROC ENDP PUBLIC EXTERN EQU DWORD QWORD PTR call ret lea mov movzx push pop db dw dd dq add sub xor or and cmp test jmp je jne jz jnz inc dec rax rbx rcx rdx r8 r9 rsp rbp eax ecx edx",
            "python" => "def class import from as return yield if elif else while for in break continue with async await pass try except finally raise lambda global nonlocal True False None and or not is assert del",
            "rust" => "as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while bool char str String usize i32 u32 Some None Ok Err",
            "vbnet" or "vb6" => "Public Private Friend Sub End Function As Dim New Const String Integer Long Double Boolean Variant Object ByVal ByRef Optional If Then Else ElseIf Select Case For To Next Each In While Wend Do Until Loop Exit Call Return True False Nothing Not And Or Is Mod Try Catch Finally Throw Set With Me",
            "c" => common + "auto typedef union extern inline sizeof volatile signed NULL include define",
            "cpp" => common + "auto class bool template using namespace public private protected virtual new delete nullptr this try catch throw extern inline sizeof include define typename constexpr",
            _ => common + "class interface public private protected new this null try catch finally throw throws import package using namespace var bool boolean string String final override async await foreach in out ref"
        };
    }

    static IEnumerable<string> Methods(string mode)
    {
        if (mode == "json") yield break;
        if (mode == "vb6")
            foreach (var name in "Caption Text Enabled SetFocus ListIndex Show Hide Visible Unload MsgBox vbChecked vbUnchecked vbCrLf Trim Left Right Len Mid CStr".Split(' '))
                yield return name;
        foreach (var method in "text set_text message value set_value enable enabled focus close show_form hide_form form_visible clear line rect ellipse draw_text".Split(' '))
        {
            string pascal = string.Concat(method.Split('_').Select(s => char.ToUpperInvariant(s[0]) + s[1..]));
            yield return mode switch
            {
                "c" or "cpp" or "asm" => "ui_" + (method == "text" ? "get_text" : method),
                "vb6" or "vbnet" or "csharp" => method == "text" ? "TextOf" : pascal,
                "java" => char.ToLowerInvariant(pascal[0]) + pascal[1..],
                _ => method
            };
        }
    }

    public static bool IsWord(char c) => c == '_' || char.IsLetterOrDigit(c);

    public int FirstToken(int offset)
    {
        int lo = 0, hi = Tokens.Count;
        while (lo < hi)
        {
            int mid = (lo+hi)/2;
            if (Tokens[mid].End <= offset) lo = mid+1;
            else hi = mid;
        }
        return lo;
    }

    public Kind? At(int offset)
    {
        int i = FirstToken(offset);
        return i < Tokens.Count && Tokens[i].Start <= offset ? Tokens[i].Style : null;
    }

    void Scan(string text)
    {
        bool basic = Mode is "vbnet" or "vb6", python = Mode == "python", asm = Mode == "asm";
        bool slash = Comment == "//";
        int n = text.Length;
        char Peek(int p) => p < n ? text[p] : '\0';
        int Skip(int p) { while (Peek(p) is ' ' or '\t') ++p; return p; }
        var pairs = new Stack<(int Offset,char Close)>();
        var blocks = new Stack<(int Offset,int Indent)>();
        int lastCode = 0;
        for (int line = 0; line < n;)
        {
            int end = text.AsSpan(line).IndexOfAny('\r','\n');
            end = end < 0 ? n : line+end;
            int first = Skip(line), codeEnd = first;
            int p = first;
            while (p < end)
            {
                int start = p;
                char c = text[p++];
                if (char.IsWhiteSpace(c)) continue;
                if ((slash && c == '/' && Peek(p) == '/') || (python && c == '#') ||
                    (basic && c == '\'') || (asm && c == ';'))
                {
                    Tokens.Add(new(start,end,Kind.Comment));
                    break;
                }
                if (slash && c == '/' && Peek(p) == '*')
                {
                    int close = text.IndexOf("*/",p+1,StringComparison.Ordinal);
                    p = close < 0 ? n : close+2;
                    Tokens.Add(new(start,p,Kind.Comment));
                    if (p > end) Folds.Add(new(start,p));
                }
                else if (c == '"' || (c == '\'' && Mode != "json" &&
                    !(Mode == "rust" && IsWord(Peek(p)) && Peek(p+1) != '\'')))
                {
                    bool triple = python && Peek(p) == c && Peek(p+1) == c;
                    bool verbatim = Mode == "csharp" && start > 0 && text[start-1] == '@';
                    if (triple) p += 2;
                    int limit = triple || verbatim ? n : end;
                    while (p < limit)
                    {
                        char ch = text[p++];
                        if (ch == '\\' && !verbatim && !basic && !asm && p < limit) { ++p; continue; }
                        if (ch != c) continue;
                        if (triple)
                        {
                            if (Peek(p) != c || Peek(p+1) != c) continue;
                            p += 2;
                        }
                        else if ((basic || verbatim || asm) && Peek(p) == c) { ++p; continue; }
                        break;
                    }
                    Tokens.Add(new(start,p,Mode == "json" && Peek(Skip(p)) == ':' ? Kind.Property : Kind.Literal));
                    codeEnd = p;
                }
                else if (IsWord(c))
                {
                    while (p < end && IsWord(text[p])) ++p;
                    string word = text[start..p];
                    if (char.IsDigit(c)) Tokens.Add(new(start,p,Kind.Number));
                    else if (keywords.Contains(word)) Tokens.Add(new(start,p,Kind.Keyword));
                    else if (api.Contains(word)) Tokens.Add(new(start,p,Kind.Api));
                    else
                    {
                        if (Peek(Skip(p)) == '(') Tokens.Add(new(start,p,Kind.Call));
                        if (word.Length <= 80 && Words.Count < 2048 && Mode != "json") Words.Add(word);
                    }
                    codeEnd = p;
                }
                else
                {
                    int index = "([{".IndexOf(c);
                    if (index >= 0) pairs.Push((start,")]}"[index]));
                    else if (pairs.TryPeek(out var top) && top.Close == c)
                    {
                        pairs.Pop();
                        Brackets[start] = top.Offset;
                        Brackets[top.Offset] = start;
                        if (top.Offset < line && (c == '}' || (Mode == "json" && c == ']')))
                            Folds.Add(new(top.Offset,p));
                    }
                    codeEnd = p;
                }
                if (p > end)
                {
                    // Continue after the multiline token on the line where it ended.
                    int next = text.AsSpan(p).IndexOfAny('\r','\n');
                    end = next < 0 ? n : p + next;
                }
            }
            if (codeEnd > first && (python || asm || basic))
            {
                int indent = first-line;
                if (python)
                {
                    while (blocks.TryPeek(out var block) && indent <= block.Indent)
                        Finish(lastCode);
                }
                var statement = text[first..codeEnd];
                if (EndsBlock(Mode,statement) && blocks.Count > 0) Finish(codeEnd);
                if (OpensBlock(Mode,statement)) blocks.Push((codeEnd,indent));
                lastCode = codeEnd;
            }
            line = end + (Peek(end) == '\r' && Peek(end+1) == '\n' ? 2 : 1);
        }
        while (python && blocks.Count > 0) Finish(lastCode);
        Folds.Sort((a,b) => a.Start.CompareTo(b.Start));

        void Finish(int end)
        {
            int start = blocks.Pop().Offset;
            if (end > start) Folds.Add(new(start,end));
        }
    }

    static bool EndsBlock(string mode,string s)
    {
        if (mode == "asm") return s.EndsWith(" ENDP",StringComparison.OrdinalIgnoreCase);
        return mode is "vbnet" or "vb6" &&
            s.Split(' ',2)[0].ToUpperInvariant() is "END" or "NEXT" or "LOOP" or "WEND";
    }

    public static bool OpensBlock(string mode,string line)
    {
        var s = line.Trim();
        if (s.Length == 0) return false;
        if (mode == "python") return s.EndsWith(':');
        if (mode == "asm") return s.EndsWith(" PROC",StringComparison.OrdinalIgnoreCase);
        if (mode is "vbnet" or "vb6")
        {
            var parts = s.ToUpperInvariant().Split([' ','\t'],StringSplitOptions.RemoveEmptyEntries);
            return (parts[0] != "END" && (parts.Contains("SUB") || parts.Contains("FUNCTION"))) ||
                parts[0] is "DO" or "WHILE" or "FOR" or "SELECT" or "WITH" or "TRY" ||
                (parts[0] == "IF" && parts[^1] == "THEN");
        }
        return s[^1] is '{' or '[' or '(';
    }
}
