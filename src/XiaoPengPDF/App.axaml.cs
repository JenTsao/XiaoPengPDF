using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using XiaoPengPDF.Views;
using XiaoPengPDF.ViewModels;
using XiaoPengPDF.Infrastructure.Logging;
using XiaoPengPDF.Infrastructure.Configuration;
using XiaoPengPDF.Pdfium;

namespace XiaoPengPDF;

public partial class App : Application
{
    public static bool IsDarkMode { get; private set; } = false;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        LoggingService.Initialize();
        LoggingService.Info("XiaoPengPDF starting...");

        try
        {
            PdfiumNativeLoader.Initialize();
            LoggingService.Info("PDFium native library initialized");

            var settings = AppSettings.Load();
            ApplyTheme(settings.Theme == "Dark");

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var mainWindow = new MainWindow
                {
                    DataContext = new MainWindowViewModel()
                };
                if (mainWindow.DataContext is MainWindowViewModel vm)
                {
                    vm.SetWindow(mainWindow);
                }
                desktop.MainWindow = mainWindow;
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error("Error during initialization", ex);
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static void ApplyTheme(bool isDark)
    {
        IsDarkMode = isDark;
        if (Current != null)
        {
            Current.RequestedThemeVariant = isDark
                ? Avalonia.Styling.ThemeVariant.Dark
                : Avalonia.Styling.ThemeVariant.Light;
        }
    }

    /// <summary>
    /// 切换主题。持久化由调用方通过统一的 SettingsService 实例完成，
    /// 避免"另起一个 AppSettings 实例保存后被旧实例覆盖"的竞态。
    /// </summary>
    public static void ToggleTheme()
    {
        ApplyTheme(!IsDarkMode);
    }
}
