using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol;
using Microsoft.VisualStudio.Shared.VSCodeDebugProtocol.Messages;

namespace X16M.Dap;

/// <summary>
/// Client-side mirror of X16D's "startVideoRecording" custom DAP request
/// (BitMagic.X16Debugger/CustomMessage/VideoRecording.cs). Starts recording the display and audio to an MP4, one frame
/// per emulated frame, so nothing is recorded while the emulator is stopped.
/// </summary>
internal sealed class StartVideoRecordingRequest : DebugRequestWithResponse<StartVideoRecordingRequestArguments, StartVideoRecordingRequestResponse>
{
    public StartVideoRecordingRequest() : base("startVideoRecording")
    {
    }
}

internal sealed class StartVideoRecordingRequestArguments : DebugRequestArguments
{
    public string? Path { get; set; }
    public int? Scale { get; set; }
    public bool? Lossless { get; set; }
}

public sealed class StartVideoRecordingRequestResponse : ResponseBody
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? Path { get; set; }
}

/// <summary>
/// Client-side mirror of X16D's "stopVideoRecording" custom DAP request. Stops the recording and, with Wait, responds
/// once the MP4 is written.
/// </summary>
internal sealed class StopVideoRecordingRequest : DebugRequestWithResponse<StopVideoRecordingRequestArguments, StopVideoRecordingRequestResponse>
{
    public StopVideoRecordingRequest() : base("stopVideoRecording")
    {
    }
}

internal sealed class StopVideoRecordingRequestArguments : DebugRequestArguments
{
    public bool? Wait { get; set; }
}

public sealed class StopVideoRecordingRequestResponse : ResponseBody
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? Path { get; set; }
    public long Frames { get; set; }
    public long RepeatedFrames { get; set; }
    public double Seconds { get; set; }
    public bool Finishing { get; set; }
}
