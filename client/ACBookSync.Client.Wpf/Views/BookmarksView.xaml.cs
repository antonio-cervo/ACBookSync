using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ACBookSync.Client.Desktop.ViewModels;

namespace ACBookSync.Client.Desktop.Views;

public partial class BookmarksView : UserControl
{
    private Point dragStartPoint;
    private BookmarkNodeViewModel? dragCandidate;

    public BookmarksView()
    {
        InitializeComponent();
    }

    private BookmarksViewModel? ViewModel => DataContext as BookmarksViewModel;

    private void Tree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (ViewModel is { } vm)
        {
            vm.SelectedNode = e.NewValue as BookmarkNodeViewModel;
        }
    }

    private void Tree_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (FindTreeViewItem(e.OriginalSource as DependencyObject) is { } item)
        {
            item.IsSelected = true;
            item.Focus();
        }
    }

    private void Tree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragStartPoint = e.GetPosition(null);
        dragCandidate = FindTreeViewItem(e.OriginalSource as DependencyObject)?.DataContext as BookmarkNodeViewModel;
    }

    private void Tree_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || dragCandidate is null || dragCandidate.IsWellKnownRoot)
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
        DragDrop.DoDragDrop(Tree, new DataObject(typeof(BookmarkNodeViewModel), dragged), DragDropEffects.Move);
    }

    private void Tree_DragOver(object sender, DragEventArgs e)
    {
        var target = FindTreeViewItem(e.OriginalSource as DependencyObject);
        e.Effects = target is not null && e.Data.GetDataPresent(typeof(BookmarkNodeViewModel)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void Tree_Drop(object sender, DragEventArgs e)
    {
        if (ViewModel is not { } vm || e.Data.GetData(typeof(BookmarkNodeViewModel)) is not BookmarkNodeViewModel dragged)
        {
            return;
        }

        if (FindTreeViewItem(e.OriginalSource as DependencyObject)?.DataContext is not BookmarkNodeViewModel target)
        {
            return;
        }

        _ = vm.MoveNodeAsync(dragged, target);
    }

    private static TreeViewItem? FindTreeViewItem(DependencyObject? source)
    {
        while (source is not null && source is not TreeViewItem)
        {
            source = VisualTreeHelper.GetParent(source);
        }
        return source as TreeViewItem;
    }
}
