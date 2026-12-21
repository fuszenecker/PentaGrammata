using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Platform.Storage;

namespace PentaGrammata.Presentation;

/// <summary>
/// Opens the PDF guides that the build copies from <c>docs/pdf</c> next to the application.
/// </summary>
public sealed class UserGuideService(IWindowContext windowContext) : IUserGuideService
{
    private const string DirectoryName = "docs";

    public string GetPath(UserGuideLanguage language) => Path.Combine(AppContext.BaseDirectory, DirectoryName, language switch
    {
        UserGuideLanguage.English => "PentaGrammata-User-Guide-en.pdf",
        UserGuideLanguage.Hungarian => "PentaGrammata-Felhasznaloi-Kezikonyv-hu.pdf",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    });

    public async Task<bool> OpenAsync(UserGuideLanguage language)
    {
        var file = new FileInfo(GetPath(language));
        if (!file.Exists || windowContext.MainWindow is not { } owner)
        {
            return false;
        }

        return await owner.Launcher.LaunchFileInfoAsync(file).ConfigureAwait(true);
    }
}
