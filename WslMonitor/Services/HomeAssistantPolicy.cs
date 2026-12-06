using WslMonitor.Models;

namespace WslMonitor.Services;

/// <summary>What a Home Assistant switch command asks of a distro, once its current state is considered.</summary>
public enum HomeAssistantAction
{
    /// <summary>Nothing to do: already there, on its way, or busy with something WSL is doing.</summary>
    None,

    /// <summary>Start the distro, as the flyout's Start does.</summary>
    Start,

    /// <summary>Stop it cleanly, as the flyout's Stop does. Never a force stop.</summary>
    Stop,
}

/// <summary>
/// The rules for showing distros to Home Assistant and acting on its commands, kept apart from the
/// connection (<see cref="HomeAssistantBridge"/>) so the portable harness can check them on Linux
/// (tests/WslMonitor.HomeAssistant.Tests). Every distro is one switch: on starts it, off stops it cleanly.
/// </summary>
public static class HomeAssistantPolicy
{
    /// <summary>
    /// The top bit, which every distro switch's key has set. The app's own entities use small fixed keys,
    /// so a distro's key can never equal one of them.
    /// </summary>
    public const uint DistroKeyFlag = 0x8000_0000;

    /// <summary>
    /// A distro switch's permanent key, from WSL's registration id, which survives renames and restarts.
    /// The id's four 32-bit words are folded together, so two distros collide only by chance (about one
    /// in two billion); <see cref="Switches"/> drops the second of such a pair rather than reuse a key.
    /// </summary>
    /// <param name="id">The distro's registration id (<see cref="Distro.Id"/>).</param>
    public static uint KeyFor(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);

        uint folded = 0;
        for (int i = 0; i < 16; i += 4)
        {
            folded ^= BitConverter.ToUInt32(bytes[i..(i + 4)]);
        }

        return folded | DistroKeyFlag;
    }

    /// <summary>
    /// Whether a distro's switch shows on: where the distro is, or is headed. Starting already shows on,
    /// and Stopping already shows off, so the switch doesn't flick back while WSL catches up. A stop that
    /// missed its time limit shows on, because the distro is still running; Force stop stays in the app.
    /// </summary>
    /// <param name="d">The distro.</param>
    public static bool IsOn(Distro d) => d.State is DistroState.Running or DistroState.Starting or DistroState.StopTimedOut;

    /// <summary>
    /// What turning a distro's switch on or off should do now. Only a stopped distro starts and only a
    /// running one stops; every other state (starting, stopping, a stop that timed out, busy) is left
    /// alone, and Home Assistant is then shown the real state again.
    /// </summary>
    /// <param name="d">The distro.</param>
    /// <param name="on">The position Home Assistant asked for.</param>
    public static HomeAssistantAction ActionFor(Distro d, bool on)
    {
        if (on && d.State == DistroState.Stopped)
        {
            return HomeAssistantAction.Start;
        }

        if (!on && d.State == DistroState.Running)
        {
            return HomeAssistantAction.Stop;
        }

        return HomeAssistantAction.None;
    }

    /// <summary>
    /// The object id Home Assistant needs for a name: lower case, letters and digits, with every other run
    /// of characters as one underscore ("Ubuntu-24.04" is "ubuntu_24_04"). Empty for a name with no letters
    /// or digits.
    /// </summary>
    /// <param name="name">A distro's name.</param>
    public static string ObjectIdFor(string name)
    {
        var id = new System.Text.StringBuilder();
        foreach (char c in name.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                id.Append(c);
            }
            else if (id.Length > 0 && id[^1] != '_')
            {
                id.Append('_');
            }
        }

        return id.ToString().TrimEnd('_');
    }

    /// <summary>
    /// The distro switches to list, in the order given (the app's own order), each with a unique key and a
    /// unique object id. Names that reduce to the same object id ("Ubuntu-22.04" and "Ubuntu_22.04") get
    /// "_2", "_3" and so on in registration id order, so the result doesn't depend on list order. A distro
    /// whose key another already has is left out.
    /// </summary>
    /// <param name="distros">The distros Home Assistant should see (the shown list, so Docker Desktop's follow the setting).</param>
    /// <returns>Each listed distro with its key and object id.</returns>
    public static IReadOnlyList<DistroSwitch> Switches(IEnumerable<Distro> distros)
    {
        var list = distros.ToList();

        // 1. Keys: the first distro (by registration id) keeps a shared key; the rest are dropped.
        var byKey = list
            .GroupBy(d => KeyFor(d.Id))
            .ToDictionary(g => g.Key, g => g.OrderBy(d => d.Id).First().Id);
        var kept = list.Where(d => byKey[KeyFor(d.Id)] == d.Id).ToList();

        // 2. Object ids: numbered within each clash, in registration id order.
        var objectIds = new Dictionary<Guid, string>();
        foreach (var group in kept.GroupBy(d => BaseObjectId(d)))
        {
            int n = 1;
            foreach (var d in group.OrderBy(d => d.Id))
            {
                objectIds[d.Id] = n == 1 ? group.Key : $"{group.Key}_{n}";
                n++;
            }
        }

        return kept.Select(d => new DistroSwitch(d, KeyFor(d.Id), objectIds[d.Id])).ToList();
    }

    /// <summary>A distro's object id before clashes are numbered; "distro" when its name has no letters or digits.</summary>
    private static string BaseObjectId(Distro d)
    {
        string id = ObjectIdFor(d.Name);
        return id.Length > 0 ? id : "distro";
    }
}

/// <summary>One distro as Home Assistant lists it.</summary>
/// <param name="Distro">The distro.</param>
/// <param name="Key">Its switch's permanent key (<see cref="HomeAssistantPolicy.KeyFor"/>).</param>
/// <param name="ObjectId">Its switch's object id, unique among the switches.</param>
public sealed record DistroSwitch(Distro Distro, uint Key, string ObjectId);
