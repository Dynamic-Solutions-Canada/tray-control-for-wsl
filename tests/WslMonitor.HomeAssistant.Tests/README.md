# Home Assistant rules harness

Checks the rules behind Home Assistant control. It links the production `HomeAssistantPolicy.cs` and the `Distro` model; interface text is the stand-in in `Stubs.cs`.

Covers: each distro switch's key (from WSL's registration id, so a rename keeps it, and never one of the app's own entity keys); object ids (lower case, separators collapsed, clashes numbered by registration id whatever the list order, a fallback for a name with no letters or digits); the app's order kept; where each state shows the switch (Starting already on, Stopping already off, a timed-out stop still on); and what a command does (on starts only a stopped distro, off stops only a running one, cleanly, and nothing is ever forced).

Does not prove:

- The connection: the kit's `EspHomeHost` (encryption, discovery, ports) has its own protocol harness and interop test in winui-app-kit.
- That `HomeAssistantBridge` lists, updates and acts as these rules say, or that Home Assistant shows it. Those need Windows, the installed app and a Home Assistant instance; see the manual checks in [docs/development.md](../../docs/development.md).

Run with `npm test`, or alone with `external/winui-app-kit/scripts/dotnet run --project tests/WslMonitor.HomeAssistant.Tests`.
