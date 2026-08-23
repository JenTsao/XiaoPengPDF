using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using XiaoPengPDF.Infrastructure.Logging;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);

        KeyDown += OnKeyDown;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

        switch (e.Key)
        {
            case (Key.D1 or Key.NumPad1) when ctrl && alt:
                vm.SetSinglePageModeCommand.Execute(null);
                e.Handled = true;
                break;
            case (Key.D2 or Key.NumPad2) when ctrl && alt:
                vm.SetContinuousModeCommand.Execute(null);
                e.Handled = true;
                break;
            case (Key.D3 or Key.NumPad3) when ctrl && alt:
                vm.SetTwoPageModeCommand.Execute(null);
                e.Handled = true;
                break;
            case (Key.D4 or Key.NumPad4) when ctrl && alt:
                vm.SetTwoPageContinuousModeCommand.Execute(null);
                e.Handled = true;
                break;
            case (Key.D5 or Key.NumPad5) when ctrl && alt:
                vm.SetBookModeCommand.Execute(null);
                e.Handled = true;
                break;
            case (Key.D6 or Key.NumPad6) when ctrl && alt:
                vm.SetHorizontalContinuousModeCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.R when ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                vm.RotateCounterClockwiseCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.R when ctrl:
                vm.RotateClockwiseCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.O when ctrl:
                vm.OpenCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.P when ctrl:
                vm.PrintCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.C when ctrl:
                vm.CopyCurrentPageTextCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.F when ctrl:
                vm.ToggleSearchCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.G when ctrl:
                vm.ShowGoToPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.D0 when ctrl:
            case Key.NumPad0 when ctrl:
                vm.FitPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.D1 when ctrl:
            case Key.NumPad1 when ctrl:
                vm.FitWidthCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemPlus:
            case Key.Add:
                vm.ZoomInCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.OemMinus:
            case Key.Subtract:
                vm.ZoomOutCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                if (WindowState == WindowState.FullScreen)
                {
                    WindowState = WindowState.Normal;
                }
                else
                {
                    vm.CloseSearchCommand.Execute(null);
                }
                e.Handled = true;
                break;
            case Key.PageUp:
            case Key.Left:
                vm.PreviousPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.PageDown:
            case Key.Right:
                vm.NextPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Home:
                vm.GoToFirstPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.End:
                vm.GoToLastPageCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.F11:
                vm.FullScreenCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void PageNumberBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainWindowViewModel vm)
        {
            vm.CommitPageInputCommand.Execute(null);
            if (sender is TextBox box)
            {
                box.SelectAll();
            }
            e.Handled = true;
        }
    }

    private void SearchBox_OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainWindowViewModel vm)
        {
            vm.SearchCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static bool IsPdfFile(IStorageItem? file) =>
        file?.Path.LocalPath is { } path &&
        path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        UpdateDragEffects(e);
    }

    /// <summary>必须处理 DragOver 才能在 Windows 上启用放置（原实现缺失导致拖放不可用）。</summary>
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        UpdateDragEffects(e);
    }

    private void UpdateDragEffects(DragEventArgs e)
    {
        if (e.Data.Contains(DataFormats.Files))
        {
            var files = e.Data.GetFiles();
            e.DragEffects = files != null && files.Any(IsPdfFile)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;

        if (DataContext is MainWindowViewModel vm && e.Data.Contains(DataFormats.Files))
        {
            var pdfFile = e.Data.GetFiles()?.FirstOrDefault(IsPdfFile);
            if (pdfFile != null)
            {
                LoggingService.Info($"Opening dropped file: {pdfFile.Path.LocalPath}");
                vm.OpenFile(pdfFile.Path.LocalPath);
            }
        }
    }
}
