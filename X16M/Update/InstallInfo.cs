namespace X16M.Update;

/// <summary>
/// How this X16M was installed. Only a dotnet tool install can update itself: it lives in
/// &lt;toolRoot&gt;/.store/bitmagic.x16m/&lt;version&gt;/bitmagic.x16m.&lt;rid&gt;/&lt;version&gt;/tools/&lt;tfm&gt;/&lt;rid&gt;/.
/// </summary>
public sealed record InstallInfo(string Kind, string? ToolRoot, string? StoreVersionFolder, bool IsGlobal)
{
    public bool IsTool => ToolRoot is not null;

    /// <summary>The arguments that pick this install for dotnet tool update.</summary>
    public IReadOnlyList<string> ToolArguments => IsGlobal ? ["-g"] : ["--tool-path", ToolRoot!];

    public static InstallInfo Detect(string baseDirectory)
    {
        var parts = Path.GetFullPath(baseDirectory)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        for (var i = 0; i + 2 < parts.Length; i++)
        {
            if (parts[i] != ".store" || !string.Equals(parts[i + 1], "bitmagic.x16m", StringComparison.OrdinalIgnoreCase))
                continue;

            var root = Join(parts, i);
            var store = Join(parts, i + 3);
            var globalRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "tools");
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var isGlobal = string.Equals(Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(globalRoot), comparison);

            return new InstallInfo(isGlobal ? "global tool" : "tool", root, store, isGlobal);
        }

        if (baseDirectory.Contains($"{Path.DirectorySeparatorChar}.nuget{Path.DirectorySeparatorChar}packages", StringComparison.OrdinalIgnoreCase))
            return new InstallInfo("local tool", null, null, false);

        if (File.Exists(Path.Combine(baseDirectory, "version.txt")))
            return new InstallInfo("release archive", null, null, false);

        return new InstallInfo("local build", null, null, false);
    }

    private static string Join(string[] parts, int count)
    {
        var path = string.Join(Path.DirectorySeparatorChar, parts.Take(count));
        // keep the root on Unix, Split drops the leading /
        return OperatingSystem.IsWindows() ? path : Path.DirectorySeparatorChar + path;
    }
}
