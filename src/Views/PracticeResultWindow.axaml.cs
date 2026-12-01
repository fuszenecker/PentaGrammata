using System;
using Avalonia.Controls;
using PentaGrammata.ViewModels;

namespace PentaGrammata.Views;

public partial class PracticeResultWindow : Window
{
    private PracticeResultWindowViewModel? _viewModel;

    public PracticeResultWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= Close;
        }

        _viewModel = DataContext as PracticeResultWindowViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += Close;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= Close;
        }
    }
}
