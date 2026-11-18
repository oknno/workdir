using System.Windows.Controls;
using System.Windows.Input;
using System.Windows;
using Workdir.ViewModels;

namespace Workdir.Views;

public partial class OrganizationView : UserControl
{
    public OrganizationView() => InitializeComponent();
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
