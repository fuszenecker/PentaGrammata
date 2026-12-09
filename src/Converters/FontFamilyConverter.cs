using System;
using System.Globalization;

using Avalonia.Data.Converters;
using Avalonia.Media;

using PentaGrammata.Presentation;

namespace PentaGrammata.Converters;

public sealed class FontFamilyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string name && !string.IsNullOrWhiteSpace(name)
            ? BundledFonts.Resolve(name)
            : FontFamily.Default;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("Font family conversion is one-way.");
}
