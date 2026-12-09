using System.Globalization;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class NewMovementPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;
    private bool _isIncome;
    private string? _pendingSourceMessageId;

    private sealed class CategoryOption
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public NewMovementPage()
    {
        InitializeComponent();
        RefreshCategories();
        SetMovementType(false);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RefreshCategories();
    }

    private void RefreshCategories()
    {
        var options = _data.Data.Categories.Select(x => new CategoryOption { Id = x.Id, Name = $"{x.Icon}  {x.Name}" }).ToList();
        CategoryPicker.ItemsSource = options;
        if (options.Count > 0 && CategoryPicker.SelectedIndex < 0) CategoryPicker.SelectedIndex = 0;
    }

    private void SetMovementType(bool income)
    {
        _isIncome = income;
        ExpenseButton.BackgroundColor = income ? Colors.White : Color.FromArgb("#123C32");
        ExpenseButton.TextColor = income ? Color.FromArgb("#123C32") : Colors.White;
        IncomeButton.BackgroundColor = income ? Color.FromArgb("#123C32") : Colors.White;
        IncomeButton.TextColor = income ? Colors.White : Color.FromArgb("#123C32");
        ExpenseButton.BorderColor = Color.FromArgb("#E5E3DA");
        IncomeButton.BorderColor = Color.FromArgb("#E5E3DA");
    }

    private void OnExpenseClicked(object sender, EventArgs e) => SetMovementType(false);
    private void OnIncomeClicked(object sender, EventArgs e) => SetMovementType(true);

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        var amountText = (AmountEntry.Text ?? "").Replace("$", "").Replace(",", "").Trim();
        if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            await DisplayAlert("Monto inválido", "Escribe un monto mayor que cero.", "Aceptar");
            return;
        }
        var selected = CategoryPicker.SelectedItem as CategoryOption;
        if (selected is null)
        {
            await DisplayAlert("Categoría", "Selecciona una categoría para continuar.", "Aceptar");
            return;
        }

        _data.AddMovement(new MoneyMovement
        {
            Title = string.IsNullOrWhiteSpace(TitleEntry.Text) ? (_isIncome ? "Ingreso" : "Gasto") : TitleEntry.Text.Trim(),
            Amount = amount,
            CategoryId = selected.Id,
            Date = MovementDate.Date,
            IsIncome = _isIncome,
            Note = NoteEditor.Text?.Trim() ?? string.Empty,
            SourceMessageId = _pendingSourceMessageId
        });

        await DisplayAlert("Listo", _isIncome ? "El ingreso se guardó correctamente." : "El gasto se guardó correctamente.", "Aceptar");
        TitleEntry.Text = string.Empty;
        AmountEntry.Text = string.Empty;
        NoteEditor.Text = string.Empty;
        MovementDate.Date = DateTime.Today;
        _pendingSourceMessageId = null;
        await Shell.Current.GoToAsync("//main/home");
    }

    private async void OnImportGmailClicked(object sender, EventArgs e)
    {
        await Navigation.PushModalAsync(new GmailImportPage(ApplyGmailCandidateAsync));
    }

    private Task ApplyGmailCandidateAsync(GmailTransactionCandidate candidate)
    {
        TitleEntry.Text = candidate.Subject;
        AmountEntry.Text = candidate.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        MovementDate.Date = candidate.Date.Date;
        NoteEditor.Text = candidate.Note;
        SetMovementType(candidate.IsIncome);
        _pendingSourceMessageId = candidate.MessageId;

        var category = _data.Data.Categories.FirstOrDefault(x =>
            x.Name.Equals(candidate.Category, StringComparison.OrdinalIgnoreCase))
            ?? _data.Data.Categories.FirstOrDefault(x => x.Name.Equals("Otros", StringComparison.OrdinalIgnoreCase));

        if (category is not null && CategoryPicker.ItemsSource is IEnumerable<CategoryOption> options)
        {
            var index = options.ToList().FindIndex(x => x.Id == category.Id);
            if (index >= 0) CategoryPicker.SelectedIndex = index;
        }

        return Task.CompletedTask;
    }
}
