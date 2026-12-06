// Portable harness for the rules behind Home Assistant control (HomeAssistantPolicy): each distro's
// switch key, object id and position, and what a switch command does in each state. Exits non-zero on
// the first failed check.
using WslMonitor.Models;
using WslMonitor.Services;

var scenarios = new List<(string Name, Action Body)>
{
    ("a distro's key comes from its registration id and survives a rename", KeySurvivesRename),
    ("a distro's key never equals one of the app's own entity keys", KeyAvoidsFixedKeys),
    ("object ids are lower case, with one underscore for each run of other characters", ObjectIdShape),
    ("names that reduce to the same object id are numbered by registration id", ObjectIdClashes),
    ("a name with no letters or digits still gets an object id", ObjectIdFallback),
    ("switches keep the order they are given", SwitchesKeepOrder),
    ("the switch shows where the distro is or is headed", SwitchPosition),
    ("turning a switch on starts only a stopped distro", OnStartsOnlyStopped),
    ("turning a switch off stops only a running distro, and never forces", OffStopsOnlyRunning),
};

foreach (var (name, body) in scenarios)
{
    body();
    Console.WriteLine("PASS: " + name);
}
Console.WriteLine($"All {scenarios.Count} scenarios passed.");
return 0;

// ── Helpers ─────────────────────────────────────────────────────────────

static void Check(bool condition, string what)
{
    if (!condition)
    {
        throw new Exception("FAILED: " + what);
    }
}

static Distro Make(string name, DistroState state = DistroState.Stopped, string? id = null) =>
    new() { Id = id == null ? Guid.NewGuid() : Guid.Parse(id), Name = name, State = state };

// ── Scenarios ───────────────────────────────────────────────────────────

static void KeySurvivesRename()
{
    var d = Make("Ubuntu");
    uint before = HomeAssistantPolicy.KeyFor(d.Id);
    d.Name = "Ubuntu-Work";
    Check(HomeAssistantPolicy.Switches([d])[0].Key == before, "a rename keeps the key");
    Check(HomeAssistantPolicy.KeyFor(Guid.Parse(d.Id.ToString())) == before, "the same id always gives the same key");
}

static void KeyAvoidsFixedKeys()
{
    for (int i = 0; i < 1000; i++)
    {
        uint key = HomeAssistantPolicy.KeyFor(Guid.NewGuid());
        Check((key & HomeAssistantPolicy.DistroKeyFlag) != 0, "every distro key has the top bit set");
    }

    Check(HomeAssistantPolicy.KeyFor(Guid.Empty) == HomeAssistantPolicy.DistroKeyFlag, "even an empty id stays clear of the fixed keys");
}

static void ObjectIdShape()
{
    Check(HomeAssistantPolicy.ObjectIdFor("Ubuntu-24.04") == "ubuntu_24_04", "dash and dot become underscores");
    Check(HomeAssistantPolicy.ObjectIdFor("  Debian (work)  ") == "debian_work", "leading, trailing and repeated separators collapse");
    Check(HomeAssistantPolicy.ObjectIdFor("Arch") == "arch", "a plain name is lower-cased");
}

static void ObjectIdClashes()
{
    var first = Make("Ubuntu-22.04", id: "00000000-0000-0000-0000-000000000001");
    var second = Make("Ubuntu_22.04", id: "00000000-0000-0000-0000-000000000002");

    var listed = HomeAssistantPolicy.Switches([second, first]);
    Check(listed.Single(s => s.Distro == first).ObjectId == "ubuntu_22_04", "the lower registration id keeps the plain object id");
    Check(listed.Single(s => s.Distro == second).ObjectId == "ubuntu_22_04_2", "the other is numbered");

    var again = HomeAssistantPolicy.Switches([first, second]);
    Check(again.Single(s => s.Distro == second).ObjectId == "ubuntu_22_04_2", "numbering doesn't depend on list order");
}

static void ObjectIdFallback()
{
    var listed = HomeAssistantPolicy.Switches([Make("---")]);
    Check(listed[0].ObjectId == "distro", "a name with nothing usable becomes \"distro\"");
}

static void SwitchesKeepOrder()
{
    var a = Make("Zeta");
    var b = Make("Alpha");
    var listed = HomeAssistantPolicy.Switches([a, b]);
    Check(listed.Count == 2 && listed[0].Distro == a && listed[1].Distro == b, "the app's order is kept");
    Check(listed[0].Key != listed[1].Key, "keys are unique");
}

static void SwitchPosition()
{
    Check(HomeAssistantPolicy.IsOn(Make("a", DistroState.Running)), "running is on");
    Check(HomeAssistantPolicy.IsOn(Make("a", DistroState.Starting)), "starting is already on");
    Check(HomeAssistantPolicy.IsOn(Make("a", DistroState.StopTimedOut)), "a stop that timed out is still on");
    Check(!HomeAssistantPolicy.IsOn(Make("a", DistroState.Stopping)), "stopping is already off");
    Check(!HomeAssistantPolicy.IsOn(Make("a", DistroState.Stopped)), "stopped is off");
    Check(!HomeAssistantPolicy.IsOn(Make("a", DistroState.Busy)), "busy is off");
}

static void OnStartsOnlyStopped()
{
    Check(HomeAssistantPolicy.ActionFor(Make("a", DistroState.Stopped), on: true) == HomeAssistantAction.Start, "stopped starts");
    foreach (var state in new[] { DistroState.Running, DistroState.Starting, DistroState.Stopping, DistroState.StopTimedOut, DistroState.Busy })
    {
        Check(HomeAssistantPolicy.ActionFor(Make("a", state), on: true) == HomeAssistantAction.None, $"{state} is left alone when turned on");
    }
}

static void OffStopsOnlyRunning()
{
    Check(HomeAssistantPolicy.ActionFor(Make("a", DistroState.Running), on: false) == HomeAssistantAction.Stop, "running stops cleanly");
    foreach (var state in new[] { DistroState.Stopped, DistroState.Starting, DistroState.Stopping, DistroState.StopTimedOut, DistroState.Busy })
    {
        Check(HomeAssistantPolicy.ActionFor(Make("a", state), on: false) == HomeAssistantAction.None, $"{state} is left alone when turned off");
    }
}
