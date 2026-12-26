using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Gui.Controls;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>Choose style, length and seed, and make a random track.</summary>
public sealed partial class NewTrackPage : MenuPage
{
    /// <summary>From here on a track can take very long or not be found (up to 120 s nearly every seed has one, decision 205).</summary>
    private const int LongSeconds = 125;

    private const int SecondsStep = 5;

    private readonly MainWindow window;
    private readonly string environment;
    private TrackType? style;

    public NewTrackPage(MainWindow window)
    {
        this.window = window;
        InitializeComponent();
        // One environment so far; a choice goes here once there is a second one.
        environment = window.Workshop.Environments[0];
        var types = window.Workshop.Environment(environment).TrackTypes;
        style = window.Settings.Style is { } last ? types?.Find(last) : null;
        Length.Text = window.Settings.Seconds.ToString(CultureInfo.InvariantCulture);

        foreach (var type in (types?.Types.Values.OrderBy(t => t.Id, StringComparer.Ordinal) ?? Enumerable.Empty<TrackType?>()).Prepend(null))
        {
            var button = new Button { Classes = { "choice" }, Content = Label(type?.Id), Tag = type };
            button.Click += (_, _) => { style = type; Update(); };
            StyleList.Children.Add(button);
        }
        (Shorter.Tag, Longer.Tag) = (Icons.Left, Icons.Right);
        Shorter.Click += (_, _) => Step(-SecondsStep);
        Longer.Click += (_, _) => Step(SecondsStep);
        foreach (var box in new[] { Length, SeedText })
        {
            box.TextChanged += (_, _) => Update();
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter && CreateButton.IsEnabled) Create(); };
        }
        CreateButton.Click += (_, _) => Create();
        Update();
    }

    public override string Title => "New Track";
    public override string Subtitle => "Make a random track";
    public override IImage Icon => Icons.NewTrack;

    /// <summary>The style's name on its button, with a small green "Nadeo" behind the styles made after Nadeo's own tracks.</summary>
    private static object Label(string? id) => !StyleWords.IsNadeo(id) ? StyleWords.Name(id) : new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children = { new TextBlock { Text = StyleWords.Name(id) }, new TextBlock { Text = "Nadeo", Classes = { "nadeo" } } },
    };

    /// <summary>The length typed in; null if it isn't one.</summary>
    private int? Seconds =>
        int.TryParse(Length.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds >= RandomGenerator.MinSeconds ? seconds : null;

    /// <summary>To the next multiple of the step in that direction.</summary>
    private void Step(int by)
    {
        var seconds = Seconds ?? window.Settings.Seconds;
        var next = by > 0 ? (seconds / by + 1) * by : (seconds + -by - 1) / -by * -by + by;
        Length.Text = Math.Max(next, RandomGenerator.MinSeconds).ToString(CultureInfo.InvariantCulture);
    }

    private void Update()
    {
        foreach (var button in StyleList.Children.OfType<Button>())
            button.Classes.Set("chosen", ReferenceEquals(button.Tag, style));
        StyleText.Text = StyleWords.Description(style);
        var seconds = Seconds;
        var isLong = seconds >= LongSeconds;
        LengthHint.Text = seconds is null ? "type a whole number of seconds" : isLong ? "can take very long, or find no track at all" : "about, for a careful driver";
        LengthHint.Classes.Set("warning", seconds is null || isLong);
        Shorter.IsEnabled = seconds > RandomGenerator.MinSeconds;
        SeedHint.Text = Seed.Parse(SeedText.Text) is null ? "a number or any words; empty: always a new track" : "the same seed makes the same track";
        CreateButton.IsEnabled = seconds is not null;
    }

    private void Create()
    {
        if (Seconds is not { } seconds)
            return;
        window.Save(window.Settings with { Style = style?.Id, Seconds = seconds });
        window.Do(() => window.Create(new TrackRequest(environment, style?.Id, seconds, Seed.Parse(SeedText.Text))));
    }
}
