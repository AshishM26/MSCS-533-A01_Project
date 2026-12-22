using LocationTracker.ViewModels;
using LocationTracker.Views;

namespace LocationTracker;

public partial class App : Application
{
    private readonly IServiceProvider services;
    private readonly MainViewModel viewModel;

    public App(IServiceProvider services, MainViewModel viewModel)
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
        this.services = services;
        this.viewModel = viewModel;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Resolve the page only after Application resources have been initialized.
        var window = new Window(services.GetRequiredService<MainPage>());
        window.Stopped += async (_, _) =>
            await viewModel.StopAsync("Paused when the app left the foreground. Tap Start Tracking to resume.");
        window.Destroying += async (_, _) => await viewModel.StopAsync();
        return window;
    }
}
