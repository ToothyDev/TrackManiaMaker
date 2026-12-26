using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>A kept track to click on: its picture in a white frame, name and style below.</summary>
internal static class TrackCard
{
    /// <param name="size">The picture's width and height.</param>
    public static Button Make(MainWindow window, LibraryTrack track, double size)
    {
        var card = new Button
        {
            Classes = { "card" },
            Content = new StackPanel
            {
                Width = size,
                Children =
                {
                    Picture(track, size),
                    new TextBlock { Text = track.Name, FontWeight = FontWeight.Bold, FontSize = size < 150 ? 12 : 14.5, Margin = new(2, 2, 2, 0), TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap, MaxLines = 2 },
                    new TextBlock { Text = About(track.Spec), Classes = { "small" }, Margin = new(3, 0, 3, 1), TextAlignment = TextAlignment.Center },
                },
            },
        };
        card.Click += (_, _) => window.Do(async () =>
            window.Go(new TrackPage(window, await window.Work("Open", $"Opening {track.Name}", _ => window.Workshop.Check(track.Spec)), track)));
        return card;
    }

    /// <summary>"Tech · 45 s", as far as the track says.</summary>
    public static string About(Core.Specs.TrackSpec spec) => string.Join(" · ", new[]
    {
        StyleWords.Name(spec.FullStyleId),
        spec.Generator?.Options?.TryGetValue("time", out var time) == true ? $"{time} s" : null,
    }.OfType<string>());

    private static Panel Picture(LibraryTrack track, double size)
    {
        var panel = new Panel { Width = size, Height = size, Background = new SolidColorBrush(Color.Parse("#2E3A31")) };
        try
        {
            if (File.Exists(track.PictureFile))
            {
                using var file = File.OpenRead(track.PictureFile);
                panel.Children.Add(new Image { Source = Bitmap.DecodeToWidth(file, (int)size * 2) });
                return panel;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            // A broken picture is no reason not to list the track.
        }
        panel.Children.Add(new TextBlock { Text = "?", FontSize = size / 2, Classes = { "faint" }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }
}
