namespace MiBolsillo.Models;
public class AppSettings
{
    public string StudentName { get; set; } = "Estudiante";
    public string Career { get; set; } = "Carrera · Semestre";
    public string Semester { get; set; } = "1.er semestre";
    public bool AlertNearLimit { get; set; } = true;
    public int AlertThresholdPercent { get; set; } = 80;
    public bool DailyReminder { get; set; }
    public List<GmailAccountProfile> GmailAccounts { get; set; } = new();
    public bool GmailAccountsInitialized { get; set; }
}
