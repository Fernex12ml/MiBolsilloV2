using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class AlertsPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;
    private List<AlertDisplay> _alerts = new();

    private sealed class AlertDisplay
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string Icon { get; set; } = "●";
        public bool IsNew { get; set; }
    }

    public AlertsPage() => InitializeComponent();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        BuildAlerts();
    }

    private void BuildAlerts()
    {
        _alerts = new List<AlertDisplay>();
        if (_data.Data.Settings.AlertNearLimit)
        {
            foreach (var category in _data.Data.Categories)
            {
                if (category.MonthlyLimit <= 0) continue;
                var spent = _data.SpentForCategory(category.Id);
                var percent = spent / category.MonthlyLimit * 100;
                if (percent >= _data.Data.Settings.AlertThresholdPercent)
                    _alerts.Add(new AlertDisplay
                    {
                        Title = $"{category.Name} está al {percent:0}%",
                        Message = $"Llevas {MoneyFormatter.Format(spent, 0)} de {MoneyFormatter.Format(category.MonthlyLimit, 0)}. Te quedan {MoneyFormatter.Format(Math.Max(0, category.MonthlyLimit - spent), 0)} para el resto del mes.",
                        Time = "Ahora", Icon = "!", IsNew = true
                    });
            }
        }

        var latestIncome = _data.GetMovements("Ingresos").FirstOrDefault();
        if (latestIncome is not null)
            _alerts.Add(new AlertDisplay
            {
                Title = "Registraste un ingreso",
                Message = $"{latestIncome.Title}: {latestIncome.SignedAmount}. Tu balance del mes se actualizó.",
                Time = latestIncome.ShortDate, Icon = "↑", IsNew = true
            });

        if (_data.Data.Settings.DailyReminder)
            _alerts.Add(new AlertDisplay { Title = "Recordatorio diario", Message = "¿Ya anotaste tus gastos de hoy?", Time = "Hoy", Icon = "◷", IsNew = false });

        if (_alerts.Count == 0)
            _alerts.Add(new AlertDisplay { Title = "Todo en orden", Message = "No hay alertas que mostrar. Cuando una categoría se acerque a su límite, aparecerá aquí.", Time = "", Icon = "✓", IsNew = false });

        AlertList.ItemsSource = _alerts;
        EmptyLabel.IsVisible = false;
    }

    private async void OnBackClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    private async void OnMarkReadClicked(object sender, EventArgs e)
    {
        foreach (var item in _alerts) item.IsNew = false;
        AlertList.ItemsSource = null;
        AlertList.ItemsSource = _alerts;
        await DisplayAlert("Alertas", "Todas las alertas están marcadas como leídas.", "Aceptar");
    }
}
