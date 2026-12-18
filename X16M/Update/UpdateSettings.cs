using System.Reflection;
using NuGet.Versioning;

namespace X16M.Update;

public enum UpdateMode { Off, Notify, On }

/// <summary>
/// What this build of X16M is, and what it's allowed to do about updates. Worked out once at
/// startup.
/// </summary>
public sealed class UpdateSettings
{
    public const string PackageId = "BitMagic.X16M";
    public const string ModeEnvironmentVariable = "X16M_AUTO_UPDATE";
    public const string FeedEnvironmentVariable = "X16M_UPDATE_FEED";

    // set by CI (stable on main, prerelease elsewhere); none for any other build
    public string Channel { get; }
    public NuGetVersion? CurrentVersion { get; }
    public string CurrentVersionText { get; }
    public UpdateMode Mode { get; }
    public string ModeReason { get; }
    public InstallInfo Install { get; }

    // a folder of .nupkg files to use in place of nuget.org, for testing
    public string? Feed { get; }

    public bool ChecksForUpdates => Mode != UpdateMode.Off;
    public bool AppliesUpdates => Mode == UpdateMode.On && Install.IsTool;
    public bool IncludePrerelease => Channel == "prerelease";

    private UpdateSettings(string channel, string versionText, UpdateMode mode, string modeReason, InstallInfo install, string? feed)
    {
        Channel = channel;
        CurrentVersionText = versionText;
        CurrentVersion = NuGetVersion.TryParse(versionText, out var v) ? v : null;
        Mode = mode;
        ModeReason = modeReason;
        Install = install;
        Feed = feed;
    }

    public static UpdateSettings Load(bool noUpdateFlag)
    {
        var assembly = typeof(UpdateSettings).Assembly;

        var channel = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "X16MUpdateChannel")?.Value ?? "none";

        // 0.1.123+sha from the SDK, the version is the part before the +
        var versionText = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "0.0.0";
        var plus = versionText.IndexOf('+');
        if (plus >= 0)
            versionText = versionText[..plus];

        var install = InstallInfo.Detect(AppContext.BaseDirectory);
        var feed = Environment.GetEnvironmentVariable(FeedEnvironmentVariable);

        var (mode, reason) = DecideMode(channel, noUpdateFlag, Environment.GetEnvironmentVariable(ModeEnvironmentVariable), Environment.GetEnvironmentVariable("CI"));

        return new UpdateSettings(channel, versionText, mode, reason, install, string.IsNullOrWhiteSpace(feed) ? null : feed);
    }

    internal static (UpdateMode mode, string reason) DecideMode(string channel, bool noUpdateFlag, string? modeVariable, string? ciVariable)
    {
        if (channel is not ("stable" or "prerelease"))
            return (UpdateMode.Off, "a local build, which never updates itself");

        if (noUpdateFlag)
            return (UpdateMode.Off, "--no-update was given");

        switch (modeVariable?.Trim().ToLowerInvariant())
        {
            case "off" or "false" or "0":
                return (UpdateMode.Off, $"{ModeEnvironmentVariable} is off");
            case "notify":
                return (UpdateMode.Notify, $"{ModeEnvironmentVariable} is notify");
            case "on" or "true" or "1":
                return (UpdateMode.On, $"{ModeEnvironmentVariable} is on");
        }

        if (string.Equals(ciVariable, "true", StringComparison.OrdinalIgnoreCase))
            return (UpdateMode.Off, "running under CI");

        return (UpdateMode.On, "the default");
    }
}
