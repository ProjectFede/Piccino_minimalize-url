using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Piccino.Services;

public class Hotkey(Browser browser, IConfiguration configuration, string folder)
{
    private const uint Alt = 0x0001;
    private const uint Control = 0x0002;
    private const uint Shift = 0x0004;
    private const uint NoRepeat = 0x4000;
    private const uint QuitMessage = 0x0012;
    private const uint HotkeyMessage = 0x0312;
    private const int RestoreWindow = 9;

    private readonly string _file = Path.Combine(folder, "hotkey.txt");
    private uint _listener;

    public string? Keys { get; private set; }

    public void Restore()
    {
        if (OperatingSystem.IsWindows() && File.Exists(_file))
        {
            TryUse(File.ReadAllText(_file));
        }
    }

    [SupportedOSPlatform("windows")]
    public bool TrySet(string keys)
    {
        if (keys != Keys && !TryUse(keys))
        {
            return false;
        }

        File.WriteAllText(_file, keys);
        return true;
    }

    [SupportedOSPlatform("windows")]
    public void Remove()
    {
        if (Keys is not null)
        {
            Unregister(_listener);
            Keys = null;
        }

        File.Delete(_file);
    }

    [SupportedOSPlatform("windows")]
    protected virtual uint Register(string keys)
    {
        var listener = new TaskCompletionSource<uint>();
        new Thread(() => Listen(keys, listener)) { IsBackground = true }.Start();
        return listener.Task.Result;
    }

    [SupportedOSPlatform("windows")]
    protected virtual void Unregister(uint listener) => PostThreadMessage(listener, QuitMessage, 0, 0);

    [SupportedOSPlatform("windows")]
    private bool TryUse(string keys)
    {
        var listener = Register(keys);
        if (listener == 0)
        {
            return false;
        }

        if (Keys is not null)
        {
            Unregister(_listener);
        }

        _listener = listener;
        Keys = keys;
        return true;
    }

    [SupportedOSPlatform("windows")]
    private void Listen(string keys, TaskCompletionSource<uint> listener)
    {
        var modifiers = NoRepeat
            | (keys.Contains("Ctrl") ? Control : 0)
            | (keys.Contains("Alt") ? Alt : 0)
            | (keys.Contains("Shift") ? Shift : 0);
        if (!RegisterHotKey(0, 1, modifiers, keys.LastOrDefault()))
        {
            listener.SetResult(0);
            return;
        }

        listener.SetResult(GetCurrentThreadId());
        while (GetMessage(out var message, 0, 0, 0) > 0)
        {
            if (message.Id == HotkeyMessage)
            {
                ShowPiccino();
            }
        }

        UnregisterHotKey(0, 1);
    }

    [SupportedOSPlatform("windows")]
    private void ShowPiccino()
    {
        var window = FindWindow("Chrome_WidgetWin_1", "Piccino");
        if (window == 0)
        {
            browser.OpenWindow(configuration["Urls"]!);
            return;
        }

        if (IsIconic(window))
        {
            ShowWindow(window, RestoreWindow);
        }

        SetForegroundWindow(window);
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll", EntryPoint = "GetMessageW")]
    private static extern int GetMessage(out Message message, nint window, uint first, uint last);

    [DllImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    private static extern bool PostThreadMessage(uint threadId, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string title);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }
}
