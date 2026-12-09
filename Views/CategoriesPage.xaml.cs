using System.Globalization;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class CategoriesPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;
    private string? _editingId;

    private sealed class CategoryRow
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Icon { get; set; } = "●";
        public string LimitText { get; set; } = string.Empty;
    }

    public CategoriesPage() => InitializeComponent();

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RefreshCategories();
    }

    private void RefreshCategories()
    {
        CategoryList.ItemsSource = _data.Data.Categories.Select(c => new CategoryRow
        {
            Id = c.Id, Name = c.Name, Icon = c.Icon, LimitText = $"Límite: {MoneyFormatter.Format(c.MonthlyLimit, 0)}"
        }).ToList();
    }

    private void OnAddCategoryClicked(object sender, EventArgs e)
    {
        _editingId = null;
        EditorTitle.Text = "Nueva categoría";
        NameEntry.Text = string.Empty;
        LimitEntry.Text = "0";
        IconEntry.Text = "●";
        EditorPanel.IsVisible = true;
        AddButton.IsVisible = false;
    }

    private void OnEditCategoryClicked(object sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not CategoryRow row) return;
        var category = _data.Data.Categories.FirstOrDefault(c => c.Id == row.Id);
        if (category is null) return;
        _editingId = category.Id;
        EditorTitle.Text = "Editar categoría";
        NameEntry.Text = category.Name;
        LimitEntry.Text = category.MonthlyLimit.ToString(CultureInfo.InvariantCulture);
        IconEntry.Text = category.Icon;
        EditorPanel.IsVisible = true;
        AddButton.IsVisible = false;
    }

    private async void OnDeleteCategoryClicked(object sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not CategoryRow row) return;
        var confirmed = await DisplayAlert("Eliminar categoría", $"¿Eliminar {row.Name}?", "Eliminar", "Cancelar");
        if (!confirmed) return;
        try
        {
            _data.DeleteCategory(row.Id);
            RefreshCategories();
        }
        catch (InvalidOperationException ex)
        {
            await DisplayAlert("No se puede eliminar", ex.Message, "Aceptar");
        }
    }

    private async void OnSaveCategoryClicked(object sender, EventArgs e)
    {
        var name = NameEntry.Text?.Trim() ?? string.Empty;
        var limitText = (LimitEntry.Text ?? "0").Replace("$", "").Replace(",", "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlert("Falta el nombre", "Escribe un nombre para la categoría.", "Aceptar");
            return;
        }
        if (!decimal.TryParse(limitText, NumberStyles.Number, CultureInfo.InvariantCulture, out var limit) || limit < 0)
        {
            await DisplayAlert("Límite inválido", "Escribe un límite igual o mayor que cero.", "Aceptar");
            return;
        }
        var category = new BudgetCategory
        {
            Id = _editingId ?? Guid.NewGuid().ToString("N"), Name = name,
            MonthlyLimit = limit, Icon = string.IsNullOrWhiteSpace(IconEntry.Text) ? "●" : IconEntry.Text.Trim()
        };
        _data.UpsertCategory(category);
        EditorPanel.IsVisible = false;
        AddButton.IsVisible = true;
        RefreshCategories();
    }

    private void OnCancelEditorClicked(object sender, EventArgs e)
    {
        EditorPanel.IsVisible = false;
        AddButton.IsVisible = true;
    }

    private async void OnBackClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
