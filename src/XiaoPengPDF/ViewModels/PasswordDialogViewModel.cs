using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace XiaoPengPDF.ViewModels;

public partial class PasswordDialogViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _fileName = "";

    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private string _errorMessage = "";

    public bool IsConfirmed { get; private set; }
    public Action? RequestClose { get; set; }

    public PasswordDialogViewModel(string filePath)
    {
        FileName = Path.GetFileName(filePath);
    }

    [RelayCommand]
    private void Confirm()
    {
        if (string.IsNullOrEmpty(Password))
        {
            ErrorMessage = "密码不能为空";
            return;
        }

        IsConfirmed = true;
        RequestClose?.Invoke();
    }

    [RelayCommand]
    private void Cancel()
    {
        IsConfirmed = false;
        RequestClose?.Invoke();
    }
}
