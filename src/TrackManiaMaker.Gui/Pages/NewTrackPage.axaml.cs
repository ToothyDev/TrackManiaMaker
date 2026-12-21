using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Gui.Controls;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>Choose style, length and seed, and make a random track.</summary>
public sealed partial class NewTrackPage : MenuPage
{
    /// <summary>From here on fullspeed tracks often take minutes or aren't found (issue #45: the map gets too small).</summary>
    private const int LongFullspeedSeconds = 45;

    private readonly MainWindow window;
    private readonly string environment;
    private TrackType? style;
    private int seconds;

    public NewTrackPage(MainWindow window)
    {
        this.window = window;
        InitializeComponent();
        // One environment so far; a choice goes here once there is a second one.
        environment = window.Workshop.Environments[0];
        var types = window.Workshop.Environment(environment).TrackTypes;
        style = window.Settings.Style is { } last ? types?.Find(last) : null;
        seconds = Math.Clamp(window.Settings.Seconds, TrackWorkshop.MinSeconds, TrackWorkshop.MaxSeconds);

        foreach (var type in (types?.Types.Values.OrderBy(t => t.Id, StringComparer.Ordinal) ?? Enumerable.Empty<TrackType?>()).Prepend(null))
        {
            var button = new Button { Classes = { "choice" }, Content = StyleWords.Name(type?.Id), Tag = type };
            button.Click += (_, _) => { style = type; Update(); };
            StyleList.Children.Add(button);
        }
        (Shorter.Tag, Longer.Tag) = (Icons.Left, Icons.Right);
        Shorter.Click += (_, _) => { seconds -= TrackWorkshop.SecondsStep; Update(); };
        Longer.Click += (_, _) => { seconds += TrackWorkshop.SecondsStep; Update(); };
        Seed.TextChanged += (_, _) => Update();
        Seed.KeyDown += (_, e) => { if (e.Key == Key.Enter && CreateButton.IsEnabled) Create(); };
        CreateButton.Click += (_, _) => Create();
        Update();
    }

    public override string Title => "New Track";
    public override string Subtitle => "Make a random track";
    public override IImage Icon => Icons.NewTrack;

    /// <summary>The seed typed in; null with <c>Ok</c> = none, any will do.</summary>
    private (bool Ok, int? Value) TypedSeed =>
        string.IsNullOrWhiteSpace(Seed.Text) ? (true, null)
        : int.TryParse(Seed.Text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var seed) ? (true, seed) : (false, null);

    private void Update()
    {
        foreach (var button in StyleList.Children.OfType<Button>())
            button.Classes.Set("chosen", ReferenceEquals(button.Tag, style));
        StyleText.Text = StyleWords.Description(style);
        LengthText.Text = $"{seconds} s";
        LengthHint.Text = style?.Id == "fullspeed" && seconds >= LongFullspeedSeconds ? "long fullspeed tracks are hard to find" : "about, for a careful driver";
        Shorter.IsEnabled = seconds > TrackWorkshop.MinSeconds;
        Longer.IsEnabled = seconds < TrackWorkshop.MaxSeconds;
        var (ok, value) = TypedSeed;
        SeedHint.Text = !ok ? $"a whole number up to {int.MaxValue}" : value is null ? "empty: a different track every time" : "the same number makes the same track";
        CreateButton.IsEnabled = ok;
    }

    private void Create()
    {
        window.Save(window.Settings with { Style = style?.Id, Seconds = seconds });
        window.Do(() => window.Create(new TrackRequest(environment, style?.Id, seconds, TypedSeed.Value)));
    }
}
