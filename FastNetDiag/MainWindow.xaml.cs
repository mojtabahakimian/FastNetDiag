using System.Windows;
using FastNetDiag.Services;
using FastNetDiag.ViewModels;

namespace FastNetDiag;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                ThemeService.SyncWindowTitleBar(this, vm.IsDarkTheme);
        };
    }
}
