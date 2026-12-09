namespace MiBolsillo.Models;
public sealed class GmailAccountProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Email { get; set; } = string.Empty;
    public List<string> AllowedSenders { get; set; } = new();

    public string SendersDisplay => string.Join(", ", AllowedSenders ?? new List<string>());
}
