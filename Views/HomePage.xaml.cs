using System.Globalization;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class HomePage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;

    public HomePage() => InitializeComponent();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var spent = _data.ExpensesThisMonth;
        var budget = _data.Data.MonthlyBudget;
        var categories = _data.Data.Categories.Select(c => new CategoryProgress
        {
            Name = c.Name, Icon = c.Icon, Spent = _data.SpentForCategory(c.Id), Limit = c.MonthlyLimit,
            Progress = c.MonthlyLimit <= 0 ? 0 : Math.Clamp((double)(_data.SpentForCategory(c.Id) / c.MonthlyLimit), 0, 1)
        }).ToList();
        var movements = _data.GetMovements().Take(3).ToList();
        BindingContext = new
        {
            MonthTitle = DateTime.Today.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("es-MX")),
            Greeting = $"Hola, {_data.Data.Settings.StudentName}",
            AvailableText = MoneyFormatter.Format(Math.Max(0, _data.AvailableThisMonth), 0),
            SpentText = $"Gastado {MoneyFormatter.Format(spent, 0)}",
            BudgetText = $"de {MoneyFormatter.Format(budget, 0)}",
            BudgetProgress = budget <= 0 ? 0d : Math.Clamp((double)(spent / budget), 0, 1),
            Categories = categories,
            LastMovements = movements,
            IsEmpty = movements.Count == 0
        };
    }

    private async void OnAlertsClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("alerts");
    private async void OnSettingsClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("settings");
    private async void OnBudgetClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//main/budget");
    private async void OnMovementsClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//main/movements");

    private async void OnMovementTapped(object sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MoneyMovement movement)
            await Shell.Current.GoToAsync($"detail?id={movement.Id}");
    }
}
