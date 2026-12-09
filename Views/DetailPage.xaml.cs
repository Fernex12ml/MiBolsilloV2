using System.Globalization;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class DetailPage : ContentPage, IQueryAttributable
{
    private readonly AppDataService _data = AppDataService.Instance;
    private string _movementId = string.Empty;
    private MoneyMovement? _movement;

    public DetailPage() => InitializeComponent();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value)) _movementId = value?.ToString() ?? string.Empty;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _movement = _data.FindMovement(_movementId);
        if (_movement is null) return;
        var category = _data.Data.Categories.FirstOrDefault(x => x.Id == _movement.CategoryId);
        CategoryIconLabel.Text = category?.Icon ?? "●";
        AmountLabel.Text = $"{(_movement.IsIncome ? "+" : "−")}{MoneyFormatter.Format(_movement.Amount, 2)}";
        TitleLabel.Text = _movement.Title;
        TypeLabel.Text = _movement.IsIncome ? "Recibiste · Ingreso" : "Enviamos · Gasto";
        CategoryLabel.Text = category?.Name ?? "Sin categoría";
        DateLabel.Text = _movement.Date.ToString("dd 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es-MX"));
        NoteLabel.Text = string.IsNullOrWhiteSpace(_movement.Note) ? "Sin nota" : _movement.Note;
        var spent = _data.SpentForCategory(_movement.CategoryId);
        var limit = category?.MonthlyLimit ?? 0;
        EffectLabel.Text = category is null ? "Este movimiento no tiene categoría." : $"{category.Name}: {MoneyFormatter.Format(spent, 0)} de {MoneyFormatter.Format(limit, 0)} · quedan {MoneyFormatter.Format(Math.Max(0, limit - spent), 0)}";
        EffectProgress.Progress = limit <= 0 ? 0 : Math.Clamp((double)(spent / limit), 0, 1);
    }

    private async void OnEditClicked(object sender, EventArgs e)
    {
        if (_movement is null) return;
        var title = await DisplayPromptAsync("Editar movimiento", "Nombre o concepto", initialValue: _movement.Title, maxLength: 60);
        if (title is null) return;
        var amountText = await DisplayPromptAsync("Editar movimiento", "Monto", initialValue: _movement.Amount.ToString(CultureInfo.InvariantCulture), keyboard: Keyboard.Numeric);
        if (amountText is null) return;
        amountText = amountText.Replace("$", "").Replace(",", "").Trim();
        if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            await DisplayAlert("Monto inválido", "Escribe un monto mayor que cero.", "Aceptar");
            return;
        }
        var note = await DisplayPromptAsync("Editar movimiento", "Nota", initialValue: _movement.Note, maxLength: 200);
        if (note is null) return;
        _movement.Title = string.IsNullOrWhiteSpace(title) ? _movement.Title : title.Trim();
        _movement.Amount = amount;
        _movement.Note = note.Trim();
        _data.UpdateMovement(_movement);
        OnAppearing();
    }

    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        if (_movement is null) return;
        var confirm = await DisplayAlert("Eliminar movimiento", "¿Seguro que deseas eliminar este registro? Esta acción no se puede deshacer.", "Eliminar", "Cancelar");
        if (!confirm) return;
        _data.DeleteMovement(_movement.Id);
        await Shell.Current.GoToAsync("..");
    }
}
