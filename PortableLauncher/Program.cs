using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;

var assembly = Assembly.GetExecutingAssembly();
var version = assembly.ManifestModule.ModuleVersionId.ToString("N");
var appDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "PrintCostCalculator",
    "Portable");
var markerPath = Path.Combine(appDirectory, "launcher.version");

try
{
    if (!File.Exists(markerPath) || File.ReadAllText(markerPath) != version)
    {
        Directory.CreateDirectory(appDirectory);

        using var stream = assembly.GetManifestResourceStream("AppPayload")
            ?? throw new InvalidOperationException("Payload not found in executable.");
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        // Не удаляем каталог целиком: после обновления он может быть ещё занят старым процессом.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                archive.ExtractToDirectory(appDirectory, overwriteFiles: true);
                break;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(500);
            }
        }

        File.WriteAllText(markerPath, version);
    }

    var exe = Path.Combine(appDirectory, "Filcost.exe");
    var startInfo = new ProcessStartInfo(exe)
    {
        UseShellExecute = false,
        WorkingDirectory = appDirectory,
    };
    if (!string.IsNullOrEmpty(Environment.ProcessPath))
    {
        startInfo.ArgumentList.Add("--launcher");
        startInfo.ArgumentList.Add(Environment.ProcessPath);
    }
    Process.Start(startInfo);
}
catch (Exception ex)
{
    File.WriteAllText(
        Path.Combine(Path.GetTempPath(), "PrintCostCalculator_Portable_error.txt"),
        ex.ToString());
    throw;
}
