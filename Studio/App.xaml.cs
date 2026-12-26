using System.Globalization;
using System.Windows;
using System.IO;
using ThreeCore;

namespace Studio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var settings = StudioSettings.Load();
        L.Use(settings.Locale);
        var studio = new MainWindow(settings);
        MainWindow = studio;
        if (e.Args.Length > 0) studio.OpenProject(e.Args[0]);
        studio.Show();
    }
}

public static class L
{
    public static readonly string[] Locales = ["auto","en","zh-Hans","zh-Hant","ja","fr","ru"];
    public static readonly string[] Names = ["","English","简体中文","繁體中文","日本語","Français","Русский"];
    static readonly Dictionary<string,string> Values = new();
    public static string T(string key) => Values.GetValueOrDefault(key, key);

    public static string Resolve(string tag)
    {
        if (tag.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            if (tag.Contains("Hans", StringComparison.OrdinalIgnoreCase)) return "zh-Hans";
            return tag.Split('-').Any(x => x.ToLowerInvariant() is "hant" or "mo" or "tw" or "hk") ? "zh-Hant" : "zh-Hans";
        }
        string lang = tag.Split('-')[0].ToLowerInvariant();
        return lang is "ja" or "fr" or "ru" ? lang : "en";
    }
    public static void Use(string locale)
    {
        string lang = Resolve(locale == "auto" ? CultureInfo.CurrentUICulture.Name : locale);
        int index = Array.IndexOf(Locales, lang);
        using var stream = typeof(L).Assembly.GetManifestResourceStream("ThreeStudio.Languages.txt")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            var row = line.Split('|');
            if (row.Length != Locales.Length) throw new InvalidDataException(line);
            Values[row[0]] = row[index];
            Application.Current.Resources["i" + row[0]] = row[index];
        }
        Names[0] = T("System");
    }
}
