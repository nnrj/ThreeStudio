using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Studio;
using ThreeCore;

internal static class Program
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Render(MainWindow window, string path)
    {
        window.UpdateLayout();
        var surface = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)surface.ActualWidth, (int)surface.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    sealed class FakeModel : HttpMessageHandler
    {
        public bool Invalid;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
            var messages = body.GetProperty("messages");
            Check(body.GetProperty("model").GetString() == "mock" &&
                messages[0].GetProperty("content").GetString()!.Contains("fn on_go") &&
                messages[1].GetProperty("content").GetString() == "Update caption", "AI request");
            string content = Invalid ? """[{"op":"build.run","args":{}}]"""
                : """[{"op":"form.set","args":{"title":"Reviewed"}}]""";
            return new HttpResponseMessage
            {
                Content = JsonContent.Create(new { choices = new[] { new { message = new { content } } } })
            };
        }
    }
    static async Task CheckAssistant()
    {
        var model = new FakeModel();
        using var http = new HttpClient(model);
        var settings = new StudioSettings { Model = "mock", Endpoint = "https://example.invalid/mock" };
        var project = Project.Create("Original","rust",true);
        var edits = await Assistant.Propose(settings,project,"Update caption",CancellationToken.None,http);
        Check(project.Title == "Original" && Operations.Apply(project,edits).Title == "Reviewed", "proposal preview");
        model.Invalid = true;
        try
        {
            await Assistant.Propose(settings,project,"Update caption",CancellationToken.None,http);
            throw new Exception("Unexpected model command accepted.");
        }
        catch (InvalidDataException e) when (e.Message.Contains("build.run")) { }
        Console.WriteLine("Offline assistant proposal, validation and command filtering OK");
    }

    [STAThread]
    public static void Main(string[] args)
    {
        var root = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(root);
        CheckAssistant().GetAwaiter().GetResult();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("/ThreeStudio;component/Theme.xaml", UriKind.Relative) };
        Check(L.Resolve("zh-HK") == "zh-Hant" && L.Resolve("zh-CN") == "zh-Hans" &&
              L.Resolve("ru-RU") == "ru" && L.Resolve("de-DE") == "en","locale resolution");
        foreach (string lang in L.Locales.Skip(1))
        {
            L.Use(lang);
            var window = new MainWindow(new StudioSettings { Locale = lang })
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Top = -20000, Left = -20000,
                Width = lang == "ru" ? 990 : 1330, Height = 820, ShowInTaskbar = false, ShowActivated = false
            };
            window.Show();
            window.Dispatcher.Invoke(() => {}, DispatcherPriority.ApplicationIdle);
            T Find<T>(string name) where T : FrameworkElement => (T)window.FindName(name);
            var art = Find<Canvas>("Artboard");
            var tabs = Find<WrapPanel>("Tabs").Children.OfType<Button>().ToList();
            var tools = Find<StackPanel>("Toolbox").Children.OfType<Button>().ToList();
            Check(art.Children.Count == 6 && tools.Count == Project.Kinds.Length, "sample and toolbox");
            if (lang is "zh-Hans" or "ru") Render(window,Path.Combine(root, lang + ".png"));
            Click(tools[1]);
            Check(art.Children.Count == 7,"button insertion");
            var inspector = Find<StackPanel>("Inspector");
            var entry = inspector.Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<TextBox>()).First();
            entry.Text = "launch";
            Click(inspector.Children.OfType<Button>().First());
            Click(inspector.Children.OfType<Button>().Last());
            var source = Find<TextBox>("Source");
            Check(source.Text.Contains("on_launch"), "event stub");
            Click(tabs[2]);
            var json = Find<TextBox>("Description");
            var parsed = Wire.Parse(json.Text);
            Check(parsed.Find("launch").Handler == "on_launch", "binding");
            parsed.Title = "Edited form";
            json.Text = Wire.Describe(parsed);
            Click(tabs[0]);
            var caption = Find<TextBlock>("FormCaption");
            Check(caption.Text == parsed.Title, "JSON to form");
            var actions = Find<WrapPanel>("Toolbar").Children.OfType<Button>().ToList();
            Click(actions[4]);
            Check(caption.Text != parsed.Title, "undo");
            Click(actions[5]);
            Check(caption.Text == parsed.Title, "redo");
            if (lang == "en") Render(window,Path.Combine(root,"selection.png"));
            var dir = Path.Combine(root,Guid.NewGuid().ToString("N"));
            var saved = Project.Create("Custom","rust",true);
            ProjectStore.Save(dir,saved,null);
            window.OpenProject(dir);
            Click(tabs[1]);
            Check(source.Text.Contains("fn on_go"),"open persisted Rust form");
            source.AppendText("\n// saved");
            Click(actions[2]);
            Check(ProjectStore.Load(dir).Code.EndsWith("// saved"),"save external event file");
            window.Close();
            Console.WriteLine(lang + " OK");
        }
        app.Shutdown();
    }
}
