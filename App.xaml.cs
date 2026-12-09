using MiBolsillo.Services;

namespace MiBolsillo;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        if (AppDataService.Instance.IsInitialSetupCompleted)
        {
            MainPage = new AppShell();
        }
        else
        {
            MainPage = new NavigationPage(new Views.WelcomePage())
            {
                BarBackgroundColor = Color.FromArgb("#123C32"),
                BarTextColor = Colors.White
            };
        }
    }
}
