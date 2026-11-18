using System.Windows.Controls;
using System.Windows.Input;
using System.Windows;
using Workdir.ViewModels;

namespace Workdir.Views;

public partial class OrganizationView : UserControl
{
    public OrganizationView() => InitializeComponent();
    private void UseSearchContext(object sender, RoutedEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm) vm.SearchDirectory = vm.SelectedTemplate?.Destination ?? "";
    }
    private void CommandHelp(object sender, RoutedEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm) { vm.CommandText = "ajuda"; vm.ExecuteInternalCommand.Execute(null); }
    }
    private void OpenSearchDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm && IsItemClick(sender, e)) vm.OpenSearchCommand.Execute(null);
    }
    private void OpenJournalDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm && IsItemClick(sender, e)) vm.OpenJournalEntryCommand.Execute(null);
    }
    private void OpenEntryDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm && IsItemClick(sender, e)) vm.OpenEntryCommand.Execute(null);
    }
    private void UseTemporaryDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is OrganizationViewModel vm && IsItemClick(sender, e)) vm.UseTemporaryCommand.Execute(null);
    }
    private static bool IsItemClick(object sender, MouseButtonEventArgs e) => e.OriginalSource is DependencyObject source
        && ItemsControl.ContainerFromElement((ItemsControl)sender, source) is ListViewItem;
}
