using System.Windows;
using Leagues.ViewModels;


namespace Leagues.Views;

/// <summary>
/// Interaction logic for HomeView.xaml
/// </summary>
public partial class HomeView
{
    public HomeView()
    {
        InitializeComponent();
        DataContext = new HomeViewModel();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is HomeViewModel vm)
            await vm.InitializeAsync();
    }
}