using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class WelcomePage : ContentPage
{
    public WelcomePage() => InitializeComponent();

    private async void OnNextClicked(object sender, EventArgs e) => await Navigation.PushAsync(new BudgetSetupPage());

    private void OnSkipClicked(object sender, EventArgs e)
    {
        AppDataService.Instance.CompleteInitialSetup();
        Application.Current!.MainPage = new AppShell();
    }
}
