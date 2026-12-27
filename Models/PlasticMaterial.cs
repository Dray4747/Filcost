using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace PrintCostCalculator.Models;

public sealed class PlasticMaterial : INotifyPropertyChanged
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private string _name;
    private decimal _pricePerKg;
    private bool _isSelected;
    private bool _isDropTarget;
    private bool _showDropAbove;
    private bool _showDropBelow;

    public PlasticMaterial(string name, decimal pricePerKg)
    {
        _name = name;
        _pricePerKg = pricePerKg;
    }

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;

            _name = value;
            OnPropertyChanged();
        }
    }

    public decimal PricePerKg
    {
        get => _pricePerKg;
        set
        {
            if (_pricePerKg == value)
                return;

            _pricePerKg = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PriceFormatted));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public bool IsDropTarget
    {
        get => _isDropTarget;
        set
        {
            if (_isDropTarget == value)
                return;

            _isDropTarget = value;
            OnPropertyChanged();
        }
    }

    public bool ShowDropAbove
    {
        get => _showDropAbove;
        set
        {
            if (_showDropAbove == value)
                return;

            _showDropAbove = value;
            OnPropertyChanged();
        }
    }

    public bool ShowDropBelow
    {
        get => _showDropBelow;
        set
        {
            if (_showDropBelow == value)
                return;

            _showDropBelow = value;
            OnPropertyChanged();
        }
    }

    public string PriceFormatted => $"{_pricePerKg.ToString("N0", Ru)} ₽/кг";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
