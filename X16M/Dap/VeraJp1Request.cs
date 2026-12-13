using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;

namespace X16M.Dap;

/// <summary>
/// Client-side mirror of X16D's "veraJp1" custom DAP request
/// (BitMagic.X16Debugger/CustomMessage/VeraJp1.cs). Opens or closes VERA's JP1 jumper, which sends VERA's SPI chip
/// select to its flash rather than the SD card. Closed left out just reports it.
/// </summary>
internal sealed class VeraJp1Request : DebugRequestWithResponse<VeraJp1RequestArguments, VeraJp1RequestResponse>
{
    public VeraJp1Request() : base("veraJp1")
    {
    }
}

internal sealed class VeraJp1RequestArguments : DebugRequestArguments
{
    public bool? Closed { get; set; }
}

public sealed class VeraJp1RequestResponse : ResponseBody
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public bool Closed { get; set; }
    public bool FlashWritten { get; set; }
}
