using System.Globalization;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class SummaryPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;
    public SummaryPage() => InitializeComponent();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var culture = CultureInfo.GetCultureInfo("es-MX");
        var expenses = _data.ExpensesThisMonth;
        var income = _data.IncomeThisMonth;
        IncomeLabel.Text = MoneyFormatter.Format(income, 0);
        ExpensesLabel.Text = MoneyFormatter.Format(expenses, 0);
        BalanceLabel.Text = MoneyFormatter.Format(income - expenses, 0);
        DonutTotalLabel.Text = MoneyFormatter.Format(expenses, 0);
        MonthLabel.Text = DateTime.Today.ToString("MMMM yyyy", culture);

        var categoryStats = _data.Data.Categories
            .Select(c => new { c.Name, Spent = _data.SpentForCategory(c.Id) })
            .Where(c => c.Spent > 0)
            .OrderByDescending(c => c.Spent)
            .Select(c => new { c.Name, PercentText = expenses <= 0 ? "0 %" : $"{c.Spent / expenses:P0}" })
            .ToList();
        CategorySummaryList.ItemsSource = categoryStats;

        var weeks = Enumerable.Range(0, 4).Select(i =>
        {
            var start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(i * 7);
            var end = i == 3
                ? new DateTime(DateTime.Today.Year, DateTime.Today.Month, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month)).AddDays(1)
                : start.AddDays(7);
            var value = _data.Data.Movements.Where(m => !m.IsIncome && m.Date >= start && m.Date < end && _data.IsCurrentMonth(m.Date)).Sum(m => m.Amount);
            return new { WeekName = $"Sem {i + 1}", Value = value };
        }).ToList();
        var max = weeks.Max(x => x.Value);
        WeeklyList.ItemsSource = weeks.Select(x => new { x.WeekName, AmountText = MoneyFormatter.Format(x.Value, 0), Progress = max <= 0 ? 0d : (double)(x.Value / max) }).ToList();

        var highest = _data.Data.Categories.Select(c => new { c.Name, Spent = _data.SpentForCategory(c.Id), c.MonthlyLimit })
            .OrderByDescending(x => x.MonthlyLimit <= 0 ? 0 : x.Spent / x.MonthlyLimit).FirstOrDefault();
        if (expenses <= 0) TipLabel.Text = "Todavía no hay gastos registrados. Agrega tus movimientos para ver cómo se distribuye tu dinero.";
        else if (highest is not null && highest.MonthlyLimit > 0 && highest.Spent / highest.MonthlyLimit >= 0.8m)
            TipLabel.Text = $"{highest.Name} ya usó {(highest.Spent / highest.MonthlyLimit):P0} de su límite. Te quedan {MoneyFormatter.Format(Math.Max(0, highest.MonthlyLimit - highest.Spent), 0)}.";
        else TipLabel.Text = "Vas registrando tus gastos. Mantén tus movimientos al día para comparar tus semanas y cuidar tu presupuesto.";
    }
}
