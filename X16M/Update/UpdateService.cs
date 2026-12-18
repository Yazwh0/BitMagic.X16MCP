using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using NuGet.Versioning;

namespace X16M.Update;

/// <summary>
/// Checks for a newer X16M in the background, at most once a day, and on a normal exit hands
/// over to a short-lived updater script (see Scripts/). Nothing here may delay startup or tool
/// calls, or write to stdout.
/// </summary>
public sealed class UpdateService(UpdateSettings settings) : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    public UpdateSettings Settings => settings;

    /// <summary>
    /// Run before the MCP server starts: logs the start, notices a version change since last
    /// time, and returns the sentence for the server instructions, if there is one.
    /// </summary>
    public static string? OnStartup(UpdateSettings settings)
    {
        UpdateLog.Write($"start {settings.CurrentVersionText} ({settings.Install.Kind}, channel {settings.Channel}, updates {settings.Mode.ToString().ToLowerInvariant()}: {settings.ModeReason})");

        // local builds (channel none) leave the shared state alone, so a real install never
        // reports being "updated from" a dev build
        if (settings.Channel == "none")
            return null;

        var state = UpdateState.Load();
        if (state.LastRunVersion != settings.CurrentVersionText)
        {
            if (state.LastRunVersion is not null)
            {
                UpdateLog.Write($"X16M updated from {state.LastRunVersion} to {settings.CurrentVersionText}");
                state.PreviousVersion = state.LastRunVersion;
            }
            state.LastRunVersion = settings.CurrentVersionText;
            state.Save();
        }

        var newer = NewerKnown(settings, state);
        if (newer is null || !settings.ChecksForUpdates)
            return null;

        return settings.AppliesUpdates
            ? $"X16M {settings.CurrentVersionText} is running; {newer} is available and installs itself once all X16M sessions have closed (set {UpdateSettings.ModeEnvironmentVariable}=off to stop that)."
            : $"X16M {settings.CurrentVersionText} is running; {newer} is available. {ManualUpdateHint(settings)}";
    }

    public static NuGetVersion? NewerKnown(UpdateSettings settings, UpdateState state)
    {
        if (settings.CurrentVersion is null || !NuGetVersion.TryParse(state.LatestVersion, out var latest))
            return null;

        return VersionSource.PickNewer([latest], settings.CurrentVersion, settings.IncludePrerelease);
    }

    public static string ManualUpdateHint(UpdateSettings settings) => settings.Install.Kind switch
    {
        "release archive" => "Download it from https://github.com/Yazwh0/BitMagic/releases.",
        "local tool" => "Update it with: dotnet tool update BitMagic.X16M",
        _ => "Update it with: dotnet tool update -g BitMagic.X16M",
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.ChecksForUpdates || settings.CurrentVersion is null)
            return;

        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
            await CheckNow(force: false, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // closing
        }
    }

    /// <summary>Checks for a newer version unless it was done recently. Never throws.</summary>
    public async Task<string> CheckNow(bool force, CancellationToken token)
    {
        var state = UpdateState.Load();

        // a test feed is checked every time, it's there to be changed
        if (!force && settings.Feed is null && state.LastCheckUtc is { } last && DateTime.UtcNow - last < CheckInterval)
            return $"checked {last:u}, next check after {last + CheckInterval:u}";

        try
        {
            var versions = await VersionSource.GetVersions(settings.Feed, token);
            var newer = VersionSource.PickNewer(versions, settings.CurrentVersion!, settings.IncludePrerelease);

            state = UpdateState.Load();
            state.LastCheckUtc = DateTime.UtcNow;
            state.LatestVersion = newer?.ToNormalizedString() ?? settings.CurrentVersionText;
            state.Save();

            var result = newer is null ? "up to date" : $"{newer} is available";
            UpdateLog.Write($"update check ({settings.Feed ?? "nuget.org"}): {result}");
            return result;
        }
        catch (Exception e) when (e is not OperationCanceledException || !token.IsCancellationRequested)
        {
            UpdateLog.Write($"update check failed: {e.Message}");
            return $"check failed: {e.Message}";
        }
    }

    /// <summary>
    /// Called once X16M has shut down normally. If there's a newer version to install, starts the
    /// updater and returns at once: it waits for this process to go before doing anything.
    /// </summary>
    public static void OnExit(UpdateSettings settings)
    {
        UpdateLog.Write("exit");

        if (!settings.AppliesUpdates)
            return;

        var newer = NewerKnown(settings, UpdateState.Load());
        if (newer is null)
            return;

        try
        {
            StartUpdater(settings, newer.ToNormalizedString());
        }
        catch (Exception e)
        {
            UpdateLog.Write($"couldn't start the updater: {e.Message}");
        }
    }

    private static void StartUpdater(UpdateSettings settings, string version)
    {
        var install = settings.Install;
        var stateDir = UpdateState.Folder;
        Directory.CreateDirectory(stateDir);

        // written out rather than run from the install, which the update replaces
        var scriptName = OperatingSystem.IsWindows() ? "apply-update.ps1" : "apply-update.sh";
        var scriptPath = Path.Combine(stateDir, scriptName);
        using (var resource = typeof(UpdateService).Assembly.GetManifestResourceStream($"X16M.Update.{scriptName}")
            ?? throw new InvalidOperationException($"{scriptName} isn't embedded in X16M."))
        using (var reader = new StreamReader(resource))
        {
            // sh won't run a script with CRLF endings, which a Windows checkout can give it
            var script = reader.ReadToEnd();
            File.WriteAllText(scriptPath, OperatingSystem.IsWindows() ? script : script.Replace("\r\n", "\n"));
        }

        var toolPath = install.IsGlobal ? "" : install.ToolRoot!;
        var feed = settings.Feed ?? "";
        var store = Path.TrimEndingDirectorySeparator(install.StoreVersionFolder!);

        ProcessStartInfo psi;
        if (OperatingSystem.IsWindows())
        {
            // ShellExecute, so the updater inherits none of X16M's handles: a client waiting for
            // X16M's stdout to close would otherwise wait for the updater too.
            var arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File {Quote(scriptPath)} " +
                $"-ParentPid {Environment.ProcessId} -StoreDir {Quote(store)} -Version {Quote(version)} -StateDir {Quote(stateDir)}";
            if (toolPath.Length > 0)
                arguments += $" -ToolPath {Quote(Path.TrimEndingDirectorySeparator(toolPath))}";
            if (feed.Length > 0)
                arguments += $" -Feed {Quote(Path.TrimEndingDirectorySeparator(feed))}";

            psi = new ProcessStartInfo("powershell.exe", arguments)
            {
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = stateDir,
            };
        }
        else
        {
            // setsid puts it in its own session, so it isn't caught by whatever ends X16M's group
            var setsid = File.Exists("/usr/bin/setsid") ? "/usr/bin/setsid" : File.Exists("/bin/setsid") ? "/bin/setsid" : null;
            psi = new ProcessStartInfo(setsid ?? "/bin/sh")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = stateDir,
            };
            if (setsid is not null)
                psi.ArgumentList.Add("/bin/sh");
            foreach (var argument in new[] { scriptPath, Environment.ProcessId.ToString(), store, version, stateDir, toolPath, feed })
                psi.ArgumentList.Add(argument);
        }

        using var process = Process.Start(psi);
        UpdateLog.Write($"started the updater ({process?.Id}) to install {version} once this X16M has closed");
    }

    private static string Quote(string value) => $"\"{value}\"";
}
