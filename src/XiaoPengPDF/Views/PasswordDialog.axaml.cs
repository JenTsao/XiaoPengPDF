using Avalonia.Controls;
using Avalonia.Input;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class PasswordDialog : Window
{
    public PasswordDialog()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PasswordDialogViewModel vm)
            {
                vm.RequestClose = Close;
            }
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && DataContext is PasswordDialogViewModel vm)
            {
                vm.ConfirmCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && DataContext is PasswordDialogViewModel vm2)
            {
                vm2.CancelCommand.Execute(null);
                e.Handled = true;
            }
        };
    }
}
