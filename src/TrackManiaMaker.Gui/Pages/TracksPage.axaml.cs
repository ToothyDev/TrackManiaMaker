using Avalonia.Media;
using TrackManiaMaker.Gui.Controls;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>All kept tracks, a page of cards at a time.</summary>
public sealed partial class TracksPage : MenuPage
{
    private const int CardsPerPage = 8;
    private const double CardSize = 200;

    private readonly MainWindow window;
    private int page;

    public TracksPage(MainWindow window)
    {
        this.window = window;
        InitializeComponent();
        (Previous.Tag, Next.Tag) = (Icons.Left, Icons.Right);
        Previous.Click += (_, _) => { page--; Shown(); };
        Next.Click += (_, _) => { page++; Shown(); };
    }

    public override string Title => "My Tracks";
    public override string Subtitle => "Choose a track";
    public override IImage Icon => Icons.Tracks;
    public override IReadOnlyList<MenuEntry> Entries =>
    [
        new("New Track", Icons.NewTrack, () => window.Go(new NewTrackPage(window))),
        new("Open a File", Icons.OpenFile, () => window.Do(window.OpenFile)),
    ];

    public override void Shown()
    {
        var tracks = window.Library.List();
        var count = Math.Max(1, (tracks.Count + CardsPerPage - 1) / CardsPerPage);
        page = Math.Clamp(page, 0, count - 1);
        Cards.Children.Clear();
        foreach (var track in tracks.Skip(page * CardsPerPage).Take(CardsPerPage))
            Cards.Children.Add(TrackCard.Make(window, track, CardSize));
        Empty.IsVisible = tracks.Count == 0;
        PageText.Text = $"{page + 1} / {count}";
        (Previous.IsEnabled, Next.IsEnabled) = (page > 0, page < count - 1);
    }
}
