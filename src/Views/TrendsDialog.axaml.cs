using Avalonia.Controls;
using Avalonia.Input;

namespace PentaGrammata.Views;

public partial class TrendsDialog : Window
{
    public TrendsDialog()
    {
        InitializeComponent();
    }

    // On the window rather than the chart, so the keys work wherever the focus is.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (!e.Handled && Chart.HandleKey(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
        }
    }
}
