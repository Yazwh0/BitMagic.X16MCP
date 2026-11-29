using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;

namespace X16M.Dap;

/// <summary>
/// Client-side mirror of X16D's "nmiButton" custom DAP request
/// (BitMagic.X16Debugger/CustomMessage/NmiButton.cs). Presses the NMI button, the same as the
/// emulator window's icon menu: the SMC holds the NMI line for 300ms, so the CPU takes one NMI.
/// </summary>
internal sealed class NmiButtonRequest : DebugRequestWithResponse<NmiButtonRequestArguments, NmiButtonRequestResponse>
{
    public NmiButtonRequest() : base("nmiButton")
    {
    }
}

internal sealed class NmiButtonRequestArguments : DebugRequestArguments
{
}

public sealed class NmiButtonRequestResponse : ResponseBody
{
    public bool Success { get; set; }
    public string? Error { get; set; }
}
