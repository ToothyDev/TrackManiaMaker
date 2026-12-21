using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Tests;

/// <summary>What the app does behind its screens: keeping tracks, finding the game's folder, opening files.</summary>
public sealed class GuiServiceTests : IDisposable
{
    private static readonly TrackWorkshop Workshop = new(DataFolder.Shipped);
    private readonly string folder = Directory.CreateTempSubdirectory("tmm-gui-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static TrackSpec Spec(string name, int x = 5) => new()
    {
        Name = name,
        Environment = "Stadium",
        Pieces = [new SpecPiece { Block = "road-start", X = x, Y = 1, Z = 5, Direction = Direction.North }],
    };

    [Fact]
    public void Library_keeps_the_same_track_once_and_numbers_another_of_the_same_name()
    {
        var library = new TrackLibrary(folder);
        var first = library.Add(Spec("A"), [1]);
        Assert.Equal(first.File, library.Add(Spec("A"), [1]).File);
        Assert.NotEqual(first.File, library.Add(Spec("A", x: 6), null).File);
        Assert.Equal(2, library.List().Count);
    }

    [Fact]
    public void Library_renames_and_deletes_a_track_with_its_picture()
    {
        var library = new TrackLibrary(folder);
        var renamed = library.Rename(library.Add(Spec("A"), [1]), "What? A/B");
        Assert.Equal("What? A/B", Assert.Single(library.List()).Name);
        Assert.Equal([1], File.ReadAllBytes(renamed.PictureFile));
        library.Delete(renamed);
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void Library_leaves_out_files_it_cannot_read()
    {
        File.WriteAllText(Path.Combine(folder, "broken.spec.json"), "{");
        Assert.Empty(new TrackLibrary(folder).List());
    }

    [Fact]
    public void Storage_writes_only_into_its_own_folder_and_survives_broken_settings()
    {
        var storage = new AppStorage(folder);
        Assert.Equal(new AppSettings(), storage.LoadSettings());
        Assert.True(storage.Writable);
        storage.SaveSettings(new AppSettings(GameFolder: "x", Seconds: 45));
        Assert.Equal(new AppSettings(GameFolder: "x", Seconds: 45), storage.LoadSettings());
        Assert.Equal([Path.Combine(folder, "settings.json")], Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
        File.WriteAllText(Path.Combine(folder, "settings.json"), "nonsense");
        Assert.Equal(new AppSettings(), storage.LoadSettings());
    }

    [Theory]
    [InlineData("Random tech 42", "Random tech 42")]
    [InlineData("a/b\\c:d*e?", "a_b_c_d_e_")]
    [InlineData(" .. ", "Track")]
    public void Track_names_become_safe_file_names(string name, string file) => Assert.Equal(file, GameFolder.SafeName(name));

    [Fact]
    public void Game_folder_is_found_only_if_the_game_made_it()
    {
        Assert.Null(GameFolder.Find(folder));
        var challenges = Directory.CreateDirectory(Path.Combine(folder, "TrackMania", "Tracks", "Challenges")).FullName;
        Assert.Equal(challenges, GameFolder.Find(folder));
    }

    [Fact]
    public void Opens_a_map_the_app_saved()
    {
        var made = Workshop.Create(new TrackRequest("Stadium", "tech", TrackWorkshop.MinSeconds, Seed: null), CancellationToken.None);
        Assert.True(made.Result.Valid);
        Assert.NotNull(made.Picture);
        var file = Path.Combine(folder, "map.Challenge.Gbx");
        made.Map!.Write(file, "My map");
        Assert.Equal(made.Map.Medals!.Author, (int)MapReader.Read(file).AuthorTime!.Value.TotalMilliseconds);
        Assert.Equal("My map", Workshop.Open(file).Spec.Name);
    }

    [Fact]
    public void Files_that_are_no_tracks_give_a_readable_message()
    {
        foreach (var name in new[] { "x.json", "x.Challenge.Gbx", "x.Replay.Gbx" })
        {
            var file = Path.Combine(folder, name);
            File.WriteAllText(file, "not a track");
            Assert.Contains(name, Assert.Throws<WorkshopException>(() => Workshop.Open(file)).Message);
        }
    }

    [Fact]
    public async Task Making_a_track_can_be_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        // Fullspeed at the longest length takes far longer than this test waits (issue #45).
        var making = Task.Run(() => Workshop.Create(new TrackRequest("Stadium", "fullspeed", TrackWorkshop.MaxSeconds, Seed: 1), cancel.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => making.WaitAsync(TimeSpan.FromSeconds(20)));
    }
}
