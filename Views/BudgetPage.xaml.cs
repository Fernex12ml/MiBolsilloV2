using System.Globalization;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class BudgetPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;
    public BudgetPage() => InitializeComponent();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var budget = _data.Data.MonthlyBudget;
        var spent = _data.ExpensesThisMonth;
        TotalBudgetLabel.Text = MoneyFormatter.Format(budget, 0);
        SpentRemainingLabel.Text = $"Gastado {MoneyFormatter.Format(spent, 0)} · quedan {MoneyFormatter.Format(Math.Max(0, budget - spent), 0)}";
        TotalProgress.Progress = budget <= 0 ? 0 : Math.Clamp((double)(spent / budget), 0, 1);
        CategoryList.ItemsSource = _data.Data.Categories.Select(c => new CategoryProgress
        {
            Name = $"{c.Icon}  {c.Name}", Spent = _data.SpentForCategory(c.Id), Limit = c.MonthlyLimit,
            Progress = c.MonthlyLimit <= 0 ? 0 : Math.Clamp((double)(_data.SpentForCategory(c.Id) / c.MonthlyLimit), 0, 1)
        }).ToList();
    }

    private async void OnEditBudgetClicked(object sender, EventArgs e)
    {
        var input = await DisplayPromptAsync("Presupuesto mensual", "Escribe el monto total", initialValue: _data.Data.MonthlyBudget.ToString(CultureInfo.InvariantCulture), keyboard: Keyboard.Numeric);
        if (input is null) return;
        input = input.Replace("$", "").Replace(",", "").Trim();
        if (!decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            await DisplayAlert("Monto inválido", "Escribe un presupuesto mayor que cero.", "Aceptar");
            return;
        }
        _data.SetMonthlyBudget(amount);
        OnAppearing();
    }

    private async void OnManageCategoriesClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("categories");
}
