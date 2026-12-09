using MiBolsillo.Services;

namespace MiBolsillo.Models;
public sealed class GmailTransactionCandidate
{
    public string MessageId { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Sender { get; set; } = string.Empty;
    public string MailboxEmail { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public bool IsIncome { get; set; }
    public string Category { get; set; } = "Otros";
    public string Type => IsIncome ? "Ingreso" : "Gasto";
    public string DirectionLabel => IsIncome ? "Recibiste" : "Enviamos";
    public string DateText => Date.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.GetCultureInfo("es-MX"));
    public string AmountText => $"{(IsIncome ? "+" : "−")}{MoneyFormatter.Format(Amount, 2)}";
    public string Subtitle => $"{DirectionLabel} · {Type} · {Category} · {DateText}";
    public string Note => $"Detectado en {MailboxEmail} desde Gmail ({Sender}). Revisar contra el correo original.";
}
