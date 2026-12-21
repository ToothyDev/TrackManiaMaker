using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Gui.Controls;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>One track: its picture, medal times and facts, and saving it for the game.</summary>
public sealed partial class TrackPage : MenuPage
{
    private readonly MainWindow window;
    private readonly CheckedTrack track;
    private LibraryTrack kept;

    public TrackPage(MainWindow window, CheckedTrack track, LibraryTrack kept)
    {
        (this.window, this.track, this.kept) = (window, track, kept);
        InitializeComponent();
        if (track.Picture is { } png)
            Picture.Source = new Bitmap(new MemoryStream(png));
        Problems.IsVisible = !track.Result.Valid;
        foreach (var problem in track.Result.Errors)
            ProblemList.Children.Add(new TextBlock { Classes = { "wrap" }, Text = problem.Message });
        FillMedals();
        FillFacts();
        RenameButton.Click += (_, _) => window.Do(Rename);
        NameBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) window.Do(Rename); };
        ShowName();
    }

    public override string Title => "Track";
    public override string Subtitle => string.Join(" · ", new[] { track.Spec.Environment, TrackCard.About(track.Spec) });
    public override IImage Icon => Icons.Car;

    public override IReadOnlyList<MenuEntry> Entries => [.. AllEntries()];

    private IEnumerable<MenuEntry> AllEntries()
    {
        if (track.Map is not null)
        {
            yield return new("Send to TrackMania", Icons.Play, () => window.Do(SendToGame));
            yield return new("Save Map As…", Icons.SaveAs, () => window.Do(SaveAs));
        }
        if (Request(track.Spec) is { } again)
            yield return new("Another One", Icons.Again, () => window.Do(() => window.Create(again, replace: true)));
        yield return new("Delete", Icons.Delete, () => window.Do(Delete));
    }

    /// <summary>What a generated track was made from, for one like it with another seed; null for other tracks.</summary>
    private static TrackRequest? Request(TrackSpec spec) =>
        spec.Generator is { Name: RandomGenerator.Name } generator && generator.Options?.TryGetValue("time", out var time) == true && time.Number is { } seconds
            ? new TrackRequest(spec.Environment, spec.StyleId, seconds, Seed: null) : null;

    private void ShowName() => NameBar.Text = NameBox.Text = kept.Name;

    private async Task Rename()
    {
        var name = NameBox.Text?.Trim() ?? "";
        if (name.Length == 0)
        {
            await window.Tell("Rename", "A track needs a name.");
            return;
        }
        kept = window.Library.Rename(kept, name);
        ShowName();
        window.ShowPage();
    }

    private async Task Delete()
    {
        if (!await window.Ask("Delete", $"Delete {kept.Name} from My Tracks?\nMaps you already saved stay.", "Delete", "Cancel"))
            return;
        window.Library.Delete(kept);
        window.Back();
    }

    private async Task SendToGame()
    {
        if (window.CurrentGameFolder is not { } folder)
        {
            if (!await window.Ask("Send to TrackMania", "TrackMania's track folder wasn't found.\nIt is usually Documents\\TrackMania\\Tracks\\Challenges.", "Choose folder", "Cancel")
                || await window.PickGameFolder() is not { } picked)
                return;
            folder = picked;
        }
        var file = GameFolder.MapPath(folder, kept.Name);
        if (File.Exists(file) && !await window.Ask("Send to TrackMania", $"There already is a map called {kept.Name} in the game. Replace it?", "Replace", "Cancel"))
            return;
        await Write(file);
        await window.Tell("Send to TrackMania", $"{kept.Name} is ready to drive.\nIn the game's track list it is in the folder {GameFolder.Subfolder}.");
    }

    private async Task SaveAs()
    {
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the map",
            SuggestedFileName = GameFolder.SafeName(kept.Name) + GameFolder.MapEnding,
            FileTypeChoices = [new FilePickerFileType("TrackMania map") { Patterns = ["*" + GameFolder.MapEnding] }],
        });
        if (file?.TryGetLocalPath() is { } path)
            await Write(path);
    }

    private Task Write(string file) => window.Work("Save", $"Saving {kept.Name}", _ =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        track.Map!.Write(file, kept.Name);
        return true;
    });

    private void FillMedals()
    {
        MedalPanel.IsVisible = track.Map?.Medals is not null;
        if (track.Map?.Medals is not { } medals)
            return;
        MedalList.Children.Add(Line("Author", Time(medals.Author), Icons.Medal("C9FFC0", "35B83C", "0C5A16")));
        MedalList.Children.Add(Line("Gold", Time(medals.Gold), Icons.Medal("FFF0B0", "E8B32A", "8A5A06")));
        MedalList.Children.Add(Line("Silver", Time(medals.Silver), Icons.Medal("FFFFFF", "B9C0C4", "5D666B")));
        MedalList.Children.Add(Line("Bronze", Time(medals.Bronze), Icons.Medal("FFD9B0", "C4763A", "6B3510")));
    }

    private void FillFacts()
    {
        FactPanel.IsVisible = track.Map is not null;
        if (track.Map is not { } map)
            return;
        if (track.Result.Profile is { } run)
        {
            Fact("Length", $"{run.Metres:0} m");
            Fact("Top speed", $"{run.Pieces.Max(p => p.MaxKmh):0} km/h");
            Fact("Jumps", run.Flights.Count(f => f.Gap).ToString(CultureInfo.InvariantCulture));
        }
        if (map.Checkpoints is { } checkpoints)
            Fact("Checkpoints", checkpoints.ToString(CultureInfo.InvariantCulture));
        Fact("Blocks", map.Blocks.Count.ToString(CultureInfo.InvariantCulture));
        if (map.Coppers is { } coppers)
            Fact("Price", $"about {coppers} C");
        if (track.Spec.Generator is { } generator)
            Fact("Seed", generator.Seed.ToString(CultureInfo.InvariantCulture));

        void Fact(string name, string value) => FactList.Children.Add(Line(name, value));
    }

    private static DockPanel Line(string name, string value, IImage? icon = null)
    {
        var number = new TextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(number, Dock.Right);
        var line = new DockPanel { Children = { number } };
        if (icon is not null)
            line.Children.Add(new Image { Source = icon, Width = 26, Height = 26, Margin = new(0, 0, 10, 0) });
        line.Children.Add(new TextBlock { Text = name, Classes = { "faint" }, VerticalAlignment = VerticalAlignment.Center });
        return line;
    }

    /// <summary>A time as the game shows it: 1:02.34.</summary>
    private static string Time(int ms) => TimeSpan.FromMilliseconds(ms).ToString(@"m\:ss\.ff", CultureInfo.InvariantCulture);
}
