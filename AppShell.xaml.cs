using MiBolsillo.Views;

namespace MiBolsillo;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("detail", typeof(DetailPage));
        Routing.RegisterRoute("alerts", typeof(AlertsPage));
        Routing.RegisterRoute("categories", typeof(CategoriesPage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
    }
}
