namespace MiBolsillo.Models;
public class AppData
{
    public decimal MonthlyBudget { get; set; }
    public List<BudgetCategory> Categories { get; set; } = new();
    public List<MoneyMovement> Movements { get; set; } = new();
    public AppSettings Settings { get; set; } = new();
}
