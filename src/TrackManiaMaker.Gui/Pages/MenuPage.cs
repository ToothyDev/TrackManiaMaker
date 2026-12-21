using Avalonia.Controls;
using Avalonia.Media;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>One line of the menu on the left.</summary>
public sealed record MenuEntry(string Text, IImage Icon, Action Chosen);

/// <summary>A screen of the app: what the menu on the left shows, and the panels beside it.</summary>
public abstract class MenuPage : UserControl
{
    public abstract string Title { get; }
    public abstract string Subtitle { get; }
    public abstract IImage Icon { get; }
    public virtual IReadOnlyList<MenuEntry> Entries => [];

    /// <summary>Entries at the bottom, above Back (or Quit).</summary>
    public virtual IReadOnlyList<MenuEntry> BottomEntries => [];

    /// <summary>The page is on screen (again): load what may have changed.</summary>
    public virtual void Shown()
    {
    }
}
