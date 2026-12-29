using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using PrintCostCalculator.Models;
using Windows.ApplicationModel.DataTransfer;

namespace PrintCostCalculator;

public sealed partial class MainPage : Page
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly string AppVersion = ReadAppVersion();

    private const string GitHubRepository = "dray4747/filcost";

    private static readonly string SettingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PrintCostCalculator",
        "settings.json");

    private readonly ObservableCollection<PlasticMaterial> _materials;
    private PlasticMaterial? _selectedMaterial;
    private PlasticMaterial? _editingMaterial;
    private bool _deleteRequested;
    private bool _settingsLoaded;
    private bool _suppressMaterialSave;

    public MainPage()
    {
        InitializeComponent();
        ShowAppVersion();

        _materials = new ObservableCollection<PlasticMaterial>(CreateDefaultMaterials());
        MaterialsList.ItemsSource = _materials;

        LoadSettings();
        _settingsLoaded = true;
        _materials.CollectionChanged += Materials_CollectionChanged;
        UpdateEmptyState();
        Recalculate();
    }

    private static IEnumerable<PlasticMaterial> CreateDefaultMaterials()
    {
        yield return new PlasticMaterial("PLA", 1200m);
        yield return new PlasticMaterial("PETG", 1400m);
        yield return new PlasticMaterial("ABS", 1300m);
        yield return new PlasticMaterial("ASA", 1500m);
        yield return new PlasticMaterial("TPU", 2200m);
        yield return new PlasticMaterial("PA", 2500m);
    }

    private void UpdateEmptyState()
    {
        EmptyMaterialsText.Visibility = _materials.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void Materials_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_settingsLoaded && !_suppressMaterialSave)
            SaveSettings();
    }

    private PlasticMaterial? _pressedMaterial;
    private PlasticMaterial? _draggingMaterial;
    private Windows.Foundation.Point _pressPoint;
    private bool _dragStarted;
    private PlasticMaterial? _dropTarget;
    private bool _dropAbove;

    private void MaterialButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;

        button.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler(MaterialButton_PointerPressed), handledEventsToo: true);
        button.AddHandler(UIElement.PointerMovedEvent,
            new PointerEventHandler(MaterialButton_PointerMoved), handledEventsToo: true);
        button.AddHandler(UIElement.PointerReleasedEvent,
            new PointerEventHandler(MaterialButton_PointerReleased), handledEventsToo: true);
    }

    private void MaterialButton_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button &&
            button.DataContext is PlasticMaterial material &&
            e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
        {
            _pressedMaterial = material;
            _pressPoint = e.GetCurrentPoint(button).Position;
            _dragStarted = false;
        }
    }

    private async void MaterialButton_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_pressedMaterial is null || _dragStarted || sender is not Button button)
            return;

        var point = e.GetCurrentPoint(button);
        if (Math.Abs(point.Position.X - _pressPoint.X) < 6 &&
            Math.Abs(point.Position.Y - _pressPoint.Y) < 6)
            return;

        _dragStarted = true;
        _draggingMaterial = _pressedMaterial;
        System.IO.File.AppendAllText(
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pcc_drag_log.txt"),
            "MOVED " + _pressedMaterial.Name + "\n");
        await button.StartDragAsync(point);
    }

    private void MaterialButton_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _pressedMaterial = null;
        _dragStarted = false;
        ClearDropHints();
    }

    private void ClearDropHints()
    {
        _dropTarget = null;
        foreach (var material in _materials)
        {
            material.IsDropTarget = false;
            material.ShowDropAbove = false;
            material.ShowDropBelow = false;
        }
    }

    private void MaterialButton_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is Button button && button.DataContext is PlasticMaterial material)
        {
            _draggingMaterial = material;
            args.Data.SetData("Text", material.Name);
        }
    }

    private void MaterialButton_DragOver(object sender, DragEventArgs args)
    {
        if (_draggingMaterial is null)
            return;

        args.AcceptedOperation = DataPackageOperation.Move;
        args.Handled = true;

        if (sender is not Button target ||
            target.DataContext is not PlasticMaterial targetMaterial ||
            ReferenceEquals(targetMaterial, _draggingMaterial))
        {
            ClearDropHints();
            return;
        }

        var position = args.GetPosition(target);
        _dropAbove = position.Y < target.ActualHeight / 2;
        _dropTarget = targetMaterial;

        foreach (var material in _materials)
        {
            material.IsDropTarget = ReferenceEquals(material, targetMaterial);
            material.ShowDropAbove = ReferenceEquals(material, targetMaterial) && _dropAbove;
            material.ShowDropBelow = ReferenceEquals(material, targetMaterial) && !_dropAbove;
        }
    }

    private void MaterialButton_Drop(object sender, DragEventArgs args)
    {
        var source = _draggingMaterial;
        var targetMaterial = _dropTarget;
        var insertAbove = _dropAbove;

        ClearDropHints();
        _draggingMaterial = null;
        _pressedMaterial = null;
        _dragStarted = false;

        if (source is null || targetMaterial is null ||
            ReferenceEquals(source, targetMaterial) ||
            !_materials.Contains(targetMaterial))
            return;

        _materials.Remove(source);
        var index = _materials.IndexOf(targetMaterial);
        if (!insertAbove)
            index++;

        _materials.Insert(index, source);
        args.Handled = true;
    }

    private void RestoreDefaults_Click(object sender, RoutedEventArgs e)
    {
        _suppressMaterialSave = true;
        try
        {
            _materials.Clear();
            foreach (var material in CreateDefaultMaterials())
                _materials.Add(material);
        }
        finally
        {
            _suppressMaterialSave = false;
        }

        SelectMaterial(_materials.FirstOrDefault());
        UpdateEmptyState();
        SaveSettings();
        Recalculate();
    }

    private void SelectMaterial(PlasticMaterial? material)
    {
        foreach (var item in _materials)
            item.IsSelected = ReferenceEquals(item, material);

        _selectedMaterial = material;
        SelectedMaterialText.Text = material?.Name ?? string.Empty;
        SelectedPriceText.Text = material is null
            ? string.Empty
            : FormatMoney(material.PricePerKg);
    }

    private void MaterialButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is PlasticMaterial material)
        {
            SelectMaterial(material);
            Recalculate();
        }
    }

    private async void AddMaterial_Click(object sender, RoutedEventArgs e)
        => await ShowMaterialDialog(null);

    private async void EditPrice_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is PlasticMaterial material)
            await ShowMaterialDialog(material);
    }

    private async Task ShowMaterialDialog(PlasticMaterial? material)
    {
        _editingMaterial = material;
        _deleteRequested = false;

        EditMaterialDialog.Title = material is null ? "Новый филамент" : "Изменить филамент";
        EditMaterialDialogSubtitle.Text = material is null
            ? "Название и цена за 1 кг"
            : $"{material.Name} — название и цена за 1 кг";
        EditMaterialNameBox.Text = material?.Name ?? string.Empty;
        EditMaterialPriceBox.Value = material is not null ? (double)material.PricePerKg : 1000;
        EditMaterialDeleteButton.Visibility = material is null
            ? Visibility.Collapsed
            : Visibility.Visible;
        EditMaterialErrorText.Visibility = Visibility.Collapsed;
        EditMaterialDialog.XamlRoot = Content.XamlRoot;

        var result = await EditMaterialDialog.ShowAsync();

        if (_deleteRequested && material is not null)
        {
            DeleteMaterial(material);
            return;
        }

        if (result != ContentDialogResult.Primary)
            return;

        var name = EditMaterialNameBox.Text.Trim();
        var price = Math.Max(0m, ToDecimal(EditMaterialPriceBox.Value));

        if (material is null)
        {
            var created = new PlasticMaterial(name, price);
            _materials.Add(created);
            SelectMaterial(created);
        }
        else
        {
            material.Name = name;
            material.PricePerKg = price;
            if (ReferenceEquals(material, _selectedMaterial))
                SelectMaterial(material);
        }

        UpdateEmptyState();
        SaveSettings();
        Recalculate();
    }

    private void EditMaterialDialog_PrimaryButtonClick(
        ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var name = EditMaterialNameBox.Text.Trim();
        var price = EditMaterialPriceBox.Value;

        string? error = null;
        if (string.IsNullOrWhiteSpace(name))
            error = "Введите название филамента.";
        else if (_materials.Any(m => !ReferenceEquals(m, _editingMaterial) &&
                 string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
            error = "Филамент с таким названием уже есть.";
        else if (double.IsNaN(price) || double.IsInfinity(price) || price < 0)
            error = "Укажите корректную цену в ₽/кг.";

        if (error is not null)
        {
            EditMaterialErrorText.Text = error;
            EditMaterialErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }

    private void DeleteMaterial_Click(object sender, RoutedEventArgs e)
    {
        _deleteRequested = true;
        EditMaterialDialog.Hide();
    }

    private void DeleteMaterial(PlasticMaterial material)
    {
        var index = _materials.IndexOf(material);
        _materials.Remove(material);

        if (ReferenceEquals(material, _selectedMaterial))
        {
            var next = _materials.Count == 0
                ? null
                : _materials[Math.Min(Math.Max(0, index), _materials.Count - 1)];
            SelectMaterial(next);
        }

        UpdateEmptyState();
        SaveSettings();
        Recalculate();
    }

    private string? _downloadedUpdatePath;
    private string? _downloadedTag;
    private string? _availableTag;
    private string? _availableDownloadUrl;

    private void ShowAppVersion()
    {
        AppVersionText.Text = $"Версия {AppVersion}";
        AppVersionText.Visibility = Visibility.Visible;
        UpdateStatusText.Visibility = Visibility.Collapsed;
        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        InstallUpdateButton.Visibility = Visibility.Collapsed;
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(GitHubRepository))
        {
            ShowUpdateStatus("Репозиторий пока не задан");
            return;
        }

        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        InstallUpdateButton.Visibility = Visibility.Collapsed;
        _downloadedUpdatePath = null;
        _availableTag = null;
        _availableDownloadUrl = null;

        try
        {
            ShowUpdateStatus("Проверка обновлений...");

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Filcost-Updater/1.0");
            // /releases/latest игнорирует pre-release, поэтому берём первый из списка релизов.
            var json = await client.GetStringAsync(
                $"https://api.github.com/repos/{GitHubRepository}/releases");

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array ||
                doc.RootElement.GetArrayLength() == 0)
            {
                ShowUpdateStatus("Релиз ещё не опубликован");
                return;
            }

            var release = doc.RootElement[0];
            var tag = release.GetProperty("tag_name").GetString()?.TrimStart('v');
            if (string.IsNullOrWhiteSpace(tag))
            {
                ShowUpdateStatus("Не удалось определить версию");
                return;
            }

            string? downloadUrl = null;
            if (release.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString();
                    if (name is not null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            var isNewer = AppVersion == "Beta" ||
                (Version.TryParse(tag, out var latest) &&
                 Version.TryParse(AppVersion, out var current) &&
                 latest > current);

            if (!isNewer)
            {
                ShowUpdateStatus("Актуальная версия");
                return;
            }

            if (downloadUrl is null)
            {
                ShowUpdateStatus($"Доступна новая версия {tag}, но в релизе нет exe-файла");
                return;
            }

            ShowUpdateStatus($"Доступна новая версия {tag}");

            // Файл назван по версии: один и тот же релиз не скачивается повторно,
            // в том числе после перезапуска приложения.
            var newExe = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"Filcost_update_{tag}.exe");

            if (System.IO.File.Exists(newExe))
            {
                _downloadedUpdatePath = newExe;
                _downloadedTag = tag;
                _availableTag = tag;
                ShowReadyToInstall(tag);
                return;
            }

            _availableDownloadUrl = downloadUrl;
            _availableTag = tag;
            DownloadUpdateButton.Visibility = Visibility.Visible;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            ShowUpdateStatus("Релиз ещё не опубликован");
        }
        catch
        {
            ShowUpdateStatus("Не удалось связаться с GitHub");
        }
    }

    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_availableDownloadUrl is null || _availableTag is null)
            return;

        var tag = _availableTag;
        var newExe = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"Filcost_update_{tag}.exe");

        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        ShowUpdateStatus($"Скачивание версии {tag}...");

        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Filcost-Updater/1.0");
            var bytes = await client.GetByteArrayAsync(_availableDownloadUrl);
            await System.IO.File.WriteAllBytesAsync(newExe, bytes);

            foreach (var old in System.IO.Directory.EnumerateFiles(
                System.IO.Path.GetTempPath(), "Filcost_update_*.exe"))
            {
                if (!string.Equals(old, newExe, StringComparison.OrdinalIgnoreCase))
                {
                    try { System.IO.File.Delete(old); } catch { }
                }
            }

            _downloadedUpdatePath = newExe;
            _downloadedTag = tag;
            ShowReadyToInstall(tag);
        }
        catch
        {
            ShowUpdateStatus("Не удалось скачать обновление");
            DownloadUpdateButton.Visibility = Visibility.Visible;
        }
    }

    private void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_downloadedUpdatePath is null || !System.IO.File.Exists(_downloadedUpdatePath))
        {
            ShowUpdateStatus("Сначала проверьте обновления");
            return;
        }

        InstallUpdateButton.Visibility = Visibility.Collapsed;

        try
        {
            var currentExe = Environment.ProcessPath
                ?? throw new InvalidOperationException("Не удалось определить путь к exe.");
            var outerExe = GetLauncherArgument();
            var pid = Environment.ProcessId;
            var scriptPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"Filcost_updater_{Guid.NewGuid():N}.ps1");
            var logPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "Filcost_updater.log");

            var script = $@"
param($Target, $New, $Outer, $WaitPid, $Log)
$ErrorActionPreference = 'Stop'
try {{
    ""Start: Target=$Target Outer=$Outer WaitPid=$WaitPid"" | Out-File -LiteralPath $Log -Encoding utf8
    for ($i = 0; $i -lt 60; $i++) {{
        $busy = Get-Process -Name 'Filcost' -ErrorAction SilentlyContinue | Where-Object {{ $_.Path -eq $Target }}
        if (-not (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue) -and -not $busy) {{ break }}
        Start-Sleep -Milliseconds 500
    }}
    Copy-Item -LiteralPath $New -Destination $Target -Force
    $launch = $Target
    if ($Outer -and $Outer -ne $Target -and (Test-Path -LiteralPath $Outer)) {{
        Copy-Item -LiteralPath $New -Destination $Outer -Force
        $launch = $Outer
    }}
    Remove-Item -LiteralPath $New -Force -ErrorAction SilentlyContinue
    ""Launch: $launch"" | Out-File -LiteralPath $Log -Append -Encoding utf8
    Start-Process -FilePath $launch
}} catch {{
    $_.Exception.ToString() | Out-File -LiteralPath $Log -Append -Encoding utf8
}}
Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
";
            System.IO.File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(true));

            var outerArg = string.IsNullOrEmpty(outerExe) ? "" : $" -Outer \"{outerExe}\"";
            var args = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" " +
                       $"-Target \"{currentExe}\" -New \"{_downloadedUpdatePath}\"" +
                       $"{outerArg} -WaitPid {pid} -Log \"{logPath}\"";

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe")
            {
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
            });

            Application.Current.Exit();
        }
        catch
        {
            ShowUpdateStatus("Не удалось установить обновление");
            if (_availableTag is not null)
            {
                InstallUpdateButton.Content = $"Готово к установке {_availableTag}";
                InstallUpdateButton.Visibility = Visibility.Visible;
            }
        }
    }

    private static string? GetLauncherArgument()
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--launcher")
                return args[i + 1];
        }
        return null;
    }

    private void ShowReadyToInstall(string tag)
    {
        AppVersionText.Visibility = Visibility.Collapsed;
        UpdateStatusText.Visibility = Visibility.Collapsed;
        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        InstallUpdateButton.Content = $"Готово к установке {tag}";
        InstallUpdateButton.Visibility = Visibility.Visible;
    }

    private void ShowUpdateStatus(string text)
    {
        AppVersionText.Visibility = Visibility.Collapsed;
        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        InstallUpdateButton.Visibility = Visibility.Collapsed;
        UpdateStatusText.Text = text;
        UpdateStatusText.Visibility = Visibility.Visible;
    }

    private async void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        SettingsMarkupNumberBox.Value = MarkupInput.Value;
        SettingsUnexpectedNumberBox.Value = UnexpectedInput.Value;
        SettingsDialog.XamlRoot = Content.XamlRoot;

        await SettingsDialog.ShowAsync();
    }

    private void SettingsDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        MarkupInput.Value = SettingsMarkupNumberBox.Value;
        UnexpectedInput.Value = SettingsUnexpectedNumberBox.Value;
        SaveSettings();
        Recalculate();
    }

    private void Input_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_settingsLoaded)
            return;

        if (ReferenceEquals(sender, MarkupInput) || ReferenceEquals(sender, UnexpectedInput))
            SaveSettings();

        Recalculate();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        MassInput.Value = 100;
        CopiesInput.Value = 1;
        MarkupInput.Value = 20;
        UnexpectedInput.Value = 5;
        SelectMaterial(_materials.FirstOrDefault());
        Recalculate();
    }

    private void LoadSettings()
    {
        try
        {
            if (!System.IO.File.Exists(SettingsPath))
            {
                SelectMaterial(_materials.FirstOrDefault());
                return;
            }

            var json = System.IO.File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json);
            if (settings is null)
            {
                SelectMaterial(_materials.FirstOrDefault());
                return;
            }

            MarkupInput.Value = Clamp(settings.Markup, 0, 1000, 20);
            UnexpectedInput.Value = Clamp(settings.Unexpected, 0, 1000, 5);

            if (settings.Materials is not null)
            {
                _materials.Clear();
                foreach (var entry in settings.Materials)
                {
                    var name = entry.Name?.Trim();
                    if (string.IsNullOrEmpty(name))
                        continue;
                    if (_materials.Any(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    _materials.Add(new PlasticMaterial(name, Math.Max(0m, entry.Price)));
                }
            }
            else if (settings.Prices is not null)
            {
                // Совместимость со старым форматом настроек.
                foreach (var material in _materials)
                {
                    if (settings.Prices.TryGetValue(material.Name, out var price) && price >= 0)
                        material.PricePerKg = price;
                }
            }

            var selected = !string.IsNullOrEmpty(settings.Selected)
                ? _materials.FirstOrDefault(m => string.Equals(m.Name, settings.Selected, StringComparison.OrdinalIgnoreCase))
                : null;
            SelectMaterial(selected ?? _materials.FirstOrDefault());
        }
        catch
        {
            // Некорректный файл настроек — используются значения по умолчанию.
            SelectMaterial(_materials.FirstOrDefault());
        }
    }

    private void SaveSettings()
    {
        try
        {
            var directory = System.IO.Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory))
                System.IO.Directory.CreateDirectory(directory);

            var settings = new AppSettings
            {
                Markup = MarkupInput.Value,
                Unexpected = UnexpectedInput.Value,
                Selected = _selectedMaterial?.Name,
                Materials = _materials
                    .Select(m => new MaterialSettings { Name = m.Name, Price = m.PricePerKg })
                    .ToList(),
            };

            System.IO.File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
        }
        catch
        {
            // Настройки не критичны — приложение продолжает работать.
        }
    }

    private void Recalculate()
    {
        if (_selectedMaterial is null)
        {
            MaterialCostText.Text = FormatMoney(0m);
            MarkupLabelText.Text = $"Наценка ({ToDecimal(MarkupInput.Value).ToString("N0", Ru)}%)";
            MarkupAmountText.Text = "+" + FormatMoney(0m);
            UnexpectedLabelText.Text = $"Непредвиденные расходы ({ToDecimal(UnexpectedInput.Value).ToString("N0", Ru)}%)";
            UnexpectedAmountText.Text = "+" + FormatMoney(0m);
            TotalText.Text = FormatMoney(0m);
            return;
        }

        decimal mass = ToDecimal(MassInput.Value);
        decimal copies = ToDecimal(CopiesInput.Value);
        decimal markupPercent = ToDecimal(MarkupInput.Value);
        decimal unexpectedPercent = ToDecimal(UnexpectedInput.Value);

        decimal materialCost = mass / 1000m * _selectedMaterial.PricePerKg * copies;
        decimal markupAmount = materialCost * markupPercent / 100m;
        decimal unexpectedAmount = (materialCost + markupAmount) * unexpectedPercent / 100m;
        decimal total = materialCost + markupAmount + unexpectedAmount;

        MaterialCostText.Text = FormatMoney(materialCost);
        MarkupLabelText.Text = $"Наценка ({markupPercent.ToString("N0", Ru)}%)";
        MarkupAmountText.Text = $"+{FormatMoney(markupAmount)}";
        UnexpectedLabelText.Text = $"Непредвиденные расходы ({unexpectedPercent.ToString("N0", Ru)}%)";
        UnexpectedAmountText.Text = $"+{FormatMoney(unexpectedAmount)}";
        TotalText.Text = FormatMoney(total);
    }

    private static string ReadAppVersion()
        => typeof(MainPage).Assembly
            .GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "AppVersion")?.Value ?? "Beta";

    private static decimal ToDecimal(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0m : (decimal)value;

    private static double Clamp(double value, double min, double max, double fallback)
        => double.IsNaN(value) || double.IsInfinity(value) ? fallback : Math.Clamp(value, min, max);

    private static string FormatMoney(decimal value)
        => $"{value.ToString("N2", Ru)} ₽";

    private sealed class AppSettings
    {
        public double Markup { get; set; } = 20;

        public double Unexpected { get; set; } = 5;

        public string? Selected { get; set; }

        public List<MaterialSettings>? Materials { get; set; }

        public Dictionary<string, decimal>? Prices { get; set; }
    }

    private sealed class MaterialSettings
    {
        public string Name { get; set; } = string.Empty;

        public decimal Price { get; set; }
    }
}
