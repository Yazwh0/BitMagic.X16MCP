using System.ComponentModel;
using ModelContextProtocol.Server;
using X16M.Dap;

namespace X16M.Tools;

[McpServerToolType]
public static class VideoTools
{
    [McpServerTool(Name = "start_video_recording", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("Starts recording the running target's display and audio to an MP4 (H.264 and AAC), which needs ffmpeg on the PATH or the project's record.ffmpegPath. One video frame is recorded per emulated frame (59.52fps) with the audio played during it, so they stay in sync at any emulation speed and nothing is recorded while stopped at a breakpoint or paused. It starts at the next frame boundary. Only one video recording at a time, and it can't start while the project records its whole session (record.wholeSession). The program can also start and stop recordings itself with the .capturevideo directive. Call stop_video_recording to finish; it is also stopped when the session ends. Available even when attached to a session you don't own.")]
    public static async Task<string> StartVideoRecording(
        DapSession session,
        [Description("MP4 to write, relative to the project's base path, or absolute. {date} is replaced by the date and time, {n} by the next free number. Defaults to the project's record.path, or recordings/capture-{n}.mp4. Missing directories are created.")] string? path = null,
        [Description("Whole number scale for the 640x480 display, nearest neighbour. Defaults to the project's record.scale, or 2.")] int? scale = null,
        [Description("If the encoder can't keep up, slow the emulator rather than repeat frames. Defaults to the project's record.lossless, or false.")] bool? lossless = null)
    {
        var response = await session.StartVideoRecording(path, scale, lossless);

        return response.Success
            ? $"Recording video to {response.Path}."
            : $"Failed to start video recording: {response.Error}";
    }

    [McpServerTool(Name = "stop_video_recording", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("Stops the video recording started by start_video_recording (or by .capturevideo, or a whole session recording) and waits for the MP4 to be written. Reports the file, its length in emulated time and frames, and how many frames were repeated because the encoder fell behind.")]
    public static async Task<string> StopVideoRecording(DapSession session)
    {
        var response = await session.StopVideoRecording();

        if (response.Success)
        {
            var repeated = response.RepeatedFrames == 0 ? "" : $", {response.RepeatedFrames} repeated as the encoder fell behind";
            return $"Saved video {response.Path}, {response.Seconds:0.00}s ({response.Frames} frames{repeated}).";
        }

        return response.Path == null
            ? $"Failed to stop video recording: {response.Error}"
            : $"Video recording {response.Path} failed: {response.Error}";
    }
}
