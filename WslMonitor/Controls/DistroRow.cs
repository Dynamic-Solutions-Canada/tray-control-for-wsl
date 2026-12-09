using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinUIAppKit.Localization;
using WslMonitor.Models;
using WslMonitor.Services;

namespace WslMonitor.Controls;

/// <summary>
/// One distro as a list row (tray flyout and Overview page): the badge, then the name with the Terminal
/// and Files shortcuts and the Start / Stop button on one line, and the summary on the full width below.
/// A borderless button under the whole row opens the distro's details; the action buttons sit above it,
/// so their clicks never also open the details. The hover and press highlight
/// belongs to the whole row (its buttons included), so it reads as one item; the inner button's own
/// highlight is switched off.
/// </summary>
public static class DistroRow
{
    /// <param name="onOpen">Runs when the row itself (not one of its buttons) is clicked.</param>
    /// <param name="onLaunched">Runs after the Terminal or Files shortcut launched.</param>
    public static Grid Build(Distro d, WslMonitorService service, Action onOpen, Action? onLaunched)
    {
        var res = Application.Current.Resources;

        // The open button is the row's background: it spans the whole row so a click anywhere that is not
        // one of the action buttons opens the distro, and it carries the keyboard focus and accessible name.
        // The badge, name and summary are laid over it rather than inside it, so the summary can run under
        // the action buttons instead of being squeezed into the column beside them.
        var open = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        ClearButtonHighlight(open);
        ToolTipService.SetToolTip(open, UiText.Format("row.details-tip", ("name", d.Name)));
        // The content is a badge and text in a grid, which gives the button no accessible name of its own.
        AutomationProperties.SetName(open, d.Name);
        AutomationProperties.SetAutomationId(open, "DistroRow_" + d.Name);
        open.Click += (_, _) => onOpen();

        // Clicks on the badge and name fall through to the open button. The summary stays hit-testable,
        // since an error shown there carries its full text as a tooltip, so it opens the distro itself.
        var badge = DistroVisuals.Badge(d);
        badge.Margin = new Thickness(10, 8, 0, 8);
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.IsHitTestVisible = false;
        // The open button already carries the name, so these two are hidden from screen readers.
        AutomationProperties.SetAccessibilityView(badge, AccessibilityView.Raw);

        var name = new TextBlock
        {
            Text = d.Name,
            Style = (Style)res["BodyStrongTextBlockStyle"],
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(12, 8, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(name, AccessibilityView.Raw);

        var summary = DistroVisuals.Caption(d);
        summary.Margin = new Thickness(12, 2, 10, 8);
        summary.Tapped += (_, _) => onOpen();

        var shortcuts = DistroOpenButtons.Build(d, service, onLaunched);
        shortcuts.Margin = new Thickness(0, 8, 8, 0);
        var power = new DistroPowerButton(d, service) { Margin = new Thickness(0, 8, 10, 0) };

        return Arrange(open, badge, name, summary, shortcuts, power);
    }

    /// <summary>
    /// Place the row's parts: the badge down the left across both lines; the name with the Terminal, Files
    /// and Start / Stop buttons on the first line; the summary on the second line, from the name's left
    /// edge to the row's right edge. The open button spans everything, beneath the rest.
    /// </summary>
    private static Grid Arrange(Button open, FrameworkElement badge, FrameworkElement name, FrameworkElement summary,
        FrameworkElement shortcuts, FrameworkElement power)
    {
        var row = new Grid
        {
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),   // hit-testable everywhere
        };
        HighlightOnHover(row);
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Grid.SetColumnSpan(open, 4);
        Grid.SetRowSpan(open, 2);
        row.Children.Add(open);

        Grid.SetRowSpan(badge, 2);
        row.Children.Add(badge);

        Grid.SetColumn(name, 1);
        row.Children.Add(name);

        Grid.SetColumn(shortcuts, 2);
        row.Children.Add(shortcuts);

        Grid.SetColumn(power, 3);
        row.Children.Add(power);

        Grid.SetRow(summary, 1);
        Grid.SetColumn(summary, 1);
        Grid.SetColumnSpan(summary, 3);
        row.Children.Add(summary);

        return row;
    }

    /// <summary>Make a button's own hover and press backgrounds transparent (the row draws them instead).</summary>
    private static void ClearButtonHighlight(Button button)
    {
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (string key in new[]
                 {
                     "ButtonBackgroundPointerOver", "ButtonBackgroundPressed",
                     "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed",
                 })
        {
            button.Resources[key] = clear;
        }
    }

    /// <summary>
    /// The standard subtle list-item highlight on the whole row: secondary fill on hover, tertiary
    /// while pressed. Press events are observed even when a child button handles them.
    /// </summary>
    private static void HighlightOnHover(Grid row)
    {
        var res = Application.Current.Resources;
        var rest = row.Background;
        var hover = (Brush)res["SubtleFillColorSecondaryBrush"];
        var pressed = (Brush)res["SubtleFillColorTertiaryBrush"];

        row.PointerEntered += (_, _) => row.Background = hover;
        row.PointerExited += (_, _) => row.Background = rest;
        row.PointerCanceled += (_, _) => row.Background = rest;
        row.PointerCaptureLost += (_, _) => row.Background = rest;
        row.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => row.Background = pressed), true);
        row.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => row.Background = hover), true);
    }
}
