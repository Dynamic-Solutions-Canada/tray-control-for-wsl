using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIAppKit.Localization;
using WinUIAppKit.Settings;
using WslMonitor.Classes;

namespace WslMonitor.Pages;

/// <summary>
/// App-wide settings (the NavigationView's built-in Settings item). The startup, Home Assistant, language
/// and theme rows are the kit's shared Settings rows (UI-4); this page saves what they report. Edits apply
/// and save immediately.
/// </summary>
public sealed partial class GeneralPage : Page
{
    private bool _initializing = true;

    public GeneralPage()
    {
        InitializeComponent();

        StartupRow.Registration = MainWindow.Startup;
        StartupRow.StatusChanged += isOn =>
        {
            SettingsManager.Current.Startup = isOn;
            SettingsManager.Save();
        };
        LanguageRow.ChoiceChanged += identity =>
        {
            SettingsManager.Current.Language = identity;
            SettingsManager.Save();
        };
        ThemeRow.ChoiceChanged += choice =>
        {
            SettingsManager.Current.AppTheme = choice;
            SettingsManager.Save();
        };

        // The kit's Home Assistant row turns the connection on and off itself (TRAY-12); the page only
        // saves the switch. Its status, port and key come from the host.
        HomeAssistantRow.Host = MainWindow.HomeAssistant.Host;
        HomeAssistantRow.Window = DetailsWindow.Instance;   // read when the row loads; it rechecks networks on return to this window
        HomeAssistantRow.Header = () => UiText.Get("settings.home-assistant-switch");
        HomeAssistantRow.IsOn = SettingsManager.Current.HomeAssistant;
        HomeAssistantRow.EnabledChanged += isOn =>
        {
            SettingsManager.Current.HomeAssistant = isOn;
            SettingsManager.Save();
            MainWindow.HomeAssistant.ApplySetting(isOn);   // replaces a start-up choice still waiting for the first poll
        };

        // The kit's Reset and Home Assistant rows ask on the details window (CONF-4). The window is read
        // again once the page is shown, in case the page was built while the window was being created;
        // the page never outlives the window that hosts it.
        Loaded += (_, _) =>
        {
            ResetRow.Window = DetailsWindow.Instance;
            HomeAssistantRow.Window ??= DetailsWindow.Instance;
        };
        ResetRow.ResetAsync = ResetSettingsAsync;
        ResetRow.KeptNote = () => UiText.Get("settings.reset-kept");
        ResetRow.ResetCompleted += DetailsWindow.ReloadSettingsPage;

        SystemDistrosSwitch.IsOn = SettingsManager.Current.ShowSystemDistros;
        _initializing = false;

        // Shown once, on the launch that found the settings file unreadable (CONF-2, UI-15).
        if (SettingsManager.TakeResetNotice() is { } notice)
        {
            NoticeHost.Content = SettingsResetNotice.Create(notice.BackupPath);
        }
    }

    private void SystemDistrosSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        SettingsManager.Current.ShowSystemDistros = SystemDistrosSwitch.IsOn;
        SettingsManager.Save();
        MainWindow.Service.SettingsChanged();
    }

    // ── Reset ───────────────────────────────────────────────────────────
    /// <summary>
    /// The app's part of "Reset settings", run by the kit's row once the user confirms: reset the store
    /// (which keeps the old file and applies the default theme and language), let the service re-apply
    /// the Docker distros setting, and turn Home Assistant control off, as the default says. The pairing
    /// (key, device id, port) is in the protected store and is kept, so turning it on again needs no new
    /// key in Home Assistant. The row then raises ResetCompleted, which opens this page again so every
    /// row shows the defaults. Start with Windows is Windows' state and is left alone.
    /// </summary>
    private static Task ResetSettingsAsync()
    {
        SettingsManager.Reset();
        MainWindow.Service.SettingsChanged();
        MainWindow.HomeAssistant.Host.SetEnabled(SettingsManager.Current.HomeAssistant);
        return Task.CompletedTask;
    }
}
