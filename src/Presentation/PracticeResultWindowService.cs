using System.Threading.Tasks;
using PentaGrammata.Interfaces;
using PentaGrammata.Models;
using PentaGrammata.Views;

namespace PentaGrammata.Presentation;

public sealed class PracticeResultWindowService : IPracticeResultWindowService
{
    private readonly IWindowContext _windowContext;
    private readonly IDialogViewModelFactory _viewModelFactory;
    private readonly IWindowSizeService _windowSizeService;

    public PracticeResultWindowService(
        IWindowContext windowContext,
        IDialogViewModelFactory viewModelFactory,
        IWindowSizeService windowSizeService)
    {
        _windowContext = windowContext;
        _viewModelFactory = viewModelFactory;
        _windowSizeService = windowSizeService;
    }

    public async Task ShowPracticeResultAsync(PracticeResult result)
    {
        var owner = _windowContext.MainWindow;
        if (owner is null)
        {
            return;
        }

        var resultWindow = new PracticeResultWindow
        {
            DataContext = _viewModelFactory.CreatePracticeResult(result)
        };

        _windowSizeService.Track(resultWindow);
        await resultWindow.ShowDialog(owner);
    }
}
