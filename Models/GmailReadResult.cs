namespace MiBolsillo.Models;
public sealed class GmailReadResult
{
    public int SearchMatchCount { get; set; }
    public int AuthorizedMessageCount { get; set; }
    public IReadOnlyList<GmailTransactionCandidate> Candidates { get; set; } = Array.Empty<GmailTransactionCandidate>();
    public IReadOnlyList<string> RecentSubjects { get; set; } = Array.Empty<string>();
}
