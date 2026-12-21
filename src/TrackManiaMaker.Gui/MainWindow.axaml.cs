using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TrackManiaMaker.Gui.Controls;
using TrackManiaMaker.Gui.Pages;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Gui;

/// <summary>The window: the menu on the left, the current page beside it, dialogs over both. Pages use it to move around and to do slow work.</summary>
public sealed partial class MainWindow : Window
{
    /// <summary>The size the pages are laid out for; a larger window shows them larger.</summary>
    private const double DesignWidth = 1280, DesignHeight = 720;

    private readonly AppStorage storage;
    private readonly Stack<MenuPage> pages = new();
    private Action? escape;

    public TrackWorkshop Workshop { get; }
    public TrackLibrary Library { get; }
    public AppSettings Settings { get; private set; }
    public MenuPage Page => pages.Peek();

    public MainWindow(TrackWorkshop workshop, AppStorage storage)
    {
        (Workshop, this.storage, Settings) = (workshop, storage, storage.LoadSettings());
        Library = new TrackLibrary(storage.TracksFolder);
        InitializeComponent();
        DialogBusy.IsVisible = false;
        SizeChanged += (_, e) =>
        {
            var scale = Math.Min(e.NewSize.Width / DesignWidth, e.NewSize.Height / DesignHeight);
            Scaler.LayoutTransform = new ScaleTransform(scale, scale);
        };
        // The globe rests while the window is in the background.
        Activated += (_, _) => Backdrop.Moving = Settings.MovingGlobe;
        Deactivated += (_, _) => Backdrop.Moving = false;
        Opened += (_, _) =>
        {
            if (!storage.Writable)
                Do(() => Tell("TrackManiaMaker", "This folder is write-protected, so tracks and settings can't be kept.\nMove the whole TrackManiaMaker folder somewhere else, for example to your desktop."));
        };
        Go(new HomePage(this));
    }

    public void Go(MenuPage page)
    {
        pages.Push(page);
        ShowPage();
    }

    /// <summary>Shows a page in place of the current one, so Back skips the current one.</summary>
    public void Replace(MenuPage page)
    {
        pages.Pop();
        Go(page);
    }

    public void Back()
    {
        if (pages.Count == 1)
            return;
        pages.Pop();
        ShowPage();
    }

    public void Save(AppSettings settings)
    {
        Settings = settings;
        Backdrop.Moving = settings.MovingGlobe && IsActive;
        try
        {
            storage.SaveSettings(settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Do(() => Tell("Settings", $"The settings can't be saved:\n{e.Message}"));
        }
    }

    /// <summary>Runs what a button does; anything that goes wrong is shown, never lost.</summary>
    public async void Do(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            await Tell("Sorry", e.Message);
        }
    }

    /// <summary>Does slow work off the UI thread behind a loading bar. With <paramref name="canCancel"/> the user can stop it (<see cref="OperationCanceledException"/>).</summary>
    public async Task<T> Work<T>(string title, string text, Func<CancellationToken, T> work, bool canCancel = false)
    {
        using var cancel = new CancellationTokenSource();
        var clock = Stopwatch.StartNew();
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) =>
            DialogText.Text = cancel.IsCancellationRequested ? "Stopping…" : $"{text}\n{clock.Elapsed.TotalSeconds:0} s");
        try
        {
            OpenDialog(title, text, busy: true, canCancel ? [("Cancel", cancel.Cancel)] : []);
            return await Task.Run(() => work(cancel.Token));
        }
        finally
        {
            timer.Stop();
            CloseDialog();
        }
    }

    public Task Tell(string title, string text) => Ask(title, text, "Ok");

    /// <summary>Shows a question; true = the first button. Esc is the last button.</summary>
    public async Task<bool> Ask(string title, string text, string yes, string? no = null)
    {
        var answer = new TaskCompletionSource<bool>();
        OpenDialog(title, text, busy: false, no is null
            ? [(yes, () => answer.TrySetResult(true))]
            : [(yes, () => answer.TrySetResult(true)), (no, () => answer.TrySetResult(false))]);
        try
        {
            return await answer.Task;
        }
        finally
        {
            CloseDialog();
        }
    }

    /// <summary>Opens a track, map or replay the user picks.</summary>
    public async Task OpenFile()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open a track, map or replay",
            FileTypeFilter = [new FilePickerFileType("Tracks, maps and replays") { Patterns = ["*.json", "*.Gbx", "*.gbx"] }],
        });
        if (files.Count == 1 && files[0].TryGetLocalPath() is { } path)
            await OpenFile(path);
    }

    public async Task OpenFile(string path)
    {
        var track = await Work("Open", $"Opening {Path.GetFileName(path)}", _ => Workshop.Open(path));
        Go(new TrackPage(this, track, Library.Add(track.Spec, track.Picture)));
    }

    /// <summary>Makes a random track and shows it, in place of the current page if <paramref name="replace"/>.</summary>
    public async Task Create(TrackRequest request, bool replace = false)
    {
        var track = await Work("New Track", "Building a track", cancel => Workshop.Create(request, cancel), canCancel: true);
        var page = new TrackPage(this, track, Library.Add(track.Spec, track.Picture));
        if (replace)
            Replace(page);
        else
            Go(page);
    }

    public async Task<string?> PickGameFolder()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "The game's folder Tracks\\Challenges" });
        if (folders.Count != 1 || folders[0].TryGetLocalPath() is not { } path)
            return null;
        Save(Settings with { GameFolder = path });
        return path;
    }

    /// <summary>The game's Challenges folder: the one set, or the one found; null = neither is there.</summary>
    public string? CurrentGameFolder => Settings.GameFolder is { } set && Directory.Exists(set) ? set : GameFolder.Find();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key == Key.Escape)
        {
            if (!Overlay.IsVisible)
                Back();
            else
                escape?.Invoke();
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down && !Overlay.IsVisible)
        {
            var menu = TopMenu.Children.Concat(BottomMenu.Children).OfType<Button>().ToList();
            var at = menu.FindIndex(b => b.IsFocused);
            var next = at < 0 ? 0 : (at + (e.Key == Key.Down ? 1 : menu.Count - 1)) % menu.Count;
            menu[next].Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    /// <summary>Puts the current page and its menu on screen (also after its title or entries changed).</summary>
    public void ShowPage()
    {
        PageHost.Content = Page;
        Page.Shown();
        (PageTitle.Text, PageSubtitle.Text, PageIcon.Source) = (Page.Title, Page.Subtitle, Page.Icon);
        Fill(TopMenu, Page.Entries);
        Fill(BottomMenu, [.. Page.BottomEntries, pages.Count == 1 ? new MenuEntry("Quit", Icons.Back, Close) : new MenuEntry("Back", Icons.Back, Back)]);
    }

    private static void Fill(StackPanel menu, IReadOnlyList<MenuEntry> entries)
    {
        menu.Children.Clear();
        foreach (var entry in entries)
        {
            var button = new Button { Classes = { "menu" }, Content = entry.Text, Tag = entry.Icon };
            button.Click += (_, _) => entry.Chosen();
            menu.Children.Add(button);
        }
    }

    private void OpenDialog(string title, string text, bool busy, IReadOnlyList<(string Text, Action Chosen)> buttons)
    {
        (DialogTitle.Text, DialogText.Text, DialogBusy.IsVisible) = (title, text, busy);
        DialogButtons.Children.Clear();
        foreach (var (label, chosen) in buttons)
        {
            var button = new Button { Classes = { "pill" }, Content = label };
            button.Click += (_, _) => chosen();
            DialogButtons.Children.Add(button);
        }
        DialogButtons.IsVisible = buttons.Count > 0;
        escape = buttons.Count > 0 ? buttons[^1].Chosen : null;
        // The page behind must not get clicks or keys.
        Scene.IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(Scene, KeyboardNavigationMode.None);
        Overlay.IsVisible = true;
        Overlay.Focusable = true;
        (DialogButtons.Children.FirstOrDefault() as InputElement ?? Overlay).Focus();
    }

    private void CloseDialog()
    {
        Overlay.IsVisible = DialogBusy.IsVisible = false;
        escape = null;
        Scene.IsHitTestVisible = true;
        KeyboardNavigation.SetTabNavigation(Scene, KeyboardNavigationMode.Continue);
    }
}
