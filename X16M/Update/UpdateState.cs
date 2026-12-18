using System.Text.Json;
using System.Text.Json.Serialization;

namespace X16M.Update;

/// <summary>
/// Update state shared by every X16M the user runs, in %LOCALAPPDATA%\BitMagic\x16m
/// (~/.local/share/BitMagic/x16m). Losing a write to another instance does no harm: the worst
/// case is an extra check.
/// </summary>
public sealed class UpdateState
{
    public DateTime? LastCheckUtc { get; set; }
    public string? LatestVersion { get; set; }
    public string? LastRunVersion { get; set; }
    public string? PreviousVersion { get; set; }
    public string? LastResult { get; set; }

    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BitMagic", "x16m");

    public static string StatePath => Path.Combine(Folder, "update-state.json");
    public static string LogPath => Path.Combine(Folder, "x16m.log");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static UpdateState Load()
    {
        try
        {
            if (File.Exists(StatePath))
                return JsonSerializer.Deserialize<UpdateState>(File.ReadAllText(StatePath), JsonOptions) ?? new UpdateState();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // broken or mid-write, start again
        }

        return new UpdateState();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var temp = $"{StatePath}.{Environment.ProcessId}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temp, StatePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            UpdateLog.Write($"couldn't save update state: {e.Message}");
        }
    }
}

/// <summary>
/// One line per start, normal exit and update step, shared by every X16M. A start with no
/// matching exit was a session that got killed, so this also shows how often update on exit
/// gets its chance. Never stdout: that's the MCP channel.
/// </summary>
public static class UpdateLog
{
    private const long MaxSize = 512 * 1024;

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.ProcessId}] {message}";
        try { Console.Error.WriteLine($"X16M: {message}"); } catch { /* ignore */ }

        try
        {
            Directory.CreateDirectory(UpdateState.Folder);

            var info = new FileInfo(UpdateState.LogPath);
            if (info.Exists && info.Length > MaxSize)
                File.Move(info.FullName, info.FullName + ".old", overwrite: true);

            using var stream = new FileStream(UpdateState.LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            using var writer = new StreamWriter(stream);
            writer.WriteLine(line);
        }
        catch
        {
            // a log must never stop X16M
        }
    }
}
