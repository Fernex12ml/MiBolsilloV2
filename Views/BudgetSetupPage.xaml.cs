using System.Globalization;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class BudgetSetupPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;

    public BudgetSetupPage()
    {
        InitializeComponent();
        BudgetEntry.TextChanged += OnAmountChanged;
        FoodEntry.TextChanged += OnAmountChanged;
        TransportEntry.TextChanged += OnAmountChanged;
        SchoolEntry.TextChanged += OnAmountChanged;
        LeisureEntry.TextChanged += OnAmountChanged;
        OtherEntry.TextChanged += OnAmountChanged;
    }

    private static decimal ReadAmount(Entry entry)
    {
        var text = (entry.Text ?? "").Replace("$", "").Replace(",", "").Trim();
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? Math.Max(0, value) : 0;
    }

    private void OnAmountChanged(object? sender, TextChangedEventArgs e)
    {
        var total = ReadAmount(BudgetEntry);
        var distributed = ReadAmount(FoodEntry) + ReadAmount(TransportEntry) + ReadAmount(SchoolEntry)
            + ReadAmount(LeisureEntry) + ReadAmount(OtherEntry);
        DistributedLabel.Text = $"Repartido: {MoneyFormatter.Format(distributed, 0)} de {MoneyFormatter.Format(total, 0)}";
    }

    private async void OnStartClicked(object sender, EventArgs e)
    {
        var total = ReadAmount(BudgetEntry);
        var values = new[] { ReadAmount(FoodEntry), ReadAmount(TransportEntry), ReadAmount(SchoolEntry), ReadAmount(LeisureEntry), ReadAmount(OtherEntry) };
        if (total <= 0)
        {
            await DisplayAlert("Presupuesto", "Escribe cuánto dinero tienes disponible al mes.", "Aceptar");
            return;
        }
        if (values.Sum() > total)
        {
            await DisplayAlert("Revisa la distribución", "La suma de las categorías supera tu presupuesto mensual.", "Aceptar");
            return;
        }

        var limits = new Dictionary<string, decimal>();
        for (var i = 0; i < Math.Min(5, _data.Data.Categories.Count); i++)
            limits[_data.Data.Categories[i].Id] = values[i];
        _data.SetMonthlyBudget(total, limits);
        Application.Current!.MainPage = new AppShell();
    }
}
