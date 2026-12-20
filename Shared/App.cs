using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;

namespace PocketDesk;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}
public sealed class App : Application
{
    public App() { UserAppTheme = AppTheme.Light; }
    protected override Window CreateWindow(IActivationState? activationState)
    {
#if NOTES_APP
        ToolPage page = new NotesPage(new LocalStore(FileSystem.Current.AppDataDirectory, "SideNotes"));
#elif FOCUS_APP
        ToolPage page = new FocusPage(new LocalStore(FileSystem.Current.AppDataDirectory, "FocusFlow"));
#else
        ToolPage page = new LedgerPage(new LocalStore(FileSystem.Current.AppDataDirectory, "PocketLedger"));
#endif
        var window = new Window(new NavigationPage(page) { BarBackgroundColor = Ui.Blue, BarTextColor = Colors.White });
#if WINDOWS
        window.Width = 960; window.Height = 900; window.MinimumWidth = 420; window.MinimumHeight = 600;
#endif
        return window;
    }
}
