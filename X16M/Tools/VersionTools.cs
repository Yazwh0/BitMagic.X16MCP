using System.ComponentModel;
using System.Text;
using ModelContextProtocol.Server;
using X16M.Update;

namespace X16M.Tools;

[McpServerToolType]
public static class VersionTools
{
    [McpServerTool(Name = "get_x16m_version", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Reports X16M's version and its auto-update status: how it was installed, whether it updates itself, the newest version it knows of and when it last checked, how the last update went, and how to roll back. A dotnet tool install updates itself when the last X16M session closes normally; local builds never do. Doesn't need or affect a debug session.")]
    public static async Task<string> GetX16MVersion(
        UpdateService updates,
        [Description("Check for a newer version now rather than relying on the last daily check. Off by default.")] bool checkNow = false,
        CancellationToken cancellationToken = default)
    {
        var settings = updates.Settings;
        var sb = new StringBuilder();

        sb.AppendLine($"X16M {settings.CurrentVersionText}");
        sb.AppendLine($"Installed as: {settings.Install.Kind}{(settings.Install.ToolRoot is { } root ? $" ({root})" : "")}");
        sb.AppendLine($"Update channel: {settings.Channel}");
        sb.AppendLine($"Auto-update: {settings.Mode.ToString().ToLowerInvariant()} ({settings.ModeReason})" +
            (settings.Mode == UpdateMode.On && !settings.Install.IsTool ? ", but only a dotnet tool install can update itself, so this one only reports updates" : ""));

        if (checkNow && settings.ChecksForUpdates && settings.CurrentVersion is not null)
            sb.AppendLine($"Check now: {await updates.CheckNow(force: true, cancellationToken)}");

        var state = UpdateState.Load();
        sb.AppendLine($"Last check: {(state.LastCheckUtc is { } last ? $"{last:u}" : "never")}");

        var newer = UpdateService.NewerKnown(settings, state);
        if (newer is null)
            sb.AppendLine("Newer version: none known");
        else
            sb.AppendLine($"Newer version: {newer}, " + (settings.AppliesUpdates
                ? "installs once all X16M sessions have closed"
                : UpdateService.ManualUpdateHint(settings)));

        var lastUpdate = Path.Combine(UpdateState.Folder, "last-update.txt");
        if (File.Exists(lastUpdate))
            sb.AppendLine($"Last update attempt: {File.ReadAllText(lastUpdate).Trim()} (exit 0 is success)");

        sb.AppendLine($"Log: {UpdateState.LogPath}");

        if (settings.Install.IsTool)
        {
            var previous = state.PreviousVersion ?? "<version>";
            var where = settings.Install.IsGlobal ? "-g" : $"--tool-path \"{settings.Install.ToolRoot}\"";
            sb.AppendLine($"Roll back: set {UpdateSettings.ModeEnvironmentVariable}=notify (or off), close every X16M session, then run: dotnet tool update {where} BitMagic.X16M --version {previous} --allow-downgrade");
        }

        return sb.ToString().TrimEnd();
    }
}
