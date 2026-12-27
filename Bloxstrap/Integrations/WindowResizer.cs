using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// Lets you drag the Roblox window smaller than the minimum size Roblox enforces.
    ///
    /// Roblox clamps its window to a minimum size while you drag an edge. Changing that limit itself
    /// would mean injecting into Roblox, so instead this watches the drag from outside: when you let
    /// go of an edge that Roblox stopped short, the window is resized to where the mouse actually is,
    /// using SWP_NOSENDCHANGING so Roblox can't clamp it again. If Roblox later snaps itself back to
    /// its minimum, the size you chose is put back.
    ///
    /// Only window positioning APIs are used; nothing touches the Roblox process itself.
    /// </summary>
    public class WindowResizer : IDisposable
    {
        private const string LOG_IDENT = "WindowResizer";

        // smallest outer size allowed, so the title bar stays grabbable
        private const int MinOuterWidth = 160;
        private const int MinOuterHeight = 90;

        [Flags]
        private enum Edge { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

        private readonly uint _robloxPid;
        private readonly WinEventDelegate _winEventProc;

        private IntPtr _hWnd;
        private IntPtr _hook;
        private DispatcherTimer? _guardTimer;

        // current drag
        private bool _sizing;
        private Edge _edges;
        private POINT _startCursor;
        private RECT _startRect;

        // size the user dragged to below Roblox's minimum, and the minimum Roblox clamped to
        private int? _userWidth, _userHeight;
        private int? _robloxMinWidth, _robloxMinHeight;

        public WindowResizer(long windowHandle, int robloxPid)
        {
            _hWnd = (IntPtr)windowHandle;
            _robloxPid = (uint)robloxPid;
            _winEventProc = OnWinEvent; // keep a reference so the GC doesn't collect the callback
        }

        public void Start()
        {
            App.Logger.WriteLine(LOG_IDENT, "Unlocking Roblox window size (drag an edge past Roblox's minimum and let go)");

            // WinEvent callbacks and the timer both run on the UI thread, so every coordinate
            // (cursor, window rect, SetWindowPos) is in the same DPI space
            App.Current.Dispatcher.Invoke(() =>
            {
                _hook = SetWinEventHook(EVENT_SYSTEM_MOVESIZESTART, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero,
                    _winEventProc, _robloxPid, 0, WINEVENT_OUTOFCONTEXT);

                if (_hook == IntPtr.Zero)
                    App.Logger.WriteLine(LOG_IDENT, "Failed to hook window move/size events");

                _guardTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                _guardTimer.Tick += (_, _) => GuardUserSize();
                _guardTimer.Start();
            });
        }

        private void OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (idObject != OBJID_WINDOW)
                return;

            // roblox can recreate its window; follow the new one
            if (hwnd != _hWnd)
            {
                if (IsWindow(_hWnd))
                    return;

                _hWnd = hwnd;
            }

            try
            {
                if (eventType == EVENT_SYSTEM_MOVESIZESTART)
                    OnSizeStart();
                else if (eventType == EVENT_SYSTEM_MOVESIZEEND)
                    OnSizeEnd();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to handle window drag: {ex.Message}");
            }
        }

        private void OnSizeStart()
        {
            _sizing = false;

            if (!GetCursorPos(out _startCursor) || !GetWindowRect(_hWnd, out _startRect))
                return;

            _edges = GetGrabbedEdges(_startCursor, _startRect);
            _sizing = _edges != Edge.None; // None means the title bar was dragged (a move)
        }

        private void OnSizeEnd()
        {
            if (!_sizing)
                return;

            _sizing = false;

            if (!GetCursorPos(out POINT cursor) || !GetWindowRect(_hWnd, out RECT current))
                return;

            int currentWidth = current.Right - current.Left;
            int currentHeight = current.Bottom - current.Top;

            // where each dragged edge would be if Roblox had followed the mouse
            int dx = cursor.X - _startCursor.X;
            int dy = cursor.Y - _startCursor.Y;

            RECT desired = current;

            if (_edges.HasFlag(Edge.Left))
                desired.Left = Math.Min(_startRect.Left + dx, desired.Right - MinOuterWidth);
            if (_edges.HasFlag(Edge.Right))
                desired.Right = Math.Max(_startRect.Right + dx, desired.Left + MinOuterWidth);
            if (_edges.HasFlag(Edge.Top))
                desired.Top = Math.Min(_startRect.Top + dy, desired.Bottom - MinOuterHeight);
            if (_edges.HasFlag(Edge.Bottom))
                desired.Bottom = Math.Max(_startRect.Bottom + dy, desired.Top + MinOuterHeight);

            int desiredWidth = desired.Right - desired.Left;
            int desiredHeight = desired.Bottom - desired.Top;

            bool clampedWidth = desiredWidth < currentWidth;
            bool clampedHeight = desiredHeight < currentHeight;

            if (!clampedWidth && !clampedHeight)
            {
                // a normal resize above Roblox's minimum: nothing to do, and stop guarding an older size
                _userWidth = _userHeight = null;
                return;
            }

            // only shrink the axes Roblox actually stopped short
            if (!clampedWidth)
            {
                desired.Left = current.Left;
                desired.Right = current.Right;
                desiredWidth = currentWidth;
            }
            else
            {
                _robloxMinWidth = currentWidth;
            }

            if (!clampedHeight)
            {
                desired.Top = current.Top;
                desired.Bottom = current.Bottom;
                desiredHeight = currentHeight;
            }
            else
            {
                _robloxMinHeight = currentHeight;
            }

            if (ApplySize(desired.Left, desired.Top, desiredWidth, desiredHeight))
            {
                _userWidth = desiredWidth;
                _userHeight = desiredHeight;
                App.Logger.WriteLine(LOG_IDENT, $"Resized Roblox window below its minimum to {desiredWidth}x{desiredHeight}");
            }
        }

        /// <summary>
        /// If Roblox snaps its window back to its minimum size on its own, put the user's size back.
        /// Any other size change (snapping, maximizing, a normal drag) is left alone.
        /// </summary>
        private void GuardUserSize()
        {
            if (_userWidth is null || _userHeight is null || _sizing)
                return;

            if (!IsWindow(_hWnd) || IsIconic(_hWnd) || IsZoomed(_hWnd))
                return;

            if (!GetWindowRect(_hWnd, out RECT current))
                return;

            int width = current.Right - current.Left;
            int height = current.Bottom - current.Top;

            if (width == _userWidth && height == _userHeight)
                return;

            bool snappedBackToMinimum =
                (_robloxMinWidth is not null && width == _robloxMinWidth) ||
                (_robloxMinHeight is not null && height == _robloxMinHeight);

            if (snappedBackToMinimum && width >= _userWidth && height >= _userHeight)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Roblox snapped back to {width}x{height}, restoring {_userWidth}x{_userHeight}");
                ApplySize(current.Left, current.Top, _userWidth.Value, _userHeight.Value);
            }
            else
            {
                // the user (or Windows) chose a different size: stop guarding
                _userWidth = _userHeight = null;
            }
        }

        private bool ApplySize(int x, int y, int width, int height)
        {
            if (SetWindowPos(_hWnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSENDCHANGING))
                return true;

            int error = Marshal.GetLastWin32Error();
            string hint = error == ERROR_ACCESS_DENIED
                ? " Roblox is running as administrator, so Windows blocks resizing it from Roblob. Turn off 'Run as administrator' for Roblox."
                : "";

            App.Logger.WriteLine(LOG_IDENT, $"SetWindowPos failed with Win32 error {error}.{hint}");
            return false;
        }

        /// <summary>
        /// Works out which edges were grabbed from where the cursor was when the drag started.
        /// The window rect includes the invisible resize borders, so the cursor sits just inside it.
        /// </summary>
        private Edge GetGrabbedEdges(POINT cursor, RECT rect)
        {
            double scale = Math.Max(1.0, GetDpiForWindow(_hWnd) / 96.0);
            int side = (int)Math.Ceiling(16 * scale);  // left/right/bottom resize zone
            int top = (int)Math.Ceiling(8 * scale);    // keep this thin so title bar drags count as moves

            Edge edges = Edge.None;

            if (cursor.X - rect.Left <= side) edges |= Edge.Left;
            else if (rect.Right - cursor.X <= side) edges |= Edge.Right;

            if (cursor.Y - rect.Top <= top) edges |= Edge.Top;
            else if (rect.Bottom - cursor.Y <= side) edges |= Edge.Bottom;

            return edges;
        }

        public void Dispose()
        {
            try
            {
                App.Current?.Dispatcher.Invoke(() =>
                {
                    _guardTimer?.Stop();

                    if (_hook != IntPtr.Zero)
                    {
                        UnhookWinEvent(_hook);
                        _hook = IntPtr.Zero;
                    }
                });
            }
            catch
            {
                // app is shutting down
            }

            GC.SuppressFinalize(this);
        }

        #region Win32

        private const uint EVENT_SYSTEM_MOVESIZESTART = 0x000A;
        private const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const int OBJID_WINDOW = 0;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOSENDCHANGING = 0x0400;
        private const int ERROR_ACCESS_DENIED = 5;

        private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X, Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        #endregion
    }
}
