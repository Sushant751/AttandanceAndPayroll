using System.Windows;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.ViewModels;

namespace AttendancePayroll.Desktop;

/// <summary>
/// Shell window host. Contains no business logic; delegates all state and commands to MainWindowViewModel.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ISessionContext _sessionContext;

    public MainWindow(MainWindowViewModel viewModel, ISessionContext sessionContext)
    {
        InitializeComponent();
        DataContext = viewModel;
        _sessionContext = sessionContext;

        PreviewMouseDown += (_, _) => _sessionContext.TouchActivity();
        PreviewKeyDown += (_, _) => _sessionContext.TouchActivity();
    }
}
