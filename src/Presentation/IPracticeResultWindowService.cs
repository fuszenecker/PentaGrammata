using System.Threading.Tasks;
using PentaGrammata.Models;

namespace PentaGrammata.Presentation;

public interface IPracticeResultWindowService
{
    /// <summary>Shows the checked result in a modal window until the user closes it.</summary>
    Task ShowPracticeResultAsync(PracticeResult result);
}
