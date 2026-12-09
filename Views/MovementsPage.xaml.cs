using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class MovementsPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;

    public MovementsPage()
    {
        InitializeComponent();
        FilterPicker.SelectedIndex = 0;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RefreshList();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => RefreshList();
    private void OnFilterChanged(object sender, EventArgs e) => RefreshList();

    private void RefreshList()
    {
        if (MovementList is null) return;
        var filter = FilterPicker.SelectedItem?.ToString();
        if (filter == "Todos") filter = null;
        var items = _data.GetMovements(filter, SearchInput.Text);
        MovementList.ItemsSource = items;
        EmptyLabel.IsVisible = items.Count == 0;
        CountLabel.Text = $"{items.Count} movimiento(s)";
    }

    private async void OnMovementTapped(object sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is MoneyMovement movement)
            await Shell.Current.GoToAsync($"detail?id={movement.Id}");
    }
}
