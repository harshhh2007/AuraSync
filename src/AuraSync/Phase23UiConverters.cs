using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AuraSync
{
    // One-way preview-only converters. No changes to the real overlay settings.
    public sealed class Phase23ThicknessConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => new Thickness(value is double d && double.IsFinite(d) ? Math.Clamp(d * .6, 1, 9) : 1);
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
    public sealed class Phase23RadiusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => new CornerRadius(value is double d && double.IsFinite(d) ? Math.Clamp(d * .42, 0, 21) : 0);
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
    public sealed class Phase23OpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double scale = 1;
            if (parameter is string raw && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed))
                scale = Math.Clamp(parsed, 0, 1);
            return value is double d && double.IsFinite(d) ? Math.Clamp(d / 100, 0, 1) * scale : scale;
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
