using Avalonia.Media;
using TrackManiaMaker.Gui.Controls;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui.Pages;

public sealed partial class SettingsPage : MenuPage
{
    private readonly MainWindow window;

    public SettingsPage(MainWindow window)
    {
        this.window = window;
        InitializeComponent();
        Choose.Click += (_, _) => window.Do(async () => { await window.PickGameFolder(); Shown(); });
        GlobeOn.Click += (_, _) => Globe(true);
        GlobeOff.Click += (_, _) => Globe(false);
    }

    public override string Title => "Settings";
    public override string Subtitle => "Folders and display";
    public override IImage Icon => Icons.Settings;

    public override void Shown()
    {
        var folder = window.CurrentGameFolder;
        Folder.Text = folder ?? "Not found";
        FolderHint.Text = folder is null
            ? @"Usually Documents\TrackMania\Tracks\Challenges. The game makes it when it first runs."
            : $"Maps are saved in its folder {GameFolder.Subfolder}.";
        GlobeOn.Classes.Set("chosen", window.Settings.MovingGlobe);
        GlobeOff.Classes.Set("chosen", !window.Settings.MovingGlobe);
    }

    private void Globe(bool moving)
    {
        window.Save(window.Settings with { MovingGlobe = moving });
        Shown();
    }
}
