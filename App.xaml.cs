using System.Windows;
using NotesApp.Services;

namespace NotesApp;

public partial class App : Application
{
    public static SettingsService Settings { get; } = new();
    public static ThemeService Theme { get; } = new();
    public static NoteStorageService Notes { get; } = new();
    public static CodeWorkspaceService CodeWorkspace { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = Settings.Load();
        Theme.Apply(settings.Theme);
    }
}
