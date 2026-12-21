using Avalonia.Controls;
using Avalonia.Media;
using TrackManiaMaker.Gui.Controls;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>The main menu, with the latest tracks beside it.</summary>
public sealed partial class HomePage : MenuPage
{
    private const int LatestTracks = 6;
    private const double CardSize = 136;

    private readonly MainWindow window;

    public HomePage(MainWindow window)
    {
        this.window = window;
        InitializeComponent();
    }

    public override string Title => "Welcome!";
    public override string Subtitle => "Choose an activity";
    public override IImage Icon => Icons.Car;

    public override IReadOnlyList<MenuEntry> Entries =>
    [
        new("New Track", Icons.NewTrack, () => window.Go(new NewTrackPage(window))),
        new("My Tracks", Icons.Tracks, () => window.Go(new TracksPage(window))),
        new("Open a File", Icons.OpenFile, () => window.Do(window.OpenFile)),
    ];

    public override IReadOnlyList<MenuEntry> BottomEntries => [new("Settings", Icons.Settings, () => window.Go(new SettingsPage(window)))];

    public override void Shown()
    {
        List.Children.Clear();
        foreach (var track in window.Library.List().Take(LatestTracks))
            List.Children.Add(TrackCard.Make(window, track, CardSize));
        Latest.IsVisible = List.Children.Count > 0;
    }
}
