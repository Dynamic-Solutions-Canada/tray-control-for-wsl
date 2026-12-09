using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using WinUIAppKit.Localization;
using WslMonitor.Models;
using WslMonitor.Services;

namespace WslMonitor.Controls;

/// <summary>
/// A distro row's Terminal and Files shortcuts: two icon-only buttons with the same glyphs, tooltips
/// and launches as the distro page's labelled ones. Both start a stopped distro (WSL does that itself,
/// and the tooltips say so).
/// </summary>
public static class DistroOpenButtons
{
    private const string TerminalGlyph = "";
    private const string FilesGlyph = "";

    /// <summary>Build the pair as a horizontal panel.</summary>
    /// <param name="onLaunched">Runs after either shortcut launched, for example to close the flyout.</param>
    public static StackPanel Build(Distro d, WslMonitorService service, Action? onLaunched)
    {
        bool enabled = CanOpen(d, service);

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(IconButton(
            TerminalGlyph, "row.terminal-name", "distro.terminal-tip", "DistroTerminal_", d, enabled,
            () => WslCli.OpenTerminal(d.Name), onLaunched));
        panel.Children.Add(IconButton(
            FilesGlyph, "row.files-name", "distro.files-tip", "DistroFiles_", d, enabled,
            () => WslCli.OpenFiles(d.Name), onLaunched));
        return panel;
    }

    /// <summary>
    /// Whether opening a terminal or the files makes sense now. Not while the distro is stopping or WSL
    /// is shutting down, since either would start it again mid-stop, and not while WSL is installing,
    /// converting or removing it. A stop that timed out leaves the distro running, so they stay usable.
    /// </summary>
    public static bool CanOpen(Distro d, WslMonitorService service) =>
        !service.IsShuttingDown && d.State is not (DistroState.Stopping or DistroState.Busy);

    /// <summary>
    /// One icon-only button. Its accessible name includes the distro's name, because a list of buttons
    /// all named "Terminal" can't be told apart by a screen reader.
    /// </summary>
    /// <param name="nameKey">Catalog key for the accessible name, with a <c>{{name}}</c> placeholder.</param>
    /// <param name="automationPrefix">Language-neutral AutomationId prefix; the distro's name follows it.</param>
    /// <param name="launch">Starts the program; false if it couldn't be launched.</param>
    private static Button IconButton(
        string glyph, string nameKey, string tipKey, string automationPrefix, Distro d, bool enabled,
        Func<bool> launch, Action? onLaunched)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, Style = (Style)Application.Current.Resources["ButtonGlyphStyle"] },
            IsEnabled = enabled,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(button, UiText.Get(tipKey));
        AutomationProperties.SetName(button, UiText.Format(nameKey, ("name", d.Name)));
        AutomationProperties.SetHelpText(button, UiText.Get(tipKey));
        AutomationProperties.SetAutomationId(button, automationPrefix + d.Name);

        button.Click += (_, _) =>
        {
            if (launch())
            {
                onLaunched?.Invoke();
            }
        };
        return button;
    }
}
