using System.Globalization;
using MiBolsillo.Services;

namespace MiBolsillo.Models;
public class MoneyMovement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.Today;
    public bool IsIncome { get; set; }
    public string Note { get; set; } = string.Empty;
    public string? SourceMessageId { get; set; }

    public string SignedAmount => $"{(IsIncome ? "+" : "−")}{MoneyFormatter.Format(Amount, 2)}";
    public string DirectionLabel => IsIncome ? "Recibiste" : "Enviamos";
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryIcon { get; set; } = "●";
    public string Subtitle => $"{DirectionLabel} · {CategoryName} · {ShortDate}";
    public string ShortDate => Date.Date == DateTime.Today ? "Hoy" : Date.ToString("dd MMM", CultureInfo.GetCultureInfo("es-MX"));
    public string Kind => IsIncome ? "Ingreso" : "Gasto";
}

