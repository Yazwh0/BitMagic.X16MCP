using System.ComponentModel;
using ModelContextProtocol.Server;
using X16M.Dap;

namespace X16M.Tools;

[McpServerToolType]
public static class HistoryTools
{
    [McpServerTool(Name = "get_cpu_history", ReadOnly = true, Destructive = false, Idempotent = true)]
    [Description("Returns the most recently executed CPU instructions, most recent first, with the CPU's registers and flags before each one plus source file/line where known. Useful for seeing how execution actually reached the current stop, not just where it is now.")]
    public static async Task<string> GetCpuHistory(
        DapSession session,
        [Description("Number of instructions to return, most recent first. Capped at 1024, the size of one history page.")] int count = 50)
    {
        var response = await session.GetHistory();
        count = Math.Clamp(count, 1, 1024);

        var lines = response.HistoryItems.Take(count).Select(i =>
        {
            var line = $"clock {i.Clock,-10} {Registers(i)} {i.Flags} PC:${i.Pc:x4} {i.OpCode}";
            if (!string.IsNullOrEmpty(i.SourceFile))
                line += $" ({i.SourceFile}:{i.LineNumber})";
            return line;
        });

        return string.Join(Environment.NewLine, lines);

        // whichever the CPU has, or a 65C02's from an older X16D
        string Registers(HistoryItem i) => i.Registers is { } registers && registers.Count == response.RegisterNames.Count
            ? string.Join(' ', response.RegisterNames.Zip(registers, (name, value) => $"{name}:${value.ToLowerInvariant()}"))
            : $"A:${i.A:x2} X:${i.X:x2} Y:${i.Y:x2} SP:${i.Sp:x2}";
    }
}
