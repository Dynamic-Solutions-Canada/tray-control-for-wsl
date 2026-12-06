using Microsoft.UI.Dispatching;

namespace WslMonitor.Services;

/// <summary>
/// Samples the WSL 2 VM's CPU and memory at a fixed interval, but only between <see cref="Start"/> and
/// <see cref="Stop"/>. The flyout runs one each second while it is open, and Home Assistant control runs
/// its own, every 10 seconds, only while Home Assistant is connected; when neither is, nothing is
/// sampled (no timer, no snapshot buffer, no history). Readings come from Windows, never from inside
/// WSL, so sampling can't keep a distro or the VM running.
/// <para>Use on the UI thread. Kept apart from <see cref="WslMonitorService"/> so a reading never
/// raises its <c>Changed</c>, which rebuilds the whole flyout.</para>
/// </summary>
public sealed class WslVmUsageSampler
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    /// <summary>The flyout's interval: one reading a second, which the sparkline's minute assumes.</summary>
    public static readonly TimeSpan FlyoutInterval = TimeSpan.FromSeconds(1);

    private readonly TimeSpan _interval;

    /// <summary>
    /// The first CPU figure needs a second reading; take it this soon after opening rather than a
    /// full interval later, so the flyout doesn't sit on a placeholder.
    /// </summary>
    private static readonly TimeSpan FirstInterval = TimeSpan.FromMilliseconds(400);

    private readonly WslVmProcess _process = new();
    private DispatcherQueueTimer? _timer;

    /// <summary>The VM process the limits were read for, so a restarted VM reads them again.</summary>
    private long? _limitsProcessId;

    /// <summary>
    /// True from <see cref="Start"/> until its first reading: the limits it read belong to the VM that
    /// reading finds. Cleared by a reading with no VM, so a VM that starts later reads them again.
    /// </summary>
    private bool _limitsJustRead;

    /// <summary>Create a sampler; nothing runs until <see cref="Start"/>.</summary>
    /// <param name="interval">Time between readings; CPU use is the average over it. Defaults to <see cref="FlyoutInterval"/>.</param>
    public WslVmUsageSampler(TimeSpan? interval = null)
    {
        _interval = interval ?? FlyoutInterval;
    }

    /// <summary>Raised on the UI thread after each reading.</summary>
    public event Action? Updated;

    /// <summary>The readings since <see cref="Start"/>.</summary>
    public WslVmUsageTracker Usage { get; } = new();

    /// <summary>
    /// The VM's limits, read from .wslconfig at <see cref="Start"/> and again whenever the VM has
    /// restarted, because a changed .wslconfig applies only from WSL's next start.
    /// </summary>
    public WslVmLimits Limits { get; private set; }

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    public bool IsRunning => _timer != null;

    /// <summary>
    /// Begin sampling, taking the first reading now so whoever shows it can size itself before it
    /// appears. Does nothing if already started.
    /// </summary>
    public void Start(DispatcherQueue dispatcher)
    {
        if (_timer != null)
        {
            return;
        }

        ReadLimits();
        _limitsJustRead = true;

        _timer = dispatcher.CreateTimer();
        _timer.Interval = FirstInterval;
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
        _timer.Start();
        Logger.Debug("VM usage sampling started");

        Sample();
    }

    /// <summary>Stop sampling and free everything it held. Safe to call when already stopped.</summary>
    public void Stop()
    {
        if (_timer == null)
        {
            return;
        }

        _timer.Stop();
        _timer.Tick -= OnTick;
        _timer = null;
        _process.Dispose();
        _limitsProcessId = null;
        Usage.Reset();
        Logger.Debug("VM usage sampling stopped");
    }

    private void OnTick(DispatcherQueueTimer timer, object args)
    {
        timer.Interval = _interval;
        Sample();
    }

    /// <summary>Read the VM's limits from .wslconfig and the PC (a change only applies after WSL restarts).</summary>
    private void ReadLimits()
    {
        var config = WslConfigFile.Read();
        Limits = WslVmLimits.From(
            config.MemoryBytes,
            config.Processors,
            GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
            Environment.ProcessorCount);
    }

    private void Sample()
    {
        try
        {
            var sample = _process.Read();

            // A sampler that runs for hours sees WSL start and restart, perhaps with a new .wslconfig,
            // so each new VM process reads the limits again, except the one Start just read them for.
            if (sample is { } s && s.ProcessId != _limitsProcessId)
            {
                if (!_limitsJustRead)
                {
                    ReadLimits();
                }

                _limitsProcessId = s.ProcessId;
            }

            _limitsJustRead = false;

            Usage.Add(sample, Limits.Processors);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Couldn't read WSL VM usage");
            Usage.Reset();
        }

        Updated?.Invoke();
    }
}
