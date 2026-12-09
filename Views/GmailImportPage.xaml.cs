using System.Net.Mail;
using System.Text.RegularExpressions;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using MiBolsillo.Models;
using MiBolsillo.Services;

namespace MiBolsillo.Views;
public partial class GmailImportPage : ContentPage
{
    private const string LegacyPasswordStorageKey = "mibolsillo_gmail_app_password";
    private const string DefaultMailbox = "guillenfernando132@gmail.com";
    private const string DefaultSender = "bancoejemplo0@gmail.com";
    private readonly GmailImapService _gmail = new();
    private readonly AppDataService _data = AppDataService.Instance;
    private readonly Func<GmailTransactionCandidate, Task> _onSelected;
    private string? _selectedAccountId;

    public GmailImportPage(Func<GmailTransactionCandidate, Task> onSelected)
    {
        InitializeComponent();
        _onSelected = onSelected;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await EnsureDefaultAccountAndMigrateAsync();
        RenderAccounts();
        if (_selectedAccountId is null && Accounts.Count > 0)
            await SelectAccountAsync(Accounts[0]);
    }

    private List<GmailAccountProfile> Accounts => _data.Data.Settings.GmailAccounts;

    private static string PasswordKey(string id) => $"mibolsillo_gmail_app_password_{id}";

    private async Task EnsureDefaultAccountAndMigrateAsync()
    {
        var settings = _data.Data.Settings;
        settings.GmailAccounts ??= new List<GmailAccountProfile>();
        if (!settings.GmailAccountsInitialized)
        {
            if (settings.GmailAccounts.Count == 0)
            {
                settings.GmailAccounts.Add(new GmailAccountProfile
                {
                    Email = DefaultMailbox,
                    AllowedSenders = new List<string> { DefaultSender }
                });
            }
            settings.GmailAccountsInitialized = true;
            _data.Save();
        }

        var defaultAccount = Accounts.FirstOrDefault(x =>
            string.Equals(x.Email, DefaultMailbox, StringComparison.OrdinalIgnoreCase));
        if (defaultAccount is not null)
        {
            try
            {
                var legacyPassword = await SecureStorage.Default.GetAsync(LegacyPasswordStorageKey);
                var newKey = PasswordKey(defaultAccount.Id);
                var currentPassword = await SecureStorage.Default.GetAsync(newKey);
                if (!string.IsNullOrWhiteSpace(legacyPassword) && string.IsNullOrWhiteSpace(currentPassword))
                    await SecureStorage.Default.SetAsync(newKey, legacyPassword);
                SecureStorage.Default.Remove(LegacyPasswordStorageKey);
            }
            catch
            {
                // El usuario puede volver a escribir la contraseña si el almacenamiento seguro falla.
            }
        }
    }

    private void RenderAccounts()
    {
        AccountListLayout.Children.Clear();
        foreach (var account in Accounts.ToList())
        {
            account.AllowedSenders ??= new List<string>();
            var emailLabel = new Label
            {
                Text = account.Email,
                FontAttributes = FontAttributes.Bold,
                FontSize = 14,
                TextColor = (Color)Application.Current!.Resources["TextPrimary"]
            };
            var sendersLabel = new Label
            {
                Text = "Remitentes: " + account.SendersDisplay,
                FontSize = 11,
                TextColor = (Color)Application.Current!.Resources["TextMuted"]
            };
            var selectButton = new Button
            {
                Text = "Seleccionar",
                FontSize = 12,
                Padding = new Thickness(12, 7),
                BackgroundColor = (Color)Application.Current!.Resources["PrimaryLight"],
                TextColor = (Color)Application.Current!.Resources["Primary"],
                CornerRadius = 10
            };
            selectButton.Clicked += async (_, _) => await SelectAccountAsync(account);

            var removeButton = new Button
            {
                Text = "Eliminar",
                FontSize = 12,
                Padding = new Thickness(12, 7),
                BackgroundColor = Colors.Transparent,
                TextColor = (Color)Application.Current!.Resources["Danger"],
                CornerRadius = 10
            };
            removeButton.Clicked += async (_, _) => await RemoveAccountAsync(account);

            var actions = new HorizontalStackLayout { Spacing = 6, Children = { selectButton, removeButton } };
            var content = new VerticalStackLayout { Spacing = 6, Children = { emailLabel, sendersLabel, actions } };
            var border = new Border
            {
                BackgroundColor = (Color)Application.Current!.Resources["Surface"],
                Stroke = (Color)Application.Current!.Resources["Line"],
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
                Padding = 12,
                Content = content
            };
            AccountListLayout.Children.Add(border);
        }
        NoAccountsLabel.IsVisible = Accounts.Count == 0;
    }

    private async Task SelectAccountAsync(GmailAccountProfile account)
    {
        _selectedAccountId = account.Id;
        MailboxEntry.Text = account.Email;
        SendersEditor.Text = string.Join(Environment.NewLine, account.AllowedSenders);
        try
        {
            AppPasswordEntry.Text = await SecureStorage.Default.GetAsync(PasswordKey(account.Id)) ?? string.Empty;
            RememberSwitch.IsToggled = !string.IsNullOrWhiteSpace(AppPasswordEntry.Text);
            StatusLabel.Text = RememberSwitch.IsToggled
                ? $"Cuenta {account.Email} seleccionada. La contraseña está guardada de forma cifrada."
                : $"Cuenta {account.Email} seleccionada. Escribe su contraseña de aplicación para consultar.";
        }
        catch
        {
            AppPasswordEntry.Text = string.Empty;
            RememberSwitch.IsToggled = false;
            StatusLabel.Text = $"Cuenta {account.Email} seleccionada. El almacenamiento seguro no está disponible.";
        }
    }

    private async Task RemoveAccountAsync(GmailAccountProfile account)
    {
        var confirm = await DisplayAlert("Eliminar cuenta Gmail",
            $"¿Quieres quitar {account.Email} y su contraseña guardada de este dispositivo? Los movimientos ya importados no se borrarán.",
            "Eliminar", "Cancelar");
        if (!confirm) return;

        Accounts.RemoveAll(x => x.Id == account.Id);
        _data.Save();
        try { SecureStorage.Default.Remove(PasswordKey(account.Id)); } catch { }
        if (_selectedAccountId == account.Id)
        {
            _selectedAccountId = null;
            MailboxEntry.Text = string.Empty;
            SendersEditor.Text = string.Empty;
            AppPasswordEntry.Text = string.Empty;
            RememberSwitch.IsToggled = false;
        }
        RenderAccounts();
        StatusLabel.Text = $"Se eliminó {account.Email}.";
    }

    private void OnNewAccountClicked(object sender, EventArgs e)
    {
        _selectedAccountId = null;
        MailboxEntry.Text = string.Empty;
        SendersEditor.Text = string.Empty;
        AppPasswordEntry.Text = string.Empty;
        AppPasswordEntry.Placeholder = "Código de 16 caracteres (opcional al guardar)";
        RememberSwitch.IsToggled = false;
        StatusLabel.Text = "Escribe una nueva cuenta Gmail y sus remitentes autorizados.";
    }

    private async void OnSaveAccountClicked(object sender, EventArgs e)
    {
        var email = (MailboxEntry.Text ?? string.Empty).Trim();
        if (!IsGmailAddress(email))
        {
            await DisplayAlert("Correo no válido", "Escribe una cuenta Gmail válida, por ejemplo nombre@gmail.com.", "Aceptar");
            return;
        }

        var senders = ParseSenderAddresses(SendersEditor.Text ?? string.Empty);
        if (senders.Count == 0)
        {
            await DisplayAlert("Faltan remitentes", "Agrega al menos un correo autorizado para enviar avisos a esta bandeja.", "Aceptar");
            return;
        }
        if (senders.Any(x => !IsEmailAddress(x)))
        {
            await DisplayAlert("Remitente no válido", "Revisa la lista de remitentes. Separa las direcciones con coma, punto y coma o salto de línea.", "Aceptar");
            return;
        }

        var password = NormalizePassword(AppPasswordEntry.Text);
        if (!string.IsNullOrWhiteSpace(password) && password.Length != 16)
        {
            await DisplayAlert("Contraseña incompleta", "La contraseña de aplicación debe tener 16 caracteres. Puedes dejar el campo vacío y agregarla al momento de consultar.", "Aceptar");
            return;
        }

        var selectedProfile = Accounts.FirstOrDefault(x => x.Id == _selectedAccountId);
        var emailProfile = Accounts.FirstOrDefault(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase));
        if (selectedProfile is not null && emailProfile is not null && selectedProfile.Id != emailProfile.Id)
        {
            await DisplayAlert("Cuenta duplicada", "Esa dirección ya está registrada en otra tarjeta. Selecciona esa cuenta para editarla.", "Aceptar");
            return;
        }

        var existing = selectedProfile ?? emailProfile;
        var previousEmail = existing?.Email;
        if (existing is null)
        {
            existing = new GmailAccountProfile();
            Accounts.Add(existing);
        }
        existing.Email = email;
        existing.AllowedSenders = senders;
        _selectedAccountId = existing.Id;

        try
        {
            if (!string.IsNullOrWhiteSpace(password) && RememberSwitch.IsToggled)
                await SecureStorage.Default.SetAsync(PasswordKey(existing.Id), password);
            else if (!RememberSwitch.IsToggled ||
                     (!string.IsNullOrWhiteSpace(previousEmail) && !string.Equals(previousEmail, email, StringComparison.OrdinalIgnoreCase)))
                SecureStorage.Default.Remove(PasswordKey(existing.Id));
        }
        catch
        {
            await DisplayAlert("Almacenamiento seguro", "La cuenta se guardará, pero no se pudo guardar la contraseña. Tendrás que escribirla al consultar.", "Aceptar");
        }

        _data.Save();
        RenderAccounts();
        StatusLabel.Text = $"Cuenta {email} agregada o actualizada. Puedes consultarla cuando quieras.";
        await DisplayAlert("Cuenta guardada", $"Se configuró {email} con {senders.Count} remitente(s) autorizado(s).", "Aceptar");
    }

    private async void OnConnectClicked(object sender, EventArgs e)
    {
        var account = Accounts.FirstOrDefault(x => x.Id == _selectedAccountId)
            ?? Accounts.FirstOrDefault(x => string.Equals(x.Email, (MailboxEntry.Text ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
        if (account is null)
        {
            await DisplayAlert("Selecciona una cuenta", "Primero agrega la cuenta Gmail y sus remitentes autorizados.", "Aceptar");
            return;
        }

        if (!string.Equals(account.Email, (MailboxEntry.Text ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await DisplayAlert("Cuenta distinta", "Selecciona la cuenta que deseas consultar o guarda primero la nueva dirección.", "Aceptar");
            return;
        }
        var senders = ParseSenderAddresses(SendersEditor.Text ?? string.Empty);
        if (senders.Count == 0 || senders.Any(x => !IsEmailAddress(x)))
        {
            await DisplayAlert("Remitentes no válidos", "Agrega al menos un remitente autorizado y revisa que todas las direcciones sean válidas.", "Aceptar");
            return;
        }
        account.AllowedSenders = senders;
        _data.Save();

        var approved = await DisplayAlert(
            "Permiso para leer Gmail",
            $"¿Autorizas a MiBolsillo a iniciar sesión en {account.Email} y consultar en modo de solo lectura los mensajes enviados por estos remitentes: {string.Join(", ", senders)}? Se inspeccionarán hasta 120 mensajes recientes de Todos/Recibidos. No se enviará, borrará, moverá ni modificará ningún correo. La contraseña de aplicación tiene permisos más amplios que OAuth de solo lectura, pero MiBolsillo solo la utiliza para IMAP en lectura. Los posibles movimientos se mostrarán para que los revises antes de guardarlos.",
            "Autorizar lectura", "Cancelar");
        if (!approved)
        {
            StatusLabel.Text = "No se concedió permiso. No se consultó esta cuenta.";
            return;
        }

        var password = NormalizePassword(AppPasswordEntry.Text);
        if (string.IsNullOrWhiteSpace(password))
        {
            try { password = await SecureStorage.Default.GetAsync(PasswordKey(account.Id)) ?? string.Empty; }
            catch { password = string.Empty; }
        }
        if (string.IsNullOrWhiteSpace(password))
        {
            await DisplayAlert("Falta la contraseña", $"Escribe la contraseña de aplicación generada para {account.Email}. No uses la contraseña normal de Google.", "Aceptar");
            return;
        }

        SetBusy(true);
        try
        {
            var readResult = await _gmail.ReadRecentTransactionsAsync(account.Email, password, senders);
            var candidates = readResult.Candidates;
            try
            {
                if (RememberSwitch.IsToggled)
                    await SecureStorage.Default.SetAsync(PasswordKey(account.Id), password);
                else
                    SecureStorage.Default.Remove(PasswordKey(account.Id));
            }
            catch
            {
                // La consulta puede completarse aunque no se pueda guardar la credencial.
            }

            var alreadyImported = _data.Data.Movements
                .Where(x => !string.IsNullOrWhiteSpace(x.SourceMessageId))
                .Select(x => x.SourceMessageId!)
                .ToHashSet(StringComparer.Ordinal);
            var pending = candidates.Where(candidate =>
            {
                if (alreadyImported.Contains(candidate.MessageId)) return false;

                var separator = candidate.MessageId.IndexOf('|');
                var originalMessageId = separator >= 0 ? candidate.MessageId[(separator + 1)..] : candidate.MessageId;
                return !alreadyImported.Contains(originalMessageId);
            }).ToList();
            RenderCandidates(pending);
            if (pending.Count > 0)
            {
                StatusLabel.Text = $"Se detectaron {pending.Count} posibles movimientos en {account.Email}. Selecciona uno para revisar sus datos.";
            }
            else if (readResult.SearchMatchCount == 0)
            {
                StatusLabel.Text = $"La conexión funcionó, pero Gmail no encontró correos de {string.Join(", ", senders)} en Todos/Recibidos. Confirma que el mensaje se envió a {account.Email} y revisa Spam/Correo no deseado.";
            }
            else if (readResult.AuthorizedMessageCount == 0)
            {
                StatusLabel.Text = $"Gmail devolvió {readResult.SearchMatchCount} resultado(s) similares, pero ninguno coincide exactamente con los remitentes autorizados. Comprueba que escribiste {string.Join(", ", senders)} sin errores.";
            }
            else if (readResult.Candidates.Count == 0)
            {
                var subjects = readResult.RecentSubjects.Count > 0
                    ? " Asuntos encontrados: " + string.Join(" | ", readResult.RecentSubjects)
                    : string.Empty;
                StatusLabel.Text = $"Gmail sí encontró {readResult.AuthorizedMessageCount} correo(s) del remitente autorizado, pero no se pudo extraer un importe. Revisa el formato del mensaje.{subjects}";
            }
            else
            {
                StatusLabel.Text = $"Se analizaron {readResult.Candidates.Count} correo(s), pero ya estaban importados. No se repitieron movimientos.";
            }
            AppPasswordEntry.Text = string.Empty;
            if (!RememberSwitch.IsToggled) AppPasswordEntry.Placeholder = "Contraseña no guardada; escríbela al volver a consultar";
        }
        catch (OperationCanceledException)
        {
            StatusLabel.Text = "La consulta se canceló. No se guardó ningún movimiento.";
        }
        catch (Exception ex)
        {
            await DisplayAlert("No se pudo leer Gmail", ex.Message, "Aceptar");
            StatusLabel.Text = $"No se pudo completar la consulta de {account.Email}. Revisa la contraseña y los requisitos de Google.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RenderCandidates(IReadOnlyList<GmailTransactionCandidate> candidates)
    {
        CandidateListLayout.Children.Clear();
        EmptyLabel.IsVisible = candidates.Count == 0;
        foreach (var candidate in candidates)
        {
            var heading = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto } } };
            heading.Children.Add(new Label
            {
                Text = candidate.Subject,
                FontAttributes = FontAttributes.Bold,
                FontSize = 13,
                TextColor = (Color)Application.Current!.Resources["TextPrimary"]
            });
            var amount = new Label
            {
                Text = candidate.AmountText,
                FontAttributes = FontAttributes.Bold,
                FontSize = 14,
                TextColor = (Color)Application.Current!.Resources["Primary"]
            };
            Grid.SetColumn(amount, 1);
            heading.Children.Add(amount);

            var detail = new Label
            {
                Text = $"Remitente: {candidate.Sender}\nBuzón: {candidate.MailboxEmail}\n{candidate.Subtitle}",
                FontSize = 11,
                TextColor = (Color)Application.Current!.Resources["TextMuted"]
            };
            var useButton = new Button
            {
                Text = "Usar estos datos",
                FontSize = 12,
                HeightRequest = 42,
                BackgroundColor = (Color)Application.Current!.Resources["PrimaryLight"],
                TextColor = (Color)Application.Current!.Resources["Primary"],
                CornerRadius = 11
            };
            useButton.Clicked += async (_, _) => await OnUseCandidateAsync(candidate);
            var content = new VerticalStackLayout { Spacing = 7, Children = { heading, detail, useButton } };
            CandidateListLayout.Children.Add(new Border
            {
                BackgroundColor = (Color)Application.Current!.Resources["Surface"],
                Stroke = (Color)Application.Current!.Resources["Line"],
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) },
                Padding = 12,
                Content = content
            });
        }
    }

    private async Task OnUseCandidateAsync(GmailTransactionCandidate candidate)
    {
        var confirmed = await DisplayAlert(
            "Revisar movimiento",
            $"¿Quieres copiar estos datos al formulario?\n\n{candidate.Subject}\n{candidate.AmountText}\n{candidate.Type}\n{candidate.Category}\n{candidate.DateText}\nBuzón: {candidate.MailboxEmail}\nRemitente: {candidate.Sender}\n\nTodavía podrás corregirlos antes de guardarlos.",
            "Usar datos", "Cancelar");
        if (!confirmed) return;
        await _onSelected(candidate);
        await Navigation.PopModalAsync();
    }

    private async void OnOpenAppPasswordHelpClicked(object sender, EventArgs e)
    {
        var open = await DisplayAlert("Contraseña de aplicación",
            "Genera una contraseña de aplicación por separado para cada cuenta Gmail que MiBolsillo vaya a leer. Debes crearla desde esa misma cuenta de Google. No compartas el código ni uses tu contraseña habitual.",
            "Abrir Google", "Cancelar");
        if (!open) return;
        await Launcher.Default.OpenAsync("https://myaccount.google.com/apppasswords");
    }

    private static List<string> ParseSenderAddresses(string text) => text
        .Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    private static bool IsGmailAddress(string value) =>
        IsEmailAddress(value) && value.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsEmailAddress(string value)
    {
        try
        {
            var parsed = new MailAddress(value);
            return string.Equals(parsed.Address, value, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string NormalizePassword(string? value) => Regex.Replace(value ?? string.Empty, @"\s+", string.Empty);

    private async void OnCloseClicked(object sender, EventArgs e) => await Navigation.PopModalAsync();

    private void SetBusy(bool busy)
    {
        BusyIndicator.IsVisible = busy;
        BusyIndicator.IsRunning = busy;
        ConnectButton.IsEnabled = !busy;
        ConnectButton.Text = busy ? "Conectando con Gmail..." : "Autorizar y consultar esta cuenta";
    }
}
