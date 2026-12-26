using AkilliDosyaDonusturucu.ViewModels;

namespace AkilliDosyaDonusturucu;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private bool _initialized;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_initialized)
        {
            _initialized = true;
            await PlayLaunchAnimationAsync();
            await _viewModel.InitializeAsync();
        }
    }

    private async Task PlayLaunchAnimationAsync()
    {
        try
        {
            LaunchSplashContent.Scale = 0.82;
            LaunchSplashContent.Opacity = 0;

            await Task.WhenAll(
                LaunchSplashContent.FadeToAsync(1, 380, Easing.CubicOut),
                LaunchSplashContent.ScaleToAsync(1.0, 420, Easing.SpringOut));

            await Task.Delay(550);

            await LaunchSplashOverlay.FadeToAsync(0, 280, Easing.CubicIn);
            LaunchSplashOverlay.IsVisible = false;
        }
        catch
        {
            LaunchSplashOverlay.IsVisible = false;
        }
    }
}
