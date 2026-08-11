using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ACBookSync.Client.Desktop.ViewModels;

namespace ACBookSync.Client.Desktop.Views;

public partial class ImportView : UserControl
{
    private Point dragStartPoint;
    private ImportNodeViewModel? dragCandidate;

    public ImportView()
    {
        InitializeComponent();
    }

    private ImportViewModel? ViewModel => DataContext as ImportViewModel;

    private void Tree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (ViewModel is { } vm)
        {
            vm.SelectedNode = e.NewValue as ImportNodeViewModel;
        }
    }

    private void Tree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Non avviare un drag se si è cliccato sulla checkbox: quella gestisce la selezione multipla,
        // non deve competere con lo spostamento nell'albero.
        if (e.OriginalSource is DependencyObject d && FindAncestor<CheckBox>(d) is not null)
        {
            dragCandidate = null;
            return;
        }

        dragStartPoint = e.GetPosition(null);
        dragCandidate = FindTreeViewItem(e.OriginalSource as DependencyObject)?.DataContext as ImportNodeViewModel;
    }

    private void Tree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragCandidate is null || dragCandidate.IsRoot)
        {
            return;
        }

        var current = e.GetPosition(null);
        if (Math.Abs(current.X - dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(current.Y - dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var dragged = dragCandidate;
        dragCandidate = null;
        DragDrop.DoDragDrop(Tree, new DataObject(typeof(ImportNodeViewModel), dragged), DragDropEffects.Move);
    }

    private void Tree_DragOver(object sender, DragEventArgs e)
    {
        var target = FindTreeViewItem(e.OriginalSource as DependencyObject);
        e.Effects = target is not null && e.Data.GetDataPresent(typeof(ImportNodeViewModel)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void Tree_Drop(object sender, DragEventArgs e)
    {
        if (ViewModel is not { } vm || e.Data.GetData(typeof(ImportNodeViewModel)) is not ImportNodeViewModel dragged)
        {
            return;
        }

        if (FindTreeViewItem(e.OriginalSource as DependencyObject)?.DataContext is not ImportNodeViewModel target)
        {
            return;
        }

        vm.MoveNode(dragged, target);
    }

    private static TreeViewItem? FindTreeViewItem(DependencyObject? source) => FindAncestor<TreeViewItem>(source);

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null && source is not T)
        {
            source = VisualTreeHelper.GetParent(source);
        }
        return source as T;
    }
}
