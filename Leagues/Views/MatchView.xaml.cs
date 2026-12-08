using Leagues.ViewModels;

namespace Leagues.Views;

public partial class MatchView
{
    public MatchView()
    {
        InitializeComponent();
        DataContext = new MatchViewModel();
    }
}