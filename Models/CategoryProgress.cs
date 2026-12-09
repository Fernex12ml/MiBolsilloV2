using MiBolsillo.Services;

namespace MiBolsillo.Models;
public class CategoryProgress
{
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "●";
    public decimal Spent { get; set; }
    public decimal Limit { get; set; }
    public double Progress { get; set; }
    public string AmountText => $"{MoneyFormatter.Format(Spent, 0)} de {MoneyFormatter.Format(Limit, 0)}";
    public string PercentText => $"{Progress:P0} usado";
    public string RemainingText => $"Quedan {MoneyFormatter.Format(Math.Max(0, Limit - Spent), 0)}";
}
