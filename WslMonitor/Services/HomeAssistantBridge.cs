using Microsoft.UI.Dispatching;
using WinUIAppKit;
using WinUIAppKit.EspHome;
using WinUIAppKit.Settings;
using WslMonitor.Classes;

namespace WslMonitor.Services;

/// <summary>
/// Lets Home Assistant start and stop distros (Settings, off by default), by presenting the PC as an
/// ESPHome device through the kit's <see cref="EspHomeHost"/>, which owns the connection, encryption,
/// discovery, port and pairing (TRAY-12). This class is only the app's side: a switch per shown distro
/// (on starts it, off stops it cleanly, never by force), a "WSL running" sensor, a "Shut down WSL"
/// button, and the VM's CPU and memory. Which state shows a switch on, and what a command does, are
/// <see cref="HomeAssistantPolicy"/>'s rules.
/// <para>
/// Everything here runs on the UI thread: the host calls the <see cref="IEspHomeEntitySource"/> members
/// there, and the service raises <see cref="WslMonitorService.Changed"/> there.
/// </para>
/// </summary>
public sealed class HomeAssistantBridge : IEspHomeEntitySource, IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    // The app's own entities. Keys and names are permanent and never translated: Home Assistant builds
    // each entity's unique id from its name, so a change would make a new entity. Distro switches use
    // keys with the top bit set (HomeAssistantPolicy.KeyFor), so they never meet these.
    private const uint RunningKey = 1, ShutdownKey = 2, CpuKey = 3, MemoryKey = 4;
    private const string RunningName = "WSL running", ShutdownName = "Shut down WSL", CpuName = "VM CPU", MemoryName = "VM memory";

    /// <summary>
    /// How often the VM's CPU and memory are read while Home Assistant is connected. CPU use is the
    /// average over this time; a reading a second, as the flyout takes, would flood Home Assistant's
    /// history for no benefit.
    /// </summary>
    private static readonly TimeSpan UsageInterval = TimeSpan.FromSeconds(10);

    private const double BytesPerMiB = 1024 * 1024;

    /// <summary>
    /// Where the pairing (key, device id, port) is kept: protected-home-assistant.dat in the app's data
    /// folder, encrypted to the Windows user (SEC-1). The folder, file name pattern and entropy are
    /// permanent once shipped: changing any of them makes the stored pairing unreadable, and Home
    /// Assistant then sees a new device.
    /// </summary>
    private static readonly ProtectedStore Credentials = new(
        () => AppEnvironment.PhysicalDataDirectory(SettingsManager.DataFolderName),
        "protected-{0}.dat",
        "WslMonitor.ProtectedStore.v1"u8.ToArray(),
        logError: (message, ex) => Logger.Warn(ex, message));

    /// <summary>
    /// Who the app is to Home Assistant. Every value is permanent once shipped: the store name and the
    /// node prefix identify the device, and 6721 is this app's port in the family's block (TRAY-12).
    /// The prefix is short because the node name is the prefix and the PC's name, cut to 31 characters.
    /// </summary>
    private static readonly EspHomeHostOptions Options = new(
        Credentials,
        StoreName: "home-assistant",
        NodePrefix: "wsl-tray",
        ProductName: "Tray Control for WSL",
        Manufacturer: "Dynamic Solutions",
        PreferredPort: 6721);

    private readonly DispatcherQueue _dispatcher;
    private readonly WslMonitorService _service;
    private readonly WslVmUsageSampler _usage = new(UsageInterval);

    /// <summary>
    /// The setting's value while it waits for the service's first poll; null once applied. Until that
    /// poll the distro list is empty because nothing has been read yet, and a Home Assistant that
    /// connected then would remove every distro's switch.
    /// </summary>
    private bool? _pendingEnable;

    /// <summary>The host's status handler, kept so <see cref="Dispose"/> can detach it.</summary>
    private readonly Action _onStatusChanged;

    /// <summary>Set by <see cref="Dispose"/>; a status change queued before it then does nothing.</summary>
    private bool _disposed;

    /// <summary>Create the bridge, turned off. Call on the UI thread.</summary>
    /// <param name="dispatcher">The UI thread's dispatcher.</param>
    /// <param name="service">The distro list and the actions the switches and button run.</param>
    public HomeAssistantBridge(DispatcherQueue dispatcher, WslMonitorService service)
    {
        _dispatcher = dispatcher;
        _service = service;
        Host = new EspHomeHost(dispatcher, Options, this);

        _service.Changed += OnServiceChanged;
        // Deferred, so the sampler starts or stops after the host has finished the change it is reporting.
        _onStatusChanged = () => _dispatcher.TryEnqueue(FollowConnection);
        Host.StatusChanged += _onStatusChanged;
        _usage.Updated += Host.Refresh;
    }

    /// <summary>The connection, for the Settings page's shared row (status, port, key, New key).</summary>
    public EspHomeHost Host { get; }

    /// <summary>
    /// Apply the saved setting at startup. Turning it on waits for the service's first poll, so Home
    /// Assistant never reads an unread (empty) distro list. The Settings row applies later changes to
    /// <see cref="Host"/> itself and passes them here too, so a choice made before the first poll
    /// replaces the one waiting.
    /// </summary>
    /// <param name="enabled">The saved setting.</param>
    public void ApplySetting(bool enabled)
    {
        if (_service.HasPolled)
        {
            _pendingEnable = null;
            Host.SetEnabled(enabled);
            return;
        }

        _pendingEnable = enabled;
    }

    /// <summary>Stop listening and sampling, and let go of the service. An exit step.</summary>
    public void Dispose()
    {
        _disposed = true;
        _service.Changed -= OnServiceChanged;
        Host.StatusChanged -= _onStatusChanged;
        _usage.Updated -= Host.Refresh;
        _usage.Stop();
        Host.Dispose();
    }

    // ── IEspHomeEntitySource ────────────────────────────────────────────

    /// <summary>The app's entities, then one switch per shown distro, in the app's order.</summary>
    public IReadOnlyList<EspHomeEntity> Entities
    {
        get
        {
            var entities = new List<EspHomeEntity>
            {
                new EspHomeBinarySensor(RunningKey, "wsl_running", RunningName, "mdi:linux", "running"),
                new EspHomeButton(ShutdownKey, "shut_down_wsl", ShutdownName, "mdi:power", ""),
                new EspHomeSensor(CpuKey, "vm_cpu", CpuName, "mdi:cpu-64-bit", "%", 0, "", EspHomeStateClass.Measurement),
                new EspHomeSensor(MemoryKey, "vm_memory", MemoryName, "mdi:memory", "MiB", 0, "data_size", EspHomeStateClass.Measurement),
            };

            foreach (var s in HomeAssistantPolicy.Switches(_service.Distros))
            {
                entities.Add(new EspHomeSwitch(s.Key, s.ObjectId, s.Distro.Name, "mdi:penguin"));
            }

            return entities;
        }
    }

    /// <summary>
    /// Each switch's position, and the VM readings while Home Assistant is connected. Before the first
    /// reading the sensors are left out, so Home Assistant shows them as unknown rather than as 0.
    /// </summary>
    public IReadOnlyList<EspHomeState> States
    {
        get
        {
            var states = new List<EspHomeState>();
            foreach (var s in HomeAssistantPolicy.Switches(_service.Distros))
            {
                states.Add(new EspHomeSwitchState(s.Key, HomeAssistantPolicy.IsOn(s.Distro)));
            }

            if (_usage.IsRunning)
            {
                AddUsageStates(states, _usage.Usage);
            }

            return states;
        }
    }

    /// <summary>
    /// Home Assistant turned a distro's switch on or off: start it, or stop it cleanly, as the flyout
    /// would. Anything else (already there, on its way, busy, a shutdown in progress) is left alone, and
    /// the host shows Home Assistant the real position again.
    /// </summary>
    /// <param name="key">The switch's key.</param>
    /// <param name="on">The position Home Assistant asked for.</param>
    public void SetSwitch(uint key, bool on)
    {
        var target = HomeAssistantPolicy.Switches(_service.Distros).FirstOrDefault(s => s.Key == key);
        if (target == null)
        {
            Logger.Warn("Home Assistant switched key {Key}, which is no longer a shown distro", key);
            return;
        }

        var d = target.Distro;
        if (_service.IsShuttingDown)
        {
            Logger.Info("Home Assistant asked to turn {Distro} {State} during Shut down WSL; ignored", d.Name, on ? "on" : "off");
            return;
        }

        var action = HomeAssistantPolicy.ActionFor(d, on);
        Logger.Info("Home Assistant turned {Distro} {Position} while {State}: {Action}", d.Name, on ? "on" : "off", d.State, action);
        switch (action)
        {
            case HomeAssistantAction.Start:
                _ = RunAsync(_service.StartAsync(d), "start " + d.Name);
                break;

            case HomeAssistantAction.Stop:
                _ = RunAsync(_service.StopAsync(d), "stop " + d.Name);
                break;
        }
    }

    /// <summary>
    /// Home Assistant pressed "Shut down WSL": the same as the Overview page's, except that nobody is
    /// there to agree to forcing a distro that misses the clean-stop limit, so none is forced. Those stay
    /// running and the Overview page says which.
    /// </summary>
    /// <param name="key">The button's key.</param>
    public void Press(uint key)
    {
        if (key != ShutdownKey || _service.IsShuttingDown)
        {
            return;
        }

        Logger.Info("Home Assistant pressed Shut down WSL");
        _ = RunAsync(_service.ShutdownAllAsync(DeclineForce), "shut down WSL");
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>Apply a setting that waited for the first poll, then send Home Assistant what changed.</summary>
    private void OnServiceChanged()
    {
        if (_pendingEnable is { } enabled && _service.HasPolled)
        {
            ApplySetting(enabled);
        }

        Host.Refresh();
    }

    /// <summary>
    /// Sample the VM only while Home Assistant is connected: nobody reads the sensors otherwise, and the
    /// app promises not to sample in the background for nothing.
    /// </summary>
    private void FollowConnection()
    {
        if (_disposed)
        {
            return;
        }

        bool connected = Host.Status == EspHomeStatus.Connected;
        if (connected && !_usage.IsRunning)
        {
            _usage.Start(_dispatcher);
        }
        else if (!connected && _usage.IsRunning)
        {
            _usage.Stop();
        }

        Host.Refresh();
    }

    /// <summary>
    /// The VM's readings as sensor states. While the VM isn't running, WSL uses no CPU or memory, so the
    /// sensors read 0 rather than unknown, which keeps Home Assistant's graphs continuous.
    /// </summary>
    private static void AddUsageStates(List<EspHomeState> states, WslVmUsageTracker usage)
    {
        states.Add(new EspHomeBinarySensorState(RunningKey, usage.IsRunning));

        if (!usage.IsRunning)
        {
            states.Add(new EspHomeSensorState(CpuKey, 0));
            states.Add(new EspHomeSensorState(MemoryKey, 0));
            return;
        }

        // CPU use needs two readings of the same VM; until then it is unknown.
        float? cpu = usage.CpuPercent is { } percent ? (float)percent : null;
        states.Add(new EspHomeSensorState(CpuKey, cpu));
        states.Add(new EspHomeSensorState(MemoryKey, (float)(usage.MemoryBytes / BytesPerMiB)));
    }

    /// <summary>Shut down WSL's question about forcing stuck distros, answered for Home Assistant: never.</summary>
    private static Task<bool> DeclineForce(IReadOnlyList<string> stuck)
    {
        Logger.Info("Shut down WSL from Home Assistant: not forcing {Distros}", string.Join(", ", stuck));
        return Task.FromResult(false);
    }

    /// <summary>
    /// Await an action started by Home Assistant and log a failure; the service already shows a failed
    /// start or stop on the distro, so this only catches what it didn't expect.
    /// </summary>
    private static async Task RunAsync(Task action, string what)
    {
        try
        {
            await action;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Home Assistant couldn't {What}", what);
        }
    }
}
