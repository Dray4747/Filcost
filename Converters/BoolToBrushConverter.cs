using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace PrintCostCalculator.Converters;

public sealed class BoolToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is bool selected && selected)
        {
            var resourceKey = parameter as string == "Border"
                ? "AccentFillColorDefaultBrush"
                : "AccentFillColorSecondaryBrush";

            if (Application.Current.Resources.TryGetValue(resourceKey, out var brush) && brush is Brush result)
                return result;

            return new SolidColorBrush(Color.FromArgb(255, 0, 120, 212));
        }

        return new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
