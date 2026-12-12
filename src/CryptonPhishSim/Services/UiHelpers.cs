using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Crypton.PhishSim.App.Services;

public sealed class InverseBoolToVisConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value is not true;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => value is not true;
}

public sealed class NullToVisConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object? value, Type t, object p, CultureInfo c) => (value == null) ^ Invert ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Seçili indeks, parametredeki indekse eşitse Visible; değilse Collapsed (ayarlar alt menüleri için).</summary>
public sealed class IndexEqualsConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is int i && int.TryParse(p?.ToString(), out var target) && i == target ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value?.ToString() == p?.ToString();
    public object ConvertBack(object value, Type t, object p, CultureInfo c) =>
        value is true ? Enum.Parse(t, p.ToString()!) : Binding.DoNothing;
}

/// <summary>Yüzde değerini 0-100 bar genişliğine (grid * oranı) çeviren yardımcı — huni çubukları için.</summary>
public sealed class PercentToWidthConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        var pct = value is double d ? d : 0;
        return new GridLength(Math.Max(0, Math.Min(100, pct)), GridUnitType.Star);
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class PercentToRemainderConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        var pct = value is double d ? d : 0;
        return new GridLength(Math.Max(0, 100 - Math.Max(0, Math.Min(100, pct))), GridUnitType.Star);
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
