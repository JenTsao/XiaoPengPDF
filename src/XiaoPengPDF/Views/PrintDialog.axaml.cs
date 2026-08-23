using Avalonia.Controls;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class PrintDialog : Window
{
    public PrintDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PrintDialogViewModel vm)
            {
                vm.RequestClose = Close;
            }
        };
    }
}
