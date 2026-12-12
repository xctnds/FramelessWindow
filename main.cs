#:sdk Microsoft.NET.Sdk
#:package Microsoft.Windows.CsWin32@0.3.371
#:property OutputType=WinExe
#:property TargetFramework=net10.0-windows
#:property AllowUnsafeBlocks=true
#:property NoWarn=CA1416

using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

internal static unsafe class Program
{
    private const uint WM_DESTROY = 0x0002;
    private const uint WM_SIZE = 0x0005;
    private const uint WM_PAINT = 0x000F;
    private const uint WM_CLOSE = 0x0010;
    private const uint WM_ERASEBKGND = 0x0014;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_NCCALCSIZE = 0x0083;
    private const uint WM_NCHITTEST = 0x0084;
    private const uint WM_NCACTIVATE = 0x0086;
    private const uint WM_NCMOUSEMOVE = 0x00A0;
    private const uint WM_NCLBUTTONDOWN = 0x00A1;
    private const uint WM_NCLBUTTONUP = 0x00A2;
    private const uint WM_NCLBUTTONDBLCLK = 0x00A3;
    private const uint WM_NCRBUTTONUP = 0x00A5;
    private const uint WM_SYSCOMMAND = 0x0112;
    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_CAPTURECHANGED = 0x0215;
    private const uint WM_NCMOUSELEAVE = 0x02A2;
    private const uint WM_MOUSELEAVE = 0x02A3;
    private const uint WM_DPICHANGED = 0x02E0;
    private const uint WM_DWMCOMPOSITIONCHANGED = 0x031E;

    private const nint HTCLIENT = 1;
    private const nint HTCAPTION = 2;
    private const nint HTMAXBUTTON = 9;
    private const nint HTLEFT = 10;
    private const nint HTRIGHT = 11;
    private const nint HTTOP = 12;
    private const nint HTTOPLEFT = 13;
    private const nint HTTOPRIGHT = 14;
    private const nint HTBOTTOM = 15;
    private const nint HTBOTTOMLEFT = 16;
    private const nint HTBOTTOMRIGHT = 17;

    private const uint SC_RESTORE = 0xF120;
    private const uint SC_MOVE = 0xF010;
    private const uint SC_SIZE = 0xF000;
    private const uint SC_MINIMIZE = 0xF020;
    private const uint SC_MAXIMIZE = 0xF030;
    private const uint SC_CLOSE = 0xF060;

    // Win10 1809~1909 为 19，Win10 2004+ 与 Win11 为 20
    private const DWMWINDOWATTRIBUTE DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = (DWMWINDOWATTRIBUTE)19;

    // Win10 无边框未激活时，uDWM 不会为 CyTopHeight=1 顶边绘制边框，用预乘半透明灰匹配左/右/下原生未激活边
    private const uint Win10DarkInactiveTopBorderBGRA = 0x702B2B2Bu;
    private const uint Win10LightInactiveTopBorderBGRA = 0x704E4E4Eu;
    private const uint DarkWindowBgColorRef = 0x00241E1Eu;          // #1E1E24 (BGR)
    private const uint DarkCaptionHoverColorRef = 0x003D3232u;      // #32323D (BGR)
    private const uint DarkCaptionIconActiveColorRef = 0x00F6F5F5u; // #F5F5F6 (BGR)
    private const uint DarkCaptionIconDimColorRef = 0x009B9390u;    // #90939B (BGR)
    private const uint LightWindowBgColorRef = 0x00FFFFFFu;         // #FFFFFF (BGR)
    private const uint LightCaptionHoverColorRef = 0x00E5E5E5u;     // #E5E5E5 (BGR)
    private const uint LightCaptionIconActiveColorRef = 0x001A1A1Au;// #1A1A1A (BGR)
    private const uint LightCaptionIconDimColorRef = 0x00999999u;   // #999999 (BGR)
    private const uint CaptionCloseHoverColorRef = 0x002311E8u;     // #E81123 (BGR)

    private enum CaptionBtn
    {
        None,
        Theme,
        Min,
        Max,
        Close
    }

    private static readonly bool IsWindows11 = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    private static readonly WNDPROC KeepAliveWndProc = WndProc;

    private static bool _isDarkTheme = false;
    private static bool _isWindowActive = true;
    private static CaptionBtn _hoveredBtn = CaptionBtn.None;
    private static CaptionBtn _pressedBtn = CaptionBtn.None;
    private static bool _trackingMouse;
    private static bool _trackingNcMouse;
    private static HCURSOR _hCursorArrow;

    [STAThread]
    private static void Main()
    {
        PInvoke.SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        HINSTANCE hInstance = (HINSTANCE)(nint)PInvoke.GetModuleHandle((PCWSTR)null);
        _hCursorArrow = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW);

        fixed (char* pClassName = "NativeFramelessWnd")
        fixed (char* pWindowName = "Native Frameless")
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                style = WNDCLASS_STYLES.CS_HREDRAW | WNDCLASS_STYLES.CS_VREDRAW,
                lpfnWndProc = KeepAliveWndProc,
                hInstance = hInstance,
                hCursor = _hCursorArrow,
                lpszClassName = pClassName
            };

            if (PInvoke.RegisterClassEx(in wc) == 0)
                throw new InvalidOperationException($"RegisterClassEx failed: {Marshal.GetLastWin32Error()}");

            HWND hwnd = PInvoke.CreateWindowEx(
                0,
                pClassName,
                pWindowName,
                WINDOW_STYLE.WS_OVERLAPPEDWINDOW,
                260,
                140,
                980,
                680,
                HWND.Null,
                HMENU.Null,
                hInstance,
                null);

            if (hwnd == HWND.Null)
                throw new InvalidOperationException($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");

            ApplyNativeFrameTheme(hwnd);
            UpdateDwmFrameMargins(hwnd);
            PInvoke.SetWindowPos(
                hwnd,
                HWND.Null,
                0,
                0,
                0,
                0,
                SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED |
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
                SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                SET_WINDOW_POS_FLAGS.SWP_NOZORDER |
                SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

            PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOW);
            PInvoke.UpdateWindow(hwnd);

            MSG msg;
            while (PInvoke.GetMessage(&msg, HWND.Null, 0, 0) > 0)
            {
                PInvoke.TranslateMessage(&msg);
                PInvoke.DispatchMessage(&msg);
            }
        }
    }

    // ApplyNativeFrameTheme 通过 DWMWA_USE_IMMERSIVE_DARK_MODE 切换 Win10/Win11 原生边框深浅色模式
    private static void ApplyNativeFrameTheme(HWND hwnd)
    {
        BOOL useDark = _isDarkTheme;
        HRESULT hr = PInvoke.DwmSetWindowAttribute(
            hwnd,
            DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE,
            &useDark,
            (uint)sizeof(BOOL));
        if (hr.Failed)
        {
            _ = PInvoke.DwmSetWindowAttribute(
                hwnd,
                DWMWA_USE_IMMERSIVE_DARK_MODE_OLD,
                &useDark,
                (uint)sizeof(BOOL));
        }

        if (!IsWindows11)
        {
            if (PInvoke.GetForegroundWindow() == hwnd)
            {
                PInvoke.DefWindowProc(hwnd, WM_NCACTIVATE, 0, 0);
                PInvoke.DefWindowProc(hwnd, WM_NCACTIVATE, 1, 0);
            }
            PInvoke.RedrawWindow(
                hwnd,
                (RECT*)null,
                HRGN.Null,
                REDRAW_WINDOW_FLAGS.RDW_FRAME | REDRAW_WINDOW_FLAGS.RDW_INVALIDATE | REDRAW_WINDOW_FLAGS.RDW_UPDATENOW);
        }
    }

    // UpdateDwmFrameMargins 仅在 Win10 非最大化时扩展 1px 顶部玻璃区以维持原生阴影与上边框
    private static void UpdateDwmFrameMargins(HWND hwnd)
    {
        var margins = (!IsWindows11 && !IsMaximized(hwnd))
            ? new MARGINS { cyTopHeight = 1 }
            : default;
        _ = PInvoke.DwmExtendFrameIntoClientArea(hwnd, &margins);
    }

    private static uint GetWindowDpi(HWND hwnd)
    {
        uint dpi = PInvoke.GetDpiForWindow(hwnd);
        return dpi > 0 ? dpi : 96u;
    }

    private static int ScaleDpi(int val, uint dpi) =>
        (val * (int)dpi + 48) / 96;

    private static (int cxFrame, int cyFrame) GetResizeFrameThickness(HWND hwnd)
    {
        uint dpi = GetWindowDpi(hwnd);
        int cx = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSIZEFRAME, dpi);
        int cy = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CYSIZEFRAME, dpi);
        int pad = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXPADDEDBORDER, dpi);
        if (cx == 0 && cy == 0)
        {
            cx = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSIZEFRAME);
            cy = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSIZEFRAME);
            pad = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXPADDEDBORDER);
        }
        return (cx + pad, cy + pad);
    }

    private static bool IsMaximized(HWND hwnd) => PInvoke.IsZoomed(hwnd);

    private static (int x, int y) UnpackLParam(LPARAM lParam) =>
        ((short)((nint)lParam & 0xFFFF), (short)(((nint)lParam >> 16) & 0xFFFF));

    private static bool PointInRect(in RECT r, int x, int y) =>
        x >= r.left && x < r.right && y >= r.top && y < r.bottom;

    private static void ToggleTheme(HWND hwnd)
    {
        _isDarkTheme = !_isDarkTheme;
        ApplyNativeFrameTheme(hwnd);
        PInvoke.InvalidateRect(hwnd, (RECT*)null, false);
    }

    private static (int w, int h, int topInset, int capH, RECT themeRect, RECT minRect, RECT maxRect, RECT closeRect) GetCaptionButtonRects(HWND hwnd)
    {
        PInvoke.GetClientRect(hwnd, out RECT rc);
        int w = rc.right - rc.left;
        int h = rc.bottom - rc.top;
        uint dpi = GetWindowDpi(hwnd);
        int topInset = (!IsWindows11 && !IsMaximized(hwnd)) ? 1 : 0;
        int capH = ScaleDpi(44, dpi);
        int btnW = ScaleDpi(46, dpi);

        var closeRect = new RECT { left = w - btnW, top = topInset, right = w, bottom = capH };
        var maxRect = new RECT { left = w - btnW * 2, top = topInset, right = w - btnW, bottom = capH };
        var minRect = new RECT { left = w - btnW * 3, top = topInset, right = w - btnW * 2, bottom = capH };
        var themeRect = new RECT { left = w - btnW * 4, top = topInset, right = w - btnW * 3, bottom = capH };
        return (w, h, topInset, capH, themeRect, minRect, maxRect, closeRect);
    }

    private static CaptionBtn HitTestCaptionBtn(HWND hwnd, int x, int y)
    {
        var (_, _, _, _, themeRect, minRect, maxRect, closeRect) = GetCaptionButtonRects(hwnd);
        if (PointInRect(themeRect, x, y)) return CaptionBtn.Theme;
        if (PointInRect(minRect, x, y)) return CaptionBtn.Min;
        if (PointInRect(maxRect, x, y)) return CaptionBtn.Max;
        if (PointInRect(closeRect, x, y)) return CaptionBtn.Close;
        return CaptionBtn.None;
    }

    private static void ToggleMaximize(HWND hwnd)
    {
        PInvoke.ShowWindow(hwnd, IsMaximized(hwnd) ? SHOW_WINDOW_CMD.SW_RESTORE : SHOW_WINDOW_CMD.SW_MAXIMIZE);
    }

    private static LRESULT WndProc(HWND hWnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case WM_NCCALCSIZE:
            {
                if ((nuint)wParam != 0)
                {
                    NCCALCSIZE_PARAMS* nccp = (NCCALCSIZE_PARAMS*)(nint)lParam;
                    if (nccp == null)
                        return (LRESULT)0;

                    if (IsMaximized(hWnd))
                    {
                        HMONITOR mon = PInvoke.MonitorFromWindow(hWnd, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
                        var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
                        if (PInvoke.GetMonitorInfo(mon, &mi) && mi.rcWork.right > mi.rcWork.left)
                        {
                            nccp->rgrc._0 = mi.rcWork;
                            if (mi.rcWork.left == mi.rcMonitor.left &&
                                mi.rcWork.top == mi.rcMonitor.top &&
                                mi.rcWork.right == mi.rcMonitor.right &&
                                mi.rcWork.bottom == mi.rcMonitor.bottom)
                            {
                                nccp->rgrc._0.bottom--;
                            }
                        }
                    }
                    else
                    {
                        // 保留左/右/下原生边框与隐形缩放热区；Top 缩进保持 0，避免破坏 Win10 ExtendedFrameBounds
                        var (cxFrame, cyFrame) = GetResizeFrameThickness(hWnd);
                        nccp->rgrc._0.left += cxFrame;
                        nccp->rgrc._0.right -= cxFrame;
                        nccp->rgrc._0.bottom -= cyFrame;
                    }
                    return (LRESULT)0;
                }
                break;
            }

            case WM_SIZE:
                UpdateDwmFrameMargins(hWnd);
                PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                return (LRESULT)0;

            case WM_DWMCOMPOSITIONCHANGED:
                ApplyNativeFrameTheme(hWnd);
                UpdateDwmFrameMargins(hWnd);
                return (LRESULT)0;

            case WM_DPICHANGED:
            {
                RECT* s = (RECT*)(nint)lParam;
                if (s != null)
                {
                    PInvoke.SetWindowPos(
                        hWnd,
                        HWND.Null,
                        s->left,
                        s->top,
                        s->right - s->left,
                        s->bottom - s->top,
                        SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
                }
                return (LRESULT)0;
            }

            case WM_NCHITTEST:
                return HandleHitTest(hWnd, lParam);

            case WM_NCRBUTTONUP:
                if ((nint)(nuint)wParam == HTCAPTION)
                {
                    ShowSystemMenu(hWnd, lParam);
                    return (LRESULT)0;
                }
                break;

            case WM_GETMINMAXINFO:
            {
                MINMAXINFO* mmi = (MINMAXINFO*)(nint)lParam;
                if (mmi != null)
                {
                    uint dpi = GetWindowDpi(hWnd);
                    mmi->ptMinTrackSize.X = ScaleDpi(520, dpi);
                    mmi->ptMinTrackSize.Y = ScaleDpi(420, dpi);
                }
                return (LRESULT)0;
            }

            case WM_SETCURSOR:
                if (((nint)lParam & 0xFFFF) == HTCLIENT)
                {
                    PInvoke.SetCursor(_hCursorArrow);
                    return (LRESULT)1;
                }
                break;

            case WM_MOUSEMOVE:
            {
                if (!_trackingMouse)
                {
                    var tme = new TRACKMOUSEEVENT
                    {
                        cbSize = (uint)sizeof(TRACKMOUSEEVENT),
                        dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE,
                        hwndTrack = hWnd
                    };
                    PInvoke.TrackMouseEvent(ref tme);
                    _trackingMouse = true;
                }
                var (x, y) = UnpackLParam(lParam);
                CaptionBtn b = HitTestCaptionBtn(hWnd, x, y);
                if (b != _hoveredBtn)
                {
                    _hoveredBtn = b;
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                }
                return (LRESULT)0;
            }

            case WM_MOUSELEAVE:
                _trackingMouse = false;
                if (_hoveredBtn != CaptionBtn.None && !(IsWindows11 && _hoveredBtn == CaptionBtn.Max))
                {
                    _hoveredBtn = CaptionBtn.None;
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                }
                return (LRESULT)0;

            case WM_NCMOUSEMOVE:
                if (IsWindows11)
                {
                    if ((nint)(nuint)wParam == HTMAXBUTTON)
                    {
                        if (!_trackingNcMouse)
                        {
                            var tme = new TRACKMOUSEEVENT
                            {
                                cbSize = (uint)sizeof(TRACKMOUSEEVENT),
                                dwFlags = TRACKMOUSEEVENT_FLAGS.TME_NONCLIENT | TRACKMOUSEEVENT_FLAGS.TME_LEAVE,
                                hwndTrack = hWnd
                            };
                            PInvoke.TrackMouseEvent(ref tme);
                            _trackingNcMouse = true;
                        }
                        if (_hoveredBtn != CaptionBtn.Max)
                        {
                            _hoveredBtn = CaptionBtn.Max;
                            PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                        }
                        return (LRESULT)0;
                    }
                    else if (_hoveredBtn == CaptionBtn.Max)
                    {
                        _hoveredBtn = CaptionBtn.None;
                        PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                    }
                }
                break;

            case WM_NCMOUSELEAVE:
                _trackingNcMouse = false;
                if (_hoveredBtn == CaptionBtn.Max)
                {
                    _hoveredBtn = CaptionBtn.None;
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                }
                return (LRESULT)0;

            case WM_NCLBUTTONDOWN:
            case WM_NCLBUTTONDBLCLK:
                if (IsWindows11 && (nint)(nuint)wParam == HTMAXBUTTON)
                {
                    // 切勿交给 DefWindowProc，避免系统绘制老式原生按钮鬼影
                    _hoveredBtn = CaptionBtn.Max;
                    _pressedBtn = CaptionBtn.Max;
                    PInvoke.SetCapture(hWnd);
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                    return (LRESULT)0;
                }
                break;

            case WM_NCLBUTTONUP:
                if (IsWindows11 && (nint)(nuint)wParam == HTMAXBUTTON)
                {
                    if (_pressedBtn == CaptionBtn.Max)
                    {
                        _pressedBtn = CaptionBtn.None;
                        PInvoke.ReleaseCapture();
                        PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                        ToggleMaximize(hWnd);
                    }
                    return (LRESULT)0;
                }
                break;

            case WM_CAPTURECHANGED:
                if (_pressedBtn != CaptionBtn.None)
                {
                    _pressedBtn = CaptionBtn.None;
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                }
                return (LRESULT)0;

            case WM_LBUTTONDOWN:
            {
                var (x, y) = UnpackLParam(lParam);
                CaptionBtn b = HitTestCaptionBtn(hWnd, x, y);
                if (b != CaptionBtn.None)
                {
                    _pressedBtn = b;
                    PInvoke.SetCapture(hWnd);
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);
                    return (LRESULT)0;
                }
                break;
            }

            case WM_LBUTTONUP:
                if (_pressedBtn != CaptionBtn.None)
                {
                    CaptionBtn b = _pressedBtn;
                    _pressedBtn = CaptionBtn.None;
                    PInvoke.ReleaseCapture();
                    PInvoke.InvalidateRect(hWnd, (RECT*)null, false);

                    var (x, y) = UnpackLParam(lParam);
                    if (HitTestCaptionBtn(hWnd, x, y) == b)
                    {
                        switch (b)
                        {
                            case CaptionBtn.Theme:
                                ToggleTheme(hWnd);
                                break;
                            case CaptionBtn.Min:
                                PInvoke.ShowWindow(hWnd, SHOW_WINDOW_CMD.SW_MINIMIZE);
                                break;
                            case CaptionBtn.Max:
                                ToggleMaximize(hWnd);
                                break;
                            case CaptionBtn.Close:
                                PInvoke.PostMessage(hWnd, WM_CLOSE, 0, 0);
                                break;
                        }
                    }
                    return (LRESULT)0;
                }
                break;

            case WM_NCACTIVATE:
            {
                _isWindowActive = (nuint)wParam != 0;
                LRESULT ret = PInvoke.DefWindowProc(hWnd, msg, wParam, lParam);
                PInvoke.RedrawWindow(
                    hWnd,
                    (RECT*)null,
                    HRGN.Null,
                    REDRAW_WINDOW_FLAGS.RDW_INVALIDATE | REDRAW_WINDOW_FLAGS.RDW_UPDATENOW);
                return ret;
            }

            case WM_ERASEBKGND:
                return (LRESULT)1;

            case WM_PAINT:
                PaintWindow(hWnd);
                return (LRESULT)0;

            case WM_DESTROY:
                PInvoke.PostQuitMessage(0);
                return (LRESULT)0;
        }

        return PInvoke.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static LRESULT HandleHitTest(HWND hwnd, LPARAM lParam)
    {
        LRESULT ret = PInvoke.DefWindowProc(hwnd, WM_NCHITTEST, 0, lParam);
        if ((nint)ret != HTCLIENT)
            return ret;

        var (x, y) = UnpackLParam(lParam);

        PInvoke.GetWindowRect(hwnd, out RECT winRect);
        var ptTL = new Point(0, 0);
        PInvoke.ClientToScreen(hwnd, ref ptTL);
        PInvoke.GetClientRect(hwnd, out RECT rcClient);
        var ptBR = new Point(rcClient.right, rcClient.bottom);
        PInvoke.ClientToScreen(hwnd, ref ptBR);

        var (cxFrame, cyFrame) = GetResizeFrameThickness(hwnd);
        if (!IsMaximized(hwnd))
        {
            int cornerSpan = cxFrame * 2;
            bool onLeft = x < ptTL.X;
            bool onRight = x >= ptBR.X;
            bool onTop = y >= winRect.top && y < winRect.top + cyFrame;
            bool onBottom = y >= ptBR.Y;
            bool nearL = x < ptTL.X + cxFrame;
            bool nearR = x >= ptBR.X - cxFrame;
            bool nearT = y < winRect.top + cornerSpan;
            bool nearB = y >= ptBR.Y - cxFrame;

            if ((onTop && nearL) || (onLeft && nearT)) return (LRESULT)HTTOPLEFT;
            if ((onTop && nearR) || (onRight && nearT)) return (LRESULT)HTTOPRIGHT;
            if ((onBottom && nearL) || (onLeft && nearB)) return (LRESULT)HTBOTTOMLEFT;
            if ((onBottom && nearR) || (onRight && nearB)) return (LRESULT)HTBOTTOMRIGHT;
            if (onLeft) return (LRESULT)HTLEFT;
            if (onRight) return (LRESULT)HTRIGHT;
            if (onTop) return (LRESULT)HTTOP;
            if (onBottom) return (LRESULT)HTBOTTOM;
        }

        var ptClient = new Point(x, y);
        PInvoke.ScreenToClient(hwnd, ref ptClient);
        var (_, _, _, capH, _, _, _, _) = GetCaptionButtonRects(hwnd);

        switch (HitTestCaptionBtn(hwnd, ptClient.X, ptClient.Y))
        {
            case CaptionBtn.Max:
                return (LRESULT)(IsWindows11 ? HTMAXBUTTON : HTCLIENT);
            case CaptionBtn.Theme:
            case CaptionBtn.Min:
            case CaptionBtn.Close:
                return (LRESULT)HTCLIENT;
        }

        if (ptClient.Y >= 0 && ptClient.Y < capH)
            return (LRESULT)HTCAPTION;

        return (LRESULT)HTCLIENT;
    }

    private static void ShowSystemMenu(HWND hwnd, LPARAM lParam)
    {
        HMENU hMenu = PInvoke.GetSystemMenu(hwnd, false);
        if (hMenu == HMENU.Null)
            return;

        bool zoomed = IsMaximized(hwnd);
        static MENU_ITEM_FLAGS StateIf(bool cond) =>
            MENU_ITEM_FLAGS.MF_BYCOMMAND | (cond ? MENU_ITEM_FLAGS.MF_ENABLED : MENU_ITEM_FLAGS.MF_GRAYED);

        PInvoke.EnableMenuItem(hMenu, SC_RESTORE, StateIf(zoomed));
        PInvoke.EnableMenuItem(hMenu, SC_MOVE, StateIf(!zoomed));
        PInvoke.EnableMenuItem(hMenu, SC_SIZE, StateIf(!zoomed));
        PInvoke.EnableMenuItem(hMenu, SC_MAXIMIZE, StateIf(!zoomed));
        PInvoke.EnableMenuItem(hMenu, SC_MINIMIZE, MENU_ITEM_FLAGS.MF_BYCOMMAND | MENU_ITEM_FLAGS.MF_ENABLED);
        PInvoke.EnableMenuItem(hMenu, SC_CLOSE, MENU_ITEM_FLAGS.MF_BYCOMMAND | MENU_ITEM_FLAGS.MF_ENABLED);

        var (x, y) = UnpackLParam(lParam);
        int cmd = PInvoke.TrackPopupMenu(
            hMenu,
            TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD | TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON,
            x,
            y,
            0,
            hwnd,
            (RECT*)null).Value;
        if (cmd != 0)
            PInvoke.PostMessage(hwnd, WM_SYSCOMMAND, (nuint)cmd, lParam);
    }

    private static void BlitTopBorderPixelRow(HDC hdc, int width, uint premulBgra)
    {
        if (width <= 0)
            return;

        HDC rowDc = PInvoke.CreateCompatibleDC(hdc);
        if (rowDc == HDC.Null)
            return;

        try
        {
            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)sizeof(BITMAPINFOHEADER),
                    biWidth = width,
                    biHeight = -1,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };

            void* bits = null;
            HBITMAP dib = PInvoke.CreateDIBSection(rowDc, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
            if (dib == HBITMAP.Null || bits == null)
            {
                if (dib != HBITMAP.Null)
                    PInvoke.DeleteObject(dib);
                return;
            }

            try
            {
                new Span<uint>(bits, width).Fill(premulBgra);
                HGDIOBJ old = PInvoke.SelectObject(rowDc, dib);
                PInvoke.BitBlt(hdc, 0, 0, width, 1, rowDc, 0, 0, ROP_CODE.SRCCOPY);
                PInvoke.SelectObject(rowDc, old);
            }
            finally
            {
                PInvoke.DeleteObject(dib);
            }
        }
        finally
        {
            PInvoke.DeleteDC(rowDc);
        }
    }

    private static void PaintWindow(HWND hwnd)
    {
        PAINTSTRUCT ps;
        HDC hdc = PInvoke.BeginPaint(hwnd, &ps);
        if (hdc == HDC.Null)
            return;

        try
        {
            var (w, h, topInset, _, themeRect, minRect, maxRect, closeRect) = GetCaptionButtonRects(hwnd);
            if (w <= 0 || h <= 0)
                return;

            HDC memDc = PInvoke.CreateCompatibleDC(hdc);
            HBITMAP memBmp = PInvoke.CreateCompatibleBitmap(hdc, w, h);
            HGDIOBJ oldBmp = PInvoke.SelectObject(memDc, memBmp);

            try
            {
                bool zoomed = IsMaximized(hwnd);
                bool win10TopPatch = !zoomed && !IsWindows11;
                if (win10TopPatch && _isWindowActive)
                {
                    HBRUSH blackBrush = new HBRUSH((nint)PInvoke.GetStockObject(GET_STOCK_OBJECT_FLAGS.BLACK_BRUSH));
                    var topLine = new RECT { left = 0, top = 0, right = w, bottom = 1 };
                    PInvoke.FillRect(memDc, &topLine, blackBrush);
                }

                uint bgColor = _isDarkTheme ? DarkWindowBgColorRef : LightWindowBgColorRef;
                HBRUSH bgBrush = PInvoke.CreateSolidBrush(new COLORREF(bgColor));
                try
                {
                    var body = new RECT { left = 0, top = topInset, right = w, bottom = h };
                    PInvoke.FillRect(memDc, &body, bgBrush);
                }
                finally
                {
                    PInvoke.DeleteObject(bgBrush);
                }

                DrawCaptionButtons(memDc, GetWindowDpi(hwnd), zoomed, themeRect, minRect, maxRect, closeRect);

                if (win10TopPatch && !_isWindowActive)
                {
                    uint topBorderBgra = _isDarkTheme ? Win10DarkInactiveTopBorderBGRA : Win10LightInactiveTopBorderBGRA;
                    BlitTopBorderPixelRow(hdc, w, topBorderBgra);
                    if (h > 1)
                        PInvoke.BitBlt(hdc, 0, 1, w, h - 1, memDc, 0, 1, ROP_CODE.SRCCOPY);
                }
                else
                {
                    PInvoke.BitBlt(hdc, 0, 0, w, h, memDc, 0, 0, ROP_CODE.SRCCOPY);
                }
            }
            finally
            {
                PInvoke.SelectObject(memDc, oldBmp);
                PInvoke.DeleteObject(memBmp);
                PInvoke.DeleteDC(memDc);
            }
        }
        finally
        {
            PInvoke.EndPaint(hwnd, &ps);
        }
    }

    private static void DrawCaptionButtons(HDC hdc, uint dpi, bool zoomed, RECT themeRect, RECT minRect, RECT maxRect, RECT closeRect)
    {
        var lf = new LOGFONTW
        {
            lfHeight = -ScaleDpi(10, dpi),
            lfWeight = 400, // FW_NORMAL
            lfCharSet = FONT_CHARSET.DEFAULT_CHARSET,
            lfOutPrecision = FONT_OUTPUT_PRECISION.OUT_DEFAULT_PRECIS,
            lfClipPrecision = FONT_CLIP_PRECISION.CLIP_DEFAULT_PRECIS,
            lfQuality = FONT_QUALITY.CLEARTYPE_QUALITY,
        };
        string face = IsWindows11 ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        face.AsSpan().CopyTo(lf.lfFaceName.AsSpan());

        HFONT iconFont = PInvoke.CreateFontIndirect(&lf);
        lf.lfHeight = -ScaleDpi(12, dpi);
        HFONT themeFont = PInvoke.CreateFontIndirect(&lf);

        HGDIOBJ oldFont = PInvoke.SelectObject(hdc, themeFont);
        try
        {
            PInvoke.SetBkMode(hdc, BACKGROUND_MODE.TRANSPARENT);

            DrawButton(hdc, CaptionBtn.Theme, themeRect, _isDarkTheme ? "\uE706" : "\uE708");

            PInvoke.SelectObject(hdc, iconFont);
            DrawButton(hdc, CaptionBtn.Min, minRect, "\uE921");
            DrawButton(hdc, CaptionBtn.Max, maxRect, zoomed ? "\uE923" : "\uE922");
            DrawButton(hdc, CaptionBtn.Close, closeRect, "\uE8BB");
        }
        finally
        {
            PInvoke.SelectObject(hdc, oldFont);
            PInvoke.DeleteObject(themeFont);
            PInvoke.DeleteObject(iconFont);
        }

        static void DrawButton(HDC hdc, CaptionBtn b, RECT r, string glyph)
        {
            bool active = (_pressedBtn != CaptionBtn.None && _pressedBtn == b && _hoveredBtn == b) ||
                          (_pressedBtn == CaptionBtn.None && _hoveredBtn == b);
            uint iconCol = _isDarkTheme
                ? (_isWindowActive ? DarkCaptionIconActiveColorRef : DarkCaptionIconDimColorRef)
                : (_isWindowActive ? LightCaptionIconActiveColorRef : LightCaptionIconDimColorRef);

            if (active)
            {
                uint hoverCol = _isDarkTheme ? DarkCaptionHoverColorRef : LightCaptionHoverColorRef;
                if (b == CaptionBtn.Close)
                {
                    hoverCol = CaptionCloseHoverColorRef;
                    iconCol = 0x00FFFFFFu;
                }
                HBRUSH br = PInvoke.CreateSolidBrush(new COLORREF(hoverCol));
                PInvoke.FillRect(hdc, &r, br);
                PInvoke.DeleteObject(br);
            }

            PInvoke.SetTextColor(hdc, new COLORREF(iconCol));
            fixed (char* pGlyph = glyph)
            {
                PInvoke.DrawText(
                    hdc,
                    pGlyph,
                    glyph.Length,
                    &r,
                    DRAW_TEXT_FORMAT.DT_CENTER | DRAW_TEXT_FORMAT.DT_VCENTER | DRAW_TEXT_FORMAT.DT_SINGLELINE);
            }
        }
    }
}
