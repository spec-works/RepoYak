using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RepoYak.Api;

public sealed class WindowsTrayIconService(
    AgentRegistry registry,
    IHostApplicationLifetime lifetime,
    ILogger<WindowsTrayIconService> logger) : IHostedService
{
    private const uint TrayCallbackMessage = 0x8000;
    private const uint WindowCloseMessage = 0x0010;
    private const uint WindowDestroyMessage = 0x0002;
    private const uint TimerMessage = 0x0113;
    private const uint CommandMessage = 0x0111;
    private const uint PaintMessage = 0x000F;
    private const uint EraseBackgroundMessage = 0x0014;
    private const uint LeftButtonDownMessage = 0x0201;
    private const nuint TimerId = 1;
    private const nuint PopupTimerId = 2;
    private const uint IconId = 1;
    private const uint LoadFromFile = 0x0010;
    private const uint TraySelect = 0x0400;
    private const uint TrayContextMenu = 0x007B;
    private const uint MenuShowStatus = 1;
    private const uint MenuExit = 2;
    private const uint TrackPopupRightAlign = 0x0008;
    private const uint TrackPopupBottomAlign = 0x0020;

    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Thread? _thread;
    private nint _window;
    private nint _statusWindow;
    private nint _icon;
    private nint _popupIcon;
    private WindowProc? _windowProc;
    private WindowProc? _statusWindowProc;
    private string? _lastTooltip;
    private string _popupStatus = "";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            _stopped.TrySetResult();
            return Task.CompletedTask;
        }

        _thread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "RepoYak notification icon"
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_window != 0)
        {
            NativeMethods.PostMessage(_window, WindowCloseMessage, 0, 0);
        }

        await _stopped.Task.WaitAsync(cancellationToken);
    }

    internal static string StatusText(IReadOnlyList<AgentRegistrationView> agents)
    {
        var listening = agents.Count(agent => agent.Status == "ready");
        return listening == 1 ? "1 agent listening" : $"{listening} agents listening";
    }

    private void RunMessageLoop()
    {
        var added = false;
        var created = false;
        var statusClassCreated = false;
        try
        {
            var instance = NativeMethods.GetModuleHandle(null);
            _icon = LoadIcon();
            _popupIcon = LoadIcon(48);
            _windowProc = WindowProcedure;
            var windowClass = new WindowClass
            {
                Size = (uint)Marshal.SizeOf<WindowClass>(),
                Instance = instance,
                ClassName = "RepoYakTrayWindow",
                WindowProcedure = _windowProc,
                Icon = _icon,
                SmallIcon = _icon
            };
            if (NativeMethods.RegisterClassEx(ref windowClass) == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            created = true;

            _statusWindowProc = StatusWindowProcedure;
            var statusWindowClass = new WindowClass
            {
                Size = (uint)Marshal.SizeOf<WindowClass>(),
                Instance = instance,
                ClassName = "RepoYakStatusWindow",
                WindowProcedure = _statusWindowProc,
                Icon = _icon,
                SmallIcon = _icon,
                Background = 0
            };
            if (NativeMethods.RegisterClassEx(ref statusWindowClass) == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            statusClassCreated = true;

            _window = NativeMethods.CreateWindowEx(
                0, windowClass.ClassName, "RepoYak", 0, 0, 0, 0, 0, 0, 0, instance, 0);
            if (_window == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var status = GetStatus();
            var data = NewNotifyIconData(_icon, status);
            if (!NativeMethods.ShellNotifyIcon(NotifyIconMessage.Add, ref data))
            {
                throw new InvalidOperationException("Windows rejected the RepoYak notification icon.");
            }
            added = true;
            _lastTooltip = status;
            NativeMethods.SetTimer(_window, TimerId, 1000, 0);
            ShowStatusPopup(status);

            while (NativeMethods.GetMessage(out var message, 0, 0, 0) > 0)
            {
                NativeMethods.TranslateMessage(ref message);
                NativeMethods.DispatchMessage(ref message);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "RepoYak notification icon failed");
        }
        finally
        {
            if (_window != 0)
            {
                NativeMethods.KillTimer(_window, TimerId);
                if (added)
                {
                    var data = NewNotifyIconData();
                    NativeMethods.ShellNotifyIcon(NotifyIconMessage.Delete, ref data);
                }
                if (NativeMethods.IsWindow(_window))
                {
                    NativeMethods.DestroyWindow(_window);
                }
            }
            if (created)
            {
                NativeMethods.UnregisterClass("RepoYakTrayWindow", NativeMethods.GetModuleHandle(null));
            }
            if (statusClassCreated)
            {
                NativeMethods.UnregisterClass("RepoYakStatusWindow", NativeMethods.GetModuleHandle(null));
            }
            if (_icon != 0)
            {
                NativeMethods.DestroyIcon(_icon);
                _icon = 0;
            }
            if (_popupIcon != 0)
            {
                NativeMethods.DestroyIcon(_popupIcon);
                _popupIcon = 0;
            }
            _stopped.TrySetResult();
        }
    }

    private nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case TimerMessage:
                UpdateStatus();
                return 0;
            case TrayCallbackMessage:
                var trayEvent = (uint)lParam;
                if (trayEvent is 0x0201 or 0x0202 or 0x0203 or TraySelect or 0x0401)
                {
                    ShowStatusPopup(GetStatus());
                }
                else if (trayEvent is 0x0204 or 0x0205 or TrayContextMenu)
                {
                    ShowContextMenu();
                }
                return 0;
            case CommandMessage:
                if ((uint)wParam == MenuShowStatus)
                {
                    ShowStatusPopup(GetStatus());
                }
                else if ((uint)wParam == MenuExit)
                {
                    lifetime.StopApplication();
                }
                return 0;
            case WindowCloseMessage:
                NativeMethods.DestroyWindow(window);
                return 0;
            case WindowDestroyMessage:
                NativeMethods.PostQuitMessage(0);
                return 0;
            default:
                return NativeMethods.DefWindowProc(window, message, wParam, lParam);
        }
    }

    private void UpdateStatus()
    {
        var status = GetStatus();
        if (status == _lastTooltip)
        {
            return;
        }

        var data = NewNotifyIconData(tooltip: status);
        if (NativeMethods.ShellNotifyIcon(NotifyIconMessage.Modify, ref data))
        {
            _lastTooltip = status;
        }
        else
        {
            logger.LogWarning("Windows did not update the RepoYak notification status");
        }
    }

    private string GetStatus() => StatusText(registry.List());

    private void ShowContextMenu()
    {
        var menu = NativeMethods.CreatePopupMenu();
        if (menu == 0)
        {
            logger.LogWarning("Windows could not create the RepoYak tray menu");
            return;
        }

        try
        {
            NativeMethods.AppendMenu(menu, 0, MenuShowStatus, "Show status");
            NativeMethods.AppendMenu(menu, 0x0800, 0, null);
            NativeMethods.AppendMenu(menu, 0, MenuExit, "Exit RepoYak");
            if (!NativeMethods.GetCursorPos(out var point))
            {
                return;
            }
            NativeMethods.SetForegroundWindow(_window);
            NativeMethods.TrackPopupMenu(menu,
                TrackPopupRightAlign | TrackPopupBottomAlign,
                point.X, point.Y, 0, _window, 0);
        }
        finally
        {
            NativeMethods.PostMessage(_window, 0, 0, 0);
            NativeMethods.DestroyMenu(menu);
        }
    }

    private nint LoadIcon(int size = 16)
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "repoyak.ico");
        var icon = File.Exists(iconPath)
            ? NativeMethods.LoadImage(0, iconPath, 1, size, size, LoadFromFile)
            : 0;
        if (icon != 0)
        {
            return icon;
        }

        if (File.Exists(iconPath))
        {
            logger.LogWarning("Could not load RepoYak icon from {IconPath}; using the system application icon", iconPath);
        }
        return NativeMethods.CopyIcon(NativeMethods.LoadIcon(0, new nint(32512)));
    }

    private void ShowStatusPopup(string status)
    {
        if (NativeMethods.IsWindow(_statusWindow))
        {
            _popupStatus = status;
            NativeMethods.InvalidateRect(_statusWindow, 0, true);
            NativeMethods.SetTimer(_statusWindow, PopupTimerId, 5000, 0);
            NativeMethods.SetForegroundWindow(_statusWindow);
            return;
        }

        _popupStatus = status;
        NativeMethods.GetCursorPos(out var cursor);
        _statusWindow = NativeMethods.CreateWindowEx(
            0x00000088, "RepoYakStatusWindow", "RepoYak",
            0x80000000, Math.Max(0, cursor.X - 370), Math.Max(0, cursor.Y - 150),
            350, 122, 0, 0, NativeMethods.GetModuleHandle(null), 0);
        if (_statusWindow == 0)
        {
            logger.LogWarning("Windows could not display the RepoYak status popup");
            return;
        }
        NativeMethods.SetTimer(_statusWindow, PopupTimerId, 5000, 0);
        NativeMethods.ShowWindow(_statusWindow, 8);
        NativeMethods.SetForegroundWindow(_statusWindow);
    }

    private nint StatusWindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        if (message == EraseBackgroundMessage)
        {
            return 1;
        }
        if (message == PaintMessage)
        {
            PaintStatusWindow(window);
            return 0;
        }
        if (message == TimerMessage && wParam == PopupTimerId)
        {
            NativeMethods.DestroyWindow(window);
            return 0;
        }
        if (message == WindowCloseMessage)
        {
            NativeMethods.DestroyWindow(window);
            return 0;
        }
        if (message == LeftButtonDownMessage)
        {
            NativeMethods.DestroyWindow(window);
            return 0;
        }
        if (message == WindowDestroyMessage)
        {
            _statusWindow = 0;
        }
        return NativeMethods.DefWindowProc(window, message, wParam, lParam);
    }

    private void PaintStatusWindow(nint window)
    {
        var device = NativeMethods.BeginPaint(window, out var paint);
        try
        {
            var background = NativeMethods.CreateSolidBrush(0x00FAFAFA);
            var green = NativeMethods.CreateSolidBrush(0x004EC14A);
            try
            {
                var bounds = new Rectangle { Left = 0, Top = 0, Right = 350, Bottom = 122 };
                NativeMethods.FillRect(device, ref bounds, background);
                NativeMethods.SetBkMode(device, 1);
                NativeMethods.DrawIconEx(device, 24, 34, _popupIcon, 48, 48, 0, 0, 3);

                var greenOld = NativeMethods.SelectObject(device, green);
                NativeMethods.Ellipse(device, 300, 22, 308, 30);
                NativeMethods.SelectObject(device, greenOld);

                var titleFont = NativeMethods.CreateFont(-22, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
                var bodyFont = NativeMethods.CreateFont(-17, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
                try
                {
                    var oldFont = NativeMethods.SelectObject(device, titleFont);
                    NativeMethods.SetTextColor(device, 0x002B251F);
                    var title = new Rectangle { Left = 92, Top = 25, Right = 326, Bottom = 57 };
                    NativeMethods.DrawText(device, "RepoYak is running", -1, ref title, 0);
                    NativeMethods.SelectObject(device, bodyFont);
                    NativeMethods.SetTextColor(device, 0x00635E58);
                    var status = new Rectangle { Left = 92, Top = 59, Right = 326, Bottom = 91 };
                    NativeMethods.DrawText(device, _popupStatus, -1, ref status, 0);
                    NativeMethods.SelectObject(device, oldFont);
                }
                finally
                {
                    NativeMethods.DeleteObject(titleFont);
                    NativeMethods.DeleteObject(bodyFont);
                }
            }
            finally
            {
                NativeMethods.DeleteObject(background);
                NativeMethods.DeleteObject(green);
            }
        }
        finally
        {
            NativeMethods.EndPaint(window, ref paint);
        }
    }

    private NotifyIconData NewNotifyIconData(nint icon = 0, string? tooltip = null)
    {
        return new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = _window,
            Id = IconId,
            Flags = (icon != 0 ? NotifyIconFlags.Message | NotifyIconFlags.Icon : 0)
                | (tooltip is null ? 0 : NotifyIconFlags.Tip),
            CallbackMessage = TrayCallbackMessage,
            Icon = icon,
            Tip = tooltip ?? ""
        };
    }

    private delegate nint WindowProc(nint window, uint message, nuint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size;
        public uint Style;
        public WindowProc WindowProcedure;
        public int ClassExtraBytes;
        public int WindowExtraBytes;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string ClassName;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public NotifyIconFlags Flags;
        public uint CallbackMessage;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public NotifyIconState State;
        public NotifyIconState StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public NotifyIconInfoFlags InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [Flags]
    private enum NotifyIconFlags : uint
    {
        Message = 0x01,
        Icon = 0x02,
        Tip = 0x04,
        Info = 0x10
    }

    [Flags]
    private enum NotifyIconState : uint
    {
        None = 0
    }

    private enum NotifyIconInfoFlags : uint
    {
        Info = 0x01,
        User = 0x04
    }

    private enum NotifyIconMessage : uint
    {
        Add = 0,
        Modify = 1,
        Delete = 2,
        SetVersion = 4
    }

    private struct WindowMessage
    {
        public nint Window;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintStruct
    {
        public nint DeviceContext;
        public bool Erase;
        public Rectangle Paint;
        public bool Restore;
        public bool IncrementalPaint;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] Reserved;
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern nint GetModuleHandle(string? moduleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern ushort RegisterClassEx(ref WindowClass windowClass);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool UnregisterClass(string className, nint instance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern nint CreateWindowEx(
            uint extendedStyle, string className, string windowName, uint style,
            int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

        [DllImport("user32.dll")]
        public static extern nint DefWindowProc(nint window, uint message, nuint wParam, nint lParam);

        [DllImport("user32.dll")]
        public static extern int GetMessage(out WindowMessage message, nint window, uint min, uint max);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref WindowMessage message);

        [DllImport("user32.dll")]
        public static extern nint DispatchMessage(ref WindowMessage message);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

        [DllImport("user32.dll")]
        public static extern void PostQuitMessage(int exitCode);

        [DllImport("user32.dll")]
        public static extern bool DestroyWindow(nint window);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(nint window);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(nint window, int command);

        [DllImport("user32.dll")]
        public static extern bool InvalidateRect(nint window, nint rectangle, bool erase);

        [DllImport("user32.dll")]
        public static extern nint BeginPaint(nint window, out PaintStruct paint);

        [DllImport("user32.dll")]
        public static extern bool EndPaint(nint window, ref PaintStruct paint);

        [DllImport("user32.dll")]
        public static extern int FillRect(nint deviceContext, ref Rectangle rectangle, nint brush);

        [DllImport("gdi32.dll")]
        public static extern int SetBkMode(nint deviceContext, int mode);

        [DllImport("user32.dll")]
        public static extern bool DrawIconEx(nint deviceContext, int x, int y, nint icon, int width,
            int height, uint step, nint animationState, uint flags);

        [DllImport("gdi32.dll")]
        public static extern nint CreateSolidBrush(uint color);

        [DllImport("gdi32.dll")]
        public static extern nint SelectObject(nint deviceContext, nint obj);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(nint obj);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        public static extern nint CreateFont(int height, int width, int escapement, int orientation,
            int weight, uint italic, uint underline, uint strikeout, uint charset, uint precision,
            uint clipPrecision, uint quality, uint pitchAndFamily, string faceName);

        [DllImport("gdi32.dll")]
        public static extern uint SetTextColor(nint deviceContext, uint color);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int DrawText(nint deviceContext, string text, int count,
            ref Rectangle rectangle, uint format);

        [DllImport("gdi32.dll")]
        public static extern bool Ellipse(nint deviceContext, int left, int top, int right, int bottom);

        [DllImport("user32.dll")]
        public static extern nint LoadIcon(nint instance, nint iconName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern nint CopyIcon(nint icon);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(nint icon);

        [DllImport("user32.dll")]
        public static extern nuint SetTimer(nint window, nuint id, uint interval, nint procedure);

        [DllImport("user32.dll")]
        public static extern bool KillTimer(nint window, nuint id);

        [DllImport("user32.dll")]
        public static extern nint CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool AppendMenu(nint menu, uint flags, nuint id, string? text);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(nint window);

        [DllImport("user32.dll")]
        public static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rectangle);

        [DllImport("user32.dll")]
        public static extern bool DestroyMenu(nint menu);

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
        public static extern bool ShellNotifyIcon(NotifyIconMessage message, ref NotifyIconData data);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }
}
