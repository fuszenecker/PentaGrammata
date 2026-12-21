using System.Threading.Tasks;

namespace PentaGrammata.Presentation;

public interface IUserGuideService
{
    /// <summary>The full path of the PDF user guide installed with the application.</summary>
    string GetPath(UserGuideLanguage language);

    /// <summary>
    /// Opens the PDF user guide in the default PDF viewer of the system. Returns <c>false</c>
    /// when the file is missing or the system could not open it.
    /// </summary>
    Task<bool> OpenAsync(UserGuideLanguage language);
}
