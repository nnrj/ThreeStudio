namespace ThreeCore;

public static class SourceInfo
{
    public static IEnumerable<string> Symbols(Project project) => project.Layouts().SelectMany(form =>
        form.Controls.SelectMany(c => new[] { c.Id, c.Handler }).Append(form.Id)).Where(s => s != "").Distinct();

    public static object? Location(Project project,string handler)
    {
        if (Languages.FindHandler(project,handler) is not { } location) return null;
        var (file,offset) = location;
        var text = project.ReadCode(file).AsSpan(0,offset);
        return new { file, offset, line = 1+text.Count('\n'), column = offset-text.LastIndexOf('\n') };
    }

    public static object Analyze(Project project,string file,string prefix)
    {
        string code = project.ReadCode(file);
        var map = new CodeMap(project.Language,code);
        var events = project.Layouts().SelectMany(form => form.Controls.Where(c => c.Handler != "").Select(c =>
            new { form = form.Id, id = c.Id, c.Event, c.Handler, location = Location(project,c.Handler) })).ToArray();
        var suggestions = Symbols(project).Concat(map.Words).Distinct(map.Words.Comparer)
            .Where(s => s.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase);
        return new { revision = Wire.Revision(project), file, length = code.Length, events, suggestions, map.Folds,
            brackets = map.Brackets.Where(pair => pair.Key < pair.Value).Select(pair => new { start = pair.Key, end = pair.Value }) };
    }
}
