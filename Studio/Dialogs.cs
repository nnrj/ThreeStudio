using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using ThreeCore;
using static Studio.L;

namespace Studio;

internal sealed class Dialogs
{
    readonly Window dialog;
    readonly StackPanel content = new();
    readonly StackPanel buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

    Dialogs(Window owner, string title)
    {
        dialog = new Window { Title = T(title), Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 470, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            MaxHeight = SystemParameters.WorkArea.Height - 12, ShowInTaskbar = false, Icon = owner.Icon };
        var main = new DockPanel { Margin = new Thickness(24,18,24,22) };
        DockPanel.SetDock(buttons,Dock.Bottom);
        buttons.Margin = new Thickness(0,22,0,0);
        main.Children.Add(buttons);
        main.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = main;
    }
    void Header(string name) => content.Children.Add(new TextBlock { Text = T(name), Foreground = (Brush)dialog.FindResource("Muted"),
        Margin = new Thickness(0,10,0,5), TextWrapping = TextWrapping.Wrap });
    TextBox Entry(string name, string value)
    {
        Header(name);
        var item = new TextBox { Text = value, MinHeight = 32 };
        content.Children.Add(item);
        return item;
    }
    ComboBox Choice(string name, string[] list, int index)
    {
        Header(name);
        var item = new ComboBox { ItemsSource = list, SelectedIndex = Math.Max(0,index), MinHeight = 32 };
        content.Children.Add(item);
        return item;
    }
    bool Show(string ok, Action apply)
    {
        var cancel = new Button { Content = T("Cancel"), IsCancel = true, MinWidth = 76 };
        var submit = new Button { Content = T(ok), IsDefault = true, MinWidth = 90, Margin = new Thickness(10,0,0,0),
            Style = (Style)dialog.FindResource("Primary") };
        submit.Click += (_,_) =>
        {
            try { apply(); dialog.DialogResult = true; }
            catch (Exception e) { MessageBox.Show(dialog, e.Message, T("Error")); }
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(submit);
        return dialog.ShowDialog() == true;
    }

    public static Project? New(Window owner, string lang)
    {
        var d = new Dialogs(owner,"NewProject");
        var name = d.Entry("Name","MyApp");
        var languages = d.Choice("Language",Languages.All.Select(l => l.Name).ToArray(), Array.FindIndex(Languages.All,l => l.Id == lang));
        var template = d.Choice("Template",[T("Sample"),T("FormsExample"),T("Empty")],0);
        d.dialog.Loaded += (_,_) => { name.Focus(); name.SelectAll(); };
        Project? result = null;
        d.Show("Create",() => result = Project.Create(name.Text.Trim(),Languages.All[languages.SelectedIndex].Id,
            template.SelectedIndex == 0,template.SelectedIndex == 1));
        return result;
    }

    public static CodeModule? NewModule(Window owner, Project project, string current)
    {
        var d = new Dialogs(owner,"AddModule");
        var names = project.Layouts().Select(f => f.Id).Where(id => project.FileFor(id) == project.SourceFile).ToList();
        string extension = "." + Languages.ById(project.Language).Extension;
        string Suggest(string prefix)
        {
            string file = prefix + extension;
            for (int n = 2; project.Sources().Any(s => s.File.Equals(file,StringComparison.OrdinalIgnoreCase)); n++)
                file = prefix + n + extension;
            return file;
        }
        var name = d.Entry("ModuleFile", "");
        var form = d.Choice("ModuleFor",[T("Shared"),.. names],names.IndexOf(current)+1);
        string SuggestName() => Suggest(form.SelectedIndex <= 0 ? "Helpers" : names[form.SelectedIndex-1]);
        string suggested = SuggestName();
        name.Text = suggested;
        form.SelectionChanged += (_,_) =>
        {
            if (name.Text == suggested) name.Text = suggested = SuggestName();
        };
        d.Header("ModuleTip");
        d.dialog.Loaded += (_,_) => { name.Focus(); name.Select(0,name.Text.Length-extension.Length); };
        CodeModule? result = null;
        d.Show("Create", () =>
        {
            string file = name.Text.Trim();
            if (!file.Contains('.')) file += extension;
            Project.CheckFileName(file, project.Language);
            if (project.Sources().Any(s => s.File.Equals(file,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException(T("ModuleFile") + " · " + file);
            result = new() { File = file, Form = form.SelectedIndex == 0 ? null : names[form.SelectedIndex-1] };
        });
        return result;
    }

    public static bool Settings(Window owner, StudioSettings value)
    {
        var d = new Dialogs(owner,"Settings");
        var locale = d.Choice("Interface",Names,Array.IndexOf(Locales,value.Locale));
        var file = d.Entry("Inno Setup  ·  ISCC.exe",value.Inno);
        var row = new DockPanel();
        var browse = new Button { Content = T("Browse"), Margin = new Thickness(6,0,0,0) };
        DockPanel.SetDock(browse,Dock.Right);
        row.Children.Add(browse);
        d.content.Children.Remove(file);
        row.Children.Add(file);
        d.content.Children.Add(row);
        browse.Click += (_,_) =>
        {
            var picker = new OpenFileDialog { Filter = "Inno Setup|ISCC.exe" };
            if (picker.ShowDialog(d.dialog) == true) file.Text = picker.FileName;
        };
        var detect = new Button { Content = T("Auto"), Foreground = (Brush)d.dialog.FindResource("Accent"),
            HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(0,6,0,0) };
        detect.Click += (_,_) => file.Text = "";
        d.content.Children.Add(detect);
        d.content.Children.Add(new Separator { Margin = new Thickness(0,14,0,4) });
        var endpoint = d.Entry("Endpoint",value.Endpoint);
        var model = d.Entry("Model",value.Model);
        var key = d.Entry("Key",value.KeyVariable);
        return d.Show("Save",() =>
        {
            var next = new StudioSettings { Locale = Locales[locale.SelectedIndex], Inno = file.Text.Trim(),
                Endpoint = endpoint.Text.Trim(), Model = model.Text.Trim(), KeyVariable = key.Text.Trim() };
            if (next.Inno.Length > 0 && Tools.Inno(next.Inno) == null) throw new FileNotFoundException("ISCC.exe");
            if (next.KeyVariable.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(next.KeyVariable, "^[a-zA-Z_][a-zA-Z0-9_]*$"))
                throw new InvalidDataException(T("Key"));
            next.Save();
            value.Locale = next.Locale;
            value.Inno = next.Inno;
            value.Endpoint = next.Endpoint;
            value.Model = next.Model;
            value.KeyVariable = next.KeyVariable;
        });
    }
}
