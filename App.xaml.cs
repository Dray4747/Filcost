using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace PrintCostCalculator;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}

internal static class SingleFileBootstrap
{
    [ModuleInitializer]
    internal static void Init()
    {
        Environment.SetEnvironmentVariable(
            "MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY",
            AppContext.BaseDirectory);
    }
}
