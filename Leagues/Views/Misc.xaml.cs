using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Leagues.Views;

public partial class Misc : UserControl
{
    public Misc()
    {
        InitializeComponent();
        DataContext = new ViewModels.MiscViewModel();
    }

    /// <summary>
    /// Stores the clicked entry text to the clipboard.
    /// </summary>
    private void LogEntries_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var listBox = sender as ListBox;
        if (e.OriginalSource is not DependencyObject element)
            return;
        if (ItemsControl.ContainerFromElement(listBox, element) is not ListBoxItem listBoxElement)
            return;

        if (listBoxElement.DataContext is string entry)
            Clipboard.SetText(entry);
    }
}