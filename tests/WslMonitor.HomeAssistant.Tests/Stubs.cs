// Stand-in for the interface text that Distro's error messages render through. The rules under test
// never show text, so keys are returned as they are.

// The stand-in lives in the production namespace it replaces, not this folder's; IDE0130 would try to
// move it and crashes dotnet format.
#pragma warning disable IDE0130
namespace WinUIAppKit.Localization;

/// <summary>Returns keys instead of text.</summary>
public static class UiText
{
    public static string Get(string key) => key;

    public static string Format(string key, params (string Name, object? Value)[] values) => key;
}
