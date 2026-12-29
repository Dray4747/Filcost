using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace PrintCostCalculator;

public sealed partial class MainWindow : Window
{
    private const uint WM_SETICON = 0x0080;
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x00000010;
    private const int GWL_WNDPROC = -4;
    private const int GWL_STYLE = -16;
    private const int WS_THICKFRAME = 0x00040000;
    private const int WS_MAXIMIZEBOX = 0x00010000;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const int FixedWidth = 860;
    private const int FixedHeight = 900;

    private WindowProc? _windowProc;
    private IntPtr _originalProc;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        PageHost.Content = new MainPage();

        try
        {
            SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
        }
        catch
        {
            // Mica недоступна — используется обычный фон.
        }

        SetWindowIcon();
        FixWindowSize();
    }

    private void FixWindowSize()
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);

            // Убираем растягивание рамкой и кнопку разворачивания на весь экран.
            var style = NativeMethods.GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            style &= ~(long)WS_THICKFRAME & ~(long)WS_MAXIMIZEBOX;
            NativeMethods.SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));

            NativeMethods.SetWindowPos(
                hwnd, IntPtr.Zero, 0, 0, FixedWidth, FixedHeight,
                SWP_NOMOVE | SWP_NOZORDER | 0x0020); // SWP_FRAMECHANGED

            _windowProc = OnWindowMessage;
            _originalProc = NativeMethods.SetWindowLongPtr(
                hwnd, GWL_WNDPROC, Marshal.GetFunctionPointerForDelegate(_windowProc));
        }
        catch
        {
            // Не удалось зафиксировать размер — приложение работает без ограничения.
        }
    }

    private IntPtr OnWindowMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_GETMINMAXINFO && lParam != IntPtr.Zero)
        {
            var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            var fixedSize = new POINT { X = FixedWidth, Y = FixedHeight };
            info.ptMinTrackSize = fixedSize;
            info.ptMaxTrackSize = fixedSize;
            info.ptMaxSize = fixedSize;
            Marshal.StructureToPtr(info, lParam, false);
            return IntPtr.Zero;
        }

        return NativeMethods.CallWindowProc(_originalProc, hWnd, msg, wParam, lParam);
    }

    private void SetWindowIcon()
    {
        try
        {
            var iconPath = System.IO.Path.Combine(System.AppContext.BaseDirectory, "AppIcon.ico");
            var hIcon = NativeMethods.LoadImage(
                IntPtr.Zero, iconPath, IMAGE_ICON, 256, 256, LR_LOADFROMFILE);
            if (hIcon == IntPtr.Zero)
                return;

            var hwnd = WindowNative.GetWindowHandle(this);
            NativeMethods.SendMessage(hwnd, WM_SETICON, new IntPtr(1), hIcon); // ICON_BIG
            NativeMethods.SendMessage(hwnd, WM_SETICON, IntPtr.Zero, hIcon);   // ICON_SMALL
        }
        catch
        {
            // Иконка — необязательный элемент.
        }
    }

    private delegate IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadImage(
            IntPtr hinst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        public static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
            => IntPtr.Size == 8
                ? GetWindowLongPtr64(hWnd, nIndex)
                : GetWindowLong32(hWnd, nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        public static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        public static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
            => IntPtr.Size == 8
                ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
                : SetWindowLong32(hWnd, nIndex, dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr CallWindowProc(
            IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
