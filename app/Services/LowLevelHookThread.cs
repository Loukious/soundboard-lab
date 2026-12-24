using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SoundboardLab.Services;

// Windows delivers every key press and mouse move on the desktop to the thread
// that installed a low-level hook, and waits for its reply. That thread must do
// nothing else: on the UI thread, any layout or first-use pause in this app would
// also freeze the mouse and keyboard in every other application.
internal sealed class LowLevelHookThread : IDisposable
{
    internal delegate nint HookProc(int code, nint wParam, nint lParam);
    private readonly HookProc keyboardProc, mouseProc;
    private readonly Thread thread;
    private readonly ManualResetEventSlim ready = new();
    private uint nativeThreadId;
    private Win32Exception? failure;
    internal int ManagedThreadId => thread.ManagedThreadId;

    internal LowLevelHookThread(HookProc keyboard, HookProc mouse)
    {
        keyboardProc = keyboard; mouseProc = mouse;
        thread = new(Run) { IsBackground = true, Name = "Global hotkey hooks", Priority = ThreadPriority.Highest };
        thread.Start(); ready.Wait();
        if (failure is not null) { thread.Join(); throw failure; }
    }
    private void Run()
    {
        nint keyboardHook = 0, mouseHook = 0;
        try {
            nativeThreadId = GetCurrentThreadId();
            // Create this thread's message queue before Dispose can post to it.
            PeekMessage(out _, 0, 0, 0, 0);
            nint module = GetModuleHandle(null);
            keyboardHook = SetWindowsHookEx(13, keyboardProc, module, 0);
            if (keyboardHook == 0) { failure = new(Marshal.GetLastWin32Error(), "Cannot install keyboard hook."); return; }
            mouseHook = SetWindowsHookEx(14, mouseProc, module, 0);
            if (mouseHook == 0) { failure = new(Marshal.GetLastWin32Error(), "Cannot install mouse hook."); return; }
            ready.Set();
            // Hook callbacks run inside GetMessage. This thread owns no windows,
            // so the only message it receives is the WM_QUIT posted by Dispose.
            while (GetMessage(out _, 0, 0, 0) > 0) { }
        }
        finally {
            if (mouseHook != 0) UnhookWindowsHookEx(mouseHook);
            if (keyboardHook != 0) UnhookWindowsHookEx(keyboardHook);
            ready.Set();
        }
    }
    public void Dispose()
    {
        PostThreadMessage(nativeThreadId, 0x12, 0, 0);
        if (Thread.CurrentThread != thread) thread.Join();
    }
    [StructLayout(LayoutKind.Sequential)] private struct Message { public nint Window; public uint Id; public nint WParam, LParam; public uint Time; public int X, Y; public uint Private; }
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookEx(int id, HookProc proc, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern int GetMessage(out Message message, nint window, uint first, uint last);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Message message, nint window, uint first, uint last, uint remove);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, nint wParam, nint lParam);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? module);
}
