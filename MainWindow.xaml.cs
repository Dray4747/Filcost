using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace PrintCostCalculator;

public sealed class MainWindow : Window
{
    private const uint WM_SETICON = 0x0080;
    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x00000010;

    public MainWindow()
    {
        Title = "Filcost";
        Content = new MainPage();

        try
        {
            SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
        }
        catch
        {
            // Mica недоступна — используется обычный фон.
        }

        SetWindowIcon();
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

    private static class NativeMethods
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadImage(
            IntPtr hinst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
