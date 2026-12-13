using System.ComponentModel;
using ModelContextProtocol.Server;
using X16M.Dap;

namespace X16M.Tools;

[McpServerToolType]
public static class InputTools
{
    [McpServerTool(Name = "send_key", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("Sends a single keyboard event to the running target, exactly as a real key press/release would arrive - one event per call, not a batch. To type a character, send it down then up (send_key twice); hold a modifier across other keys by sending it down, sending the other keys, then sending it up. Available even when attached to a session you don't own, since it amends emulator state rather than controlling execution - unlike set_breakpoints/continue_execution/step_*.")]
    public static async Task<string> SendKey(
        DapSession session,
        [Description("Key name, matching Silk.NET.Input.Key, e.g. \"A\", \"Number1\", \"Enter\", \"Space\", \"ShiftLeft\", \"ControlLeft\", \"AltLeft\", \"Up\"/\"Down\"/\"Left\"/\"Right\", \"F1\"-\"F12\", \"Backspace\", \"Escape\", \"Tab\", \"CapsLock\", \"Keypad0\"-\"Keypad9\".")] string key,
        [Description("true for key down (press), false for key up (release).")] bool down)
    {
        var response = await session.SendKey(key, down);

        return response.Success
            ? $"Sent key {key} {(down ? "down" : "up")}."
            : $"Failed to send key {key}: {response.Error}";
    }

    [McpServerTool(Name = "send_mouse", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("Sends a single mouse sample to the running target: a movement delta plus the mouse's current button state, exactly as a real mouse would report one - one sample per call, not a batch. The X16's mouse is relative (PS/2-style), not absolute, so there's no \"move to X,Y\" - only \"move by this much from wherever the cursor already is\". To click, send the button held (deltaX/deltaY 0 is fine) then send it released. Available even when attached to a session you don't own, since it amends emulator state rather than controlling execution - unlike set_breakpoints/continue_execution/step_*.")]
    public static async Task<string> SendMouse(
        DapSession session,
        [Description("Horizontal movement since the last sample, in pixels. Positive is right.")] int deltaX = 0,
        [Description("Vertical movement since the last sample, in pixels. Positive is down.")] int deltaY = 0,
        [Description("Whether the left button is currently held down.")] bool left = false,
        [Description("Whether the right button is currently held down.")] bool right = false,
        [Description("Whether the middle button is currently held down.")] bool middle = false,
        [Description("Whether button 4 (usually the back side button) is currently held down. Only reported while the SMC has the mouse as id 4, which it does by default; note the KERNAL never passes buttons 4 and 5 on, only code reading the mouse packets itself sees them.")] bool button4 = false,
        [Description("Whether button 5 (usually the forward side button) is currently held down. Same caveats as button4.")] bool button5 = false,
        [Description("Scroll wheel movement in notches. Positive scrolls down (towards the user), negative up, as a PS/2 mouse reports it. The KERNAL adds it up for mouse_get and BASIC's MWHEEL.")] int wheel = 0)
    {
        var response = await session.SendMouse(deltaX, deltaY, left, right, middle, button4, button5, wheel);

        var buttons = new[] { left ? "left" : null, right ? "right" : null, middle ? "middle" : null, button4 ? "4" : null, button5 ? "5" : null }.Where(b => b != null);

        return response.Success
            ? $"Sent mouse: delta ({deltaX}, {deltaY}), wheel {wheel}, buttons [{string.Join(", ", buttons)}]."
            : $"Failed to send mouse input: {response.Error}";
    }

    [McpServerTool(Name = "press_nmi", ReadOnly = false, Destructive = false, Idempotent = false)]
    [Description("Presses the X16's NMI button, the same as the emulator window's icon menu or Ctrl+Alt+PrtScr. As on the board the press goes through the SMC, which holds the NMI line for 300ms of emulated time, so the CPU takes exactly one NMI and a second press inside those 300ms is ignored. If the target is paused or stopped at a breakpoint, the NMI is taken once it runs again. Available even when attached to a session you don't own, since it amends emulator state rather than controlling execution.")]
    public static async Task<string> PressNmi(DapSession session)
    {
        var response = await session.PressNmiButton();

        return response.Success
            ? "Pressed the NMI button."
            : $"Failed to press the NMI button: {response.Error}";
    }

    [McpServerTool(Name = "set_vera_jp1", ReadOnly = false, Destructive = false, Idempotent = true)]
    [Description("Opens or closes VERA's JP1 jumper, or leave 'closed' out to see how it is. Closed sends VERA's SPI chip select to VERA's 2MB flash (which holds its bitstreams) rather than the SD card, as when updating VERA from the X16: with it closed the SD card can't be reached. The flash starts from the project's veraFlash file, or erased, and is saved to veraFlashOutput when the session ends; read it with read_memory's 'veraflash' space. Also says whether anything has erased or programmed the flash. Available even when attached to a session you don't own.")]
    public static async Task<string> SetVeraJp1(DapSession session,
        [Description("true to close JP1 (the flash), false to open it (the SD card). Leave out to just report it.")] bool? closed = null)
    {
        var response = await session.SetVeraJp1(closed);

        if (!response.Success)
            return $"Failed to set JP1: {response.Error}";

        return $"VERA's JP1 is {(response.Closed ? "closed: SPI reaches the flash" : "open: SPI reaches the SD card")}. " +
            $"The flash has {(response.FlashWritten ? "been" : "not been")} erased or programmed.";
    }
}
