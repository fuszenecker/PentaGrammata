using System;
using System.Collections.Generic;
using System.Linq;

using Avalonia.Media;

namespace PentaGrammata.Presentation;

/// <summary>
/// Fonts shipped inside the application (<c>Assets/Fonts</c>), so they are available on every platform
/// whether or not the system has them installed.
/// </summary>
public static class BundledFonts
{
    /// <summary>DM Mono (SIL Open Font License 1.1), the default font of the received text.</summary>
    public const string DmMono = "DM Mono";

    private static readonly FontFamily DmMonoFamily = new("avares://PentaGrammata/Assets/Fonts#DM Mono");

    /// <summary>The names of the bundled fonts.</summary>
    public static IReadOnlyList<string> Names { get; } = [DmMono];

    /// <summary>
    /// The font family for a font name: a bundled font comes from the application's assets, any other
    /// name from the system.
    /// </summary>
    public static FontFamily Resolve(string name) =>
        string.Equals(name.Trim(), DmMono, StringComparison.OrdinalIgnoreCase) ? DmMonoFamily : new FontFamily(name);

    /// <summary>The system fonts with the bundled ones added, sorted, each name once.</summary>
    public static IReadOnlyList<string> WithSystemFonts(IEnumerable<string> systemFonts) =>
        systemFonts.Concat(Names)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}
