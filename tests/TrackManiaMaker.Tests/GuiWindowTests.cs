using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Gui;
using TrackManiaMaker.Gui.Pages;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Tests;

/// <summary>
/// The app's real window, without a screen: from the menu to a map in the game's folder.
/// Set GUI_SHOTS=folder to also get a picture of every step.
/// </summary>
public sealed class GuiWindowTests : IDisposable
{
    /// <summary>One for all tests: icons and brushes belong to the one UI thread, as in the app.</summary>
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(GuiWindowTests));

    private readonly string folder = Directory.CreateTempSubdirectory("tmm-window-").FullName;
    private int shots;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    [Fact]
    public async Task From_the_menu_to_a_map_in_the_game()
    {
        await Session.Dispatch(async () =>
        {
            var game = Directory.CreateDirectory(Path.Combine(folder, "Challenges")).FullName;
            var storage = new AppStorage(Path.Combine(folder, "app"));
            storage.SaveSettings(new AppSettings(GameFolder: game, MovingGlobe: false, Style: "tech", Seconds: 20));
            var window = new MainWindow(new TrackWorkshop(DataFolder.FromResources(typeof(App).Assembly)), storage);
            window.Show();
            Shot(window, "home-empty");
            Assert.Equal($"TrackManiaMaker {AppInfo.Version}", window.Title);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == $"Generator {RandomGenerator.Version}");

            Click(window, "New Track");
            Shot(window, "new-track");
            Type(window, "Length", "150");
            Shot(window, "new-track-long");
            Type(window, "Length", "15");
            Type(window, "SeedText", "green banana");
            Click(window, "Create");
            Shot(window, "working");
            await Until(() => window.Page is TrackPage);
            Shot(window, "track");
            var name = Assert.Single(window.Library.List()).Name;
            Assert.Contains("green banana", name);

            Click(window, "Send to Game");
            await Until(() => HasButton(window, "Ok"));
            Shot(window, "sent");
            var map = Assert.Single(Directory.GetFiles(game, "*", SearchOption.AllDirectories));
            Assert.Equal(name, MapReader.Read(map).Name);
            Click(window, "Ok");

            Click(window, "Another One");
            await Until(() => window.Page is TrackPage && window.Library.List().Count == 2);
            Click(window, "Back");
            Assert.IsType<NewTrackPage>(window.Page);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Assert.IsType<HomePage>(window.Page);
            Shot(window, "home");

            Click(window, "My Tracks");
            Shot(window, "my-tracks");
            Click(window, "Back");
            Click(window, "Settings");
            Shot(window, "settings");
            window.Close();
            // A result makes Dispatch wait for the whole body; without one it returns at the first await.
            return true;
        }, CancellationToken.None);
    }

    /// <summary>A style with subtypes has a second row to choose one, or a surprise; the choice is made, kept and shown (issue #108).</summary>
    [Fact]
    public async Task A_styles_subtype_can_be_chosen()
    {
        await Session.Dispatch(async () =>
        {
            var storage = new AppStorage(Path.Combine(folder, "app"));
            storage.SaveSettings(new AppSettings(MovingGlobe: false, Style: "race", Seconds: 15));
            var window = new MainWindow(new TrackWorkshop(DataFolder.FromResources(typeof(App).Assembly)), storage);
            window.Show();
            Click(window, "New Track");
            Shot(window, "new-track-surprise");
            Assert.All(["Surprise me", "Platform", "Banked", "Hills", "Dirt"], kind => Assert.True(HasButton(window, kind), kind));
            Click(window, "Banked");
            Shot(window, "new-track-subtype");
            Click(window, "Create");
            await Until(() => window.Page is TrackPage);
            Assert.Equal("race/banked", Assert.Single(window.Library.List()).Spec.StyleId);
            Assert.Equal("race/banked", storage.LoadSettings().Style);
            Click(window, "Back");
            Click(window, "Tech");
            Assert.False(HasButton(window, "Surprise me"));
            Shot(window, "new-track-no-subtypes");
            window.Close();
            // A result makes Dispatch wait for the whole body; without one it returns at the first await.
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task A_track_with_errors_shows_them_and_cannot_be_saved()
    {
        await Session.Dispatch(async () =>
        {
            var storage = new AppStorage(Path.Combine(folder, "app"));
            var tracks = Directory.CreateDirectory(Path.Combine(folder, "app", "Tracks")).FullName;
            File.WriteAllText(Path.Combine(tracks, "no-finish.spec.json"), """
                {"formatVersion": 1, "environment": "Stadium", "pieces": [{"block": "no-such-block", "x": 5, "y": 1, "z": 5, "direction": "North"}]}
                """);
            var window = new MainWindow(new TrackWorkshop(DataFolder.FromResources(typeof(App).Assembly)), storage);
            window.Show();
            // The only track there is: its card on the main menu.
            window.UpdateLayout();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("card")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => window.Page is TrackPage);
            Shot(window, "errors");
            Assert.Equal("no-finish", Assert.Single(window.Library.List()).Name);
            Assert.False(HasButton(window, "Send to Game"));
            Assert.True(HasButton(window, "Delete"));
            window.Close();
            // A result makes Dispatch wait for the whole body; without one it returns at the first await.
            return true;
        }, CancellationToken.None);
    }

    /// <summary>A newer release is told of on the main menu only, until it is put off or turned off (issue #104).</summary>
    [Fact]
    public async Task A_newer_release_is_told_of_on_the_main_menu()
    {
        await Session.Dispatch(async () =>
        {
            var asked = 0;
            Task<Update?> Newer()
            {
                asked++;
                return Task.FromResult<Update?>(new Update(new ReleaseVersion(1, 2, 0)));
            }
            var workshop = new TrackWorkshop(DataFolder.FromResources(typeof(App).Assembly));
            var storage = new AppStorage(Path.Combine(folder, "app"));
            storage.SaveSettings(new AppSettings(MovingGlobe: false));
            var window = new MainWindow(workshop, storage, Newer);
            window.Show();
            await Until(() => HasButton(window, "Download"));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.Contains("1.2.0 is out") == true);
            Shot(window, "update");
            Click(window, "New Track");
            Assert.False(HasButton(window, "Download"));
            Click(window, "Back");
            Assert.True(HasButton(window, "Download"));
            Click(window, "Later");
            Assert.False(HasButton(window, "Download"));

            Click(window, "Settings");
            Shot(window, "update-settings");
            window.UpdateLayout();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "UpdatesOff").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(storage.LoadSettings().LookForUpdates);
            window.Close();

            window = new MainWindow(workshop, storage, Newer);
            window.Show();
            window.UpdateLayout();
            Assert.False(HasButton(window, "Download"));
            Assert.Equal(1, asked);
            window.Close();
            // A result makes Dispatch wait for the whole body; without one it returns at the first await.
            return true;
        }, CancellationToken.None);
    }

    private static Button? Find(MainWindow window, string text)
    {
        window.UpdateLayout();
        return window.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Content as string == text);
    }

    private static void Type(MainWindow window, string box, string text)
    {
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == box).Text = text;
    }

    private static bool HasButton(MainWindow window, string text) => Find(window, text) is not null;

    private static void Click(MainWindow window, string text)
    {
        var button = Find(window, text);
        Assert.True(button is not null, $"No button '{text}' on {window.Page.Title}.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 1200 && !done(); i++)
            await Task.Delay(50);
        Assert.True(done(), "Waited a minute for nothing.");
    }

    private void Shot(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("GUI_SHOTS") is not { Length: > 0 } to)
            return;
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Directory.CreateDirectory(to);
        using var file = File.Create(Path.Combine(to, $"{++shots:00}-{name}.png"));
        window.CaptureRenderedFrame()!.Save(file, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }
}
