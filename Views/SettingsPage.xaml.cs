using System.Globalization;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Storage;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class SettingsPage : ContentPage
{
    private readonly AppDataService _data = AppDataService.Instance;

    public SettingsPage() => InitializeComponent();

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var settings = _data.Data.Settings;
        NameEntry.Text = settings.StudentName;
        CareerEntry.Text = settings.Career;
        SemesterEntry.Text = settings.Semester;
        ProfileNameLabel.Text = settings.StudentName;
        ProfileCareerLabel.Text = $"{settings.Career} · {settings.Semester}";
        NearLimitSwitch.IsToggled = settings.AlertNearLimit;
        DailyReminderSwitch.IsToggled = settings.DailyReminder;
        ThresholdSlider.Value = settings.AlertThresholdPercent;
        ThresholdLabel.Text = $"{settings.AlertThresholdPercent} %";
        try
        {
            var accounts = _data.Data.Settings.GmailAccounts ?? new List<MiBolsillo.Models.GmailAccountProfile>();
            var savedCount = 0;
            foreach (var account in accounts)
            {
                var password = await SecureStorage.Default.GetAsync($"mibolsillo_gmail_app_password_{account.Id}");
                if (!string.IsNullOrWhiteSpace(password)) savedCount++;
            }
            GmailAccessStatusLabel.Text = accounts.Count == 0
                ? "No hay buzones registrados. Agrega varias cuentas y sus remitentes desde Importar de Gmail."
                : $"Buzones configurados: {accounts.Count}. Contraseñas guardadas de forma cifrada: {savedCount}.";
        }
        catch
        {
            GmailAccessStatusLabel.Text = "El almacenamiento seguro no está disponible en este dispositivo.";
        }
    }

    private void OnThresholdChanged(object sender, ValueChangedEventArgs e) => ThresholdLabel.Text = $"{(int)Math.Round(e.NewValue)} %";

    private async void OnSaveProfileClicked(object sender, EventArgs e)
    {
        var settings = _data.Data.Settings;
        settings.StudentName = string.IsNullOrWhiteSpace(NameEntry.Text) ? "Estudiante" : NameEntry.Text.Trim();
        settings.Career = string.IsNullOrWhiteSpace(CareerEntry.Text) ? "Carrera" : CareerEntry.Text.Trim();
        settings.Semester = string.IsNullOrWhiteSpace(SemesterEntry.Text) ? "Semestre" : SemesterEntry.Text.Trim();
        _data.Save();
        ProfileNameLabel.Text = settings.StudentName;
        ProfileCareerLabel.Text = $"{settings.Career} · {settings.Semester}";
        await DisplayAlert("Perfil", "Tus datos se guardaron correctamente.", "Aceptar");
    }

    private async void OnSaveAlertsClicked(object sender, EventArgs e)
    {
        var settings = _data.Data.Settings;
        settings.AlertNearLimit = NearLimitSwitch.IsToggled;
        settings.AlertThresholdPercent = (int)Math.Round(ThresholdSlider.Value);
        settings.DailyReminder = DailyReminderSwitch.IsToggled;
        _data.Save();
        await DisplayAlert("Alertas", "Tus preferencias se guardaron.", "Aceptar");
    }

    private async void OnCategoriesClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("categories");

    private async void OnRemoveGmailAccessClicked(object sender, EventArgs e)
    {
        var confirm = await DisplayAlert("Quitar accesos guardados de Gmail",
            "Se eliminarán de este dispositivo todas las contraseñas de aplicación guardadas. Las cuentas y los movimientos importados permanecerán. También puedes revocar cada contraseña desde su Cuenta de Google.",
            "Quitar accesos", "Cancelar");
        if (!confirm) return;
        try
        {
            foreach (var account in _data.Data.Settings.GmailAccounts ?? new List<MiBolsillo.Models.GmailAccountProfile>())
                SecureStorage.Default.Remove($"mibolsillo_gmail_app_password_{account.Id}");
            SecureStorage.Default.Remove("mibolsillo_gmail_app_password");
            GmailAccessStatusLabel.Text = "Se quitaron todas las contraseñas guardadas. Las cuentas siguen configuradas.";
            await DisplayAlert("Accesos eliminados", "MiBolsillo ya no conserva las contraseñas de aplicación de Gmail en este dispositivo.", "Aceptar");
        }
        catch (Exception ex)
        {
            await DisplayAlert("No se pudieron eliminar", ex.Message, "Aceptar");
        }
    }

    private async void OnExportClicked(object sender, EventArgs e)
    {
        try
        {
            var fileName = $"MiBolsillo_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            await File.WriteAllTextAsync(path, _data.ExportCsv(), System.Text.Encoding.UTF8);
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Exportar movimientos de MiBolsillo",
                File = new ShareFile(path)
            });
        }
        catch (Exception ex)
        {
            await DisplayAlert("No se pudo exportar", ex.Message, "Aceptar");
        }
    }

    private async void OnAboutClicked(object sender, EventArgs e)
        => await DisplayAlert("Acerca de MiBolsillo", "MiBolsillo es una aplicación para registrar ingresos y gastos, organizar presupuestos por categoría y consultar un resumen de tus finanzas personales.\n\nVersión 1.0 · .NET MAUI", "Aceptar");

    private async void OnDeleteAllClicked(object sender, EventArgs e)
    {
        var confirm = await DisplayAlert("Borrar todos mis datos", "Se eliminarán tus movimientos, categorías personalizadas y presupuesto. Esta acción no se puede deshacer.", "Borrar", "Cancelar");
        if (!confirm) return;
        try
        {
            foreach (var account in _data.Data.Settings.GmailAccounts ?? new List<MiBolsillo.Models.GmailAccountProfile>())
                SecureStorage.Default.Remove($"mibolsillo_gmail_app_password_{account.Id}");
            SecureStorage.Default.Remove("mibolsillo_gmail_app_password");
        }
        catch { }
        _data.Reset();
        await DisplayAlert("Datos eliminados", "La información local y el acceso guardado de Gmail se restablecieron.", "Aceptar");
        await Shell.Current.GoToAsync("//main/home");
    }

    private async void OnBackClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
