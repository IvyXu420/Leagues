using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Leagues.Client;
using Leagues.Logging;
using Leagues.Services;
using Leagues.Utils;

namespace Leagues.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    [ObservableProperty] public partial string StatusText { get; private set; } = "";

    [ObservableProperty] public partial Visibility LaunchClientVisibility { get; set; } = Visibility.Visible;

    [ObservableProperty] public partial Visibility FeatureButtonsVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeclineMatchCommand))]
    public partial Visibility DeclineButtonVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptMatchCommand))]
    public partial Visibility AcceptButtonVisibility { get; set; } = Visibility.Collapsed;

    [ObservableProperty] public partial string AutoAcceptButtonText { get; set; }

    [ObservableProperty]
    public partial bool IsAutoAcceptEnabled { get; set; } = AppSettings.Config?.AutoAccept ?? false;

    private volatile bool suppressNextAutoAccept;
    private volatile bool showingFeatureMode;
    public static readonly Phase PhaseMonitor = new();

    private readonly Dispatcher dispatcher;
    private readonly DispatcherTimer clientPollTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    public HomeViewModel()
    {
        AutoAcceptButtonText = IsAutoAcceptEnabled ? "Disable AutoAccept" : "Enable AutoAccept";
        dispatcher = Dispatcher.CurrentDispatcher;
        PhaseMonitor.PhaseChanged += OnPhaseChanged;
        PhaseMonitor.MonitorError += OnPhaseMonitorError;
        clientPollTimer.Tick += ClientPollTimer_Tick;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LaunchClientCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleAutoAcceptCommand))]
    private partial bool IsClientRunning { get; set; }

    private static async Task TryAutoAcceptAsync()
    {
        var accepted = await MatchService.Accept();
        Logger.Info(accepted ? "Match Accepted" : "Failed to accept match");
    }

    [RelayCommand(CanExecute = nameof(CanToggleAutoAccept))]
    private async Task ToggleAutoAccept()
    {
        if (AppSettings.Config is not null)
        {
            AppSettings.Config.AutoAccept = IsAutoAcceptEnabled;
            await AppSettings.UpdateSetting();
        }

        AutoAcceptButtonText = IsAutoAcceptEnabled ? "Disable AutoAccept" : "Enable AutoAccept";
        Logger.Info(IsAutoAcceptEnabled ? "AutoAccept enabled" : "AutoAccept disabled");
    }

    private bool CanToggleAutoAccept() => IsClientRunning;

    [RelayCommand(CanExecute = nameof(CanLaunchClient))]
    private void LaunchClient()
    {
        if (Registry.TryLaunchClient(out var _, out var errorMessage))
        {
            Logger.Info("Client launched");
            return;
        }

        Logger.Error($"Launch failed: {errorMessage}");
    }

    private bool CanLaunchClient() => !IsClientRunning;

    [RelayCommand(CanExecute = nameof(CanDeclineMatch))]
    private async Task DeclineMatchAsync()
    {
        if (IsAutoAcceptEnabled)
        {
            suppressNextAutoAccept = true;
        }

        AcceptButtonVisibility = Visibility.Visible;
        var declined = await MatchService.Decline();
        DeclineButtonVisibility = Visibility.Collapsed;
        Logger.Info(declined ? "Match declined" : "Failed to decline match");
    }

    private bool CanDeclineMatch() => DeclineButtonVisibility == Visibility.Visible;

    [RelayCommand(CanExecute = nameof(CanAcceptMatch))]
    private async Task AcceptMatchAsync()
    {
        var accepted = await MatchService.Accept();
        AcceptButtonVisibility = Visibility.Collapsed;
        Logger.Info(accepted ? "Match accepted" : "Failed to accept match");
    }

    private bool CanAcceptMatch() => AcceptButtonVisibility == Visibility.Visible;

    public async Task InitializeAsync()
    {
        await RefreshUiAsync();
        clientPollTimer.Start();
    }

    public async Task ShutdownAsync()
    {
        clientPollTimer.Stop();
        PhaseMonitor.PhaseChanged -= OnPhaseChanged;
        PhaseMonitor.MonitorError -= OnPhaseMonitorError;
        await PhaseMonitor.StopAsync();
    }

    private async void ClientPollTimer_Tick(object? sender, EventArgs e)
    {
        try
        {
            await RefreshUiAsync();
        }
        catch (Exception ex)
        {
            Logger.Error($"Error during client poll: {ex.Message}");
        }
    }

    private static byte _failureCount;

    private async Task RefreshUiAsync()
    {
        IsClientRunning = Credential.IsLeagueClientRunning();

        if (!IsClientRunning)
        {
            await PhaseMonitor.StopAsync();
            ShowLaunchMode();
            return;
        }

        // Client is running now
        if (!showingFeatureMode)
            ShowFeatureMode();

        if (!PhaseMonitor.IsMonitoring)
        {
            SetStatus("Connecting to client...");
            var success = await PhaseMonitor.StartAsync();
            if (!success)
            {
                _failureCount++;
                // Retry mechanism due to in the early phase of client's launch,
                // phase monitor may fail to start.
                if (_failureCount >= 5)
                    SetStatus("Client connection failed!");
            }
            else
                _failureCount = 0;
        }
        else
            SetStatus(""); // Normal status.
    }

    private void ShowLaunchMode()
    {
        showingFeatureMode = false;
        LaunchClientVisibility = Visibility.Visible;
        FeatureButtonsVisibility = Visibility.Collapsed;
        DeclineButtonVisibility = Visibility.Collapsed;
        AcceptButtonVisibility = Visibility.Collapsed;
        SetStatus("Client is not running.");
    }

    private void ShowFeatureMode()
    {
        showingFeatureMode = true;
        LaunchClientVisibility = Visibility.Collapsed;
        FeatureButtonsVisibility = Visibility.Visible;
    }

    private async void OnPhaseChanged(object? sender, string phase)
    {
        var isReadyCheck = string.Equals(phase, "ReadyCheck", StringComparison.OrdinalIgnoreCase);
        RunOnUiThread(() =>
        {
            DeclineButtonVisibility = isReadyCheck ? Visibility.Visible : Visibility.Collapsed;
            AcceptButtonVisibility = isReadyCheck ? Visibility.Visible : Visibility.Collapsed;
        });

        if (!isReadyCheck || !IsAutoAcceptEnabled)
            return;

        if (suppressNextAutoAccept)
        {
            suppressNextAutoAccept = false;
            return;
        }

        try
        {
            await TryAutoAcceptAsync();
        }
        catch (Exception ex)
        {
            Logger.Error($"Error during AutoAccept: {ex.Message}");
        }
    }

    private static void OnPhaseMonitorError(object? sender, string message) => Logger.Error(message);

    private void SetStatus(string message) => RunOnUiThread(() => StatusText = message);

    private void RunOnUiThread(Action action)
    {
        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }
}