using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(new TrackWorkshop(DataFolder.FromResources(typeof(App).Assembly)), AppStorage.Portable, () => UpdateCheck.Find(AppInfo.Version));
        base.OnFrameworkInitializationCompleted();
    }
}
