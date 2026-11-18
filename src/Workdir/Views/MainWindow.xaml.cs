using System.Windows;
using Workdir.ViewModels;

namespace Workdir.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closing += (_, e) =>
        {
            if (viewModel.Organization?.IsBusy == true || viewModel.Organization?.CanLeaveProductivity() == false) e.Cancel = true;
            else viewModel.Organization?.CancelSearchCommand.Execute(null);
        };
    }
}
