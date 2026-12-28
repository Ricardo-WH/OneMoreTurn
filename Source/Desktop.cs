using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MonitorScreen = System.Windows.Forms.Screen;

namespace OneMoreTurn
{
    internal static class Desktop
    {
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetStyle(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetStyle(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Bounds rect);
        [StructLayout(LayoutKind.Sequential)] private struct Bounds { public int Left, Top, Right, Bottom; }
        private static readonly int session = CurrentSession();

        private static int CurrentSession()
        {
            using (Process p = Process.GetCurrentProcess()) return p.SessionId;
        }

        // Read process names and top-level window handles only, in this login session.
        internal static bool FindGame(out IntPtr game)
        {
            game = IntPtr.Zero;
            bool detected = false;
            IntPtr front = GetForegroundWindow();
            Process[] all;
            try { all = Process.GetProcesses(); }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
            foreach (Process p in all)
            {
                using (p)
                {
                    try
                    {
                        if (!GameNames.IsGame(p.ProcessName) || p.SessionId != session) continue;
                        detected = true;
                        IntPtr hwnd = p.MainWindowHandle;
                        if (game == IntPtr.Zero || hwnd == front) game = hwnd;
                    }
                    catch (InvalidOperationException) { } // A process may exit during enumeration.
                    catch (Win32Exception) { }
                    catch (NotSupportedException) { }
                }
            }
            return detected;
        }

        internal static void Prepare(Window window, bool clickThrough)
        {
            const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
            const int WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            int ex = GetStyle(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW;
            // WPF AllowsTransparency provides WS_EX_LAYERED for the overlay.
            if (clickThrough) ex |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
            SetStyle(hwnd, GWL_EXSTYLE, ex);
        }

        internal static void Place(Window window, IntPtr game, bool isPrompt, bool raise)
        {
            var screen = game == IntPtr.Zero ? MonitorScreen.PrimaryScreen : MonitorScreen.FromHandle(game);
            if (screen == null) return;
            var area = screen.Bounds;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            Bounds rect;
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out rect)) return;
            int w = rect.Right - rect.Left, h = rect.Bottom - rect.Top;
            int x = Layout.Horizontal(area.Left, area.Width, w);
            int y = Layout.Vertical(area.Top, area.Height, h, isPrompt);
            const uint NoSize = 1, NoActivate = 16, NoZOrder = 4;
            if (raise || x != rect.Left || y != rect.Top)
                SetWindowPos(hwnd, new IntPtr(-1), x, y, 0, 0, NoSize | NoActivate | (raise ? 0u : NoZOrder));
        }

        internal static void RequestFocus(Window window)
        {
            window.Activate();
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (GetForegroundWindow() != hwnd) SetForegroundWindow(hwnd);
            if (window.IsActive) window.Focus();
        }
    }
}
