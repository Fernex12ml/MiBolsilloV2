namespace MiBolsillo.Models;
public class BudgetCategory
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyLimit { get; set; }
    public string Icon { get; set; } = "●";
}
