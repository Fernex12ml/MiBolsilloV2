using System.Net;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using MiBolsillo.Models;

namespace MiBolsillo.Services;
public sealed class GmailImapService
{
    private const string ImapHost = "imap.gmail.com";
    private const int ImapPort = 993;
    private const int MaxMessagesToInspect = 120;

    private static readonly Regex HtmlTags = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex WhiteSpace = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex AmountRegex = new(
        @"(?i)(?<sign>[+-])?\s*(?:MXN\s*|MX\$\s*|\$\s*)(?<signAfterCurrency>[+-])?\s*(?<amount>\d{1,3}(?:,\d{3})*(?:\.\d{1,2})?|\d+(?:\.\d{1,2})?)(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SuffixCurrencyRegex = new(
        @"(?i)(?<sign>[+-])?\s*(?<amount>\d{1,3}(?:,\d{3})*(?:\.\d{1,2})?|\d+\.\d{2})\s*(?:MXN|MX\$)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PlainAmountRegex = new(
        @"(?i)(?:monto|importe|cantidad|total|compra|cargo|pago|retiro|dep[oó]sito|abono|recibiste|enviamos)\s*(?:es|de|por)?\s*(?<sign>[+-])?\s*(?:MXN\s*)?(?:\$\s*(?<signAfterCurrency>[+-])?\s*)?(?<amount>\d{1,3}(?:,\d{3})*(?:\.\d{1,2})?|\d+\.\d{2})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex IncomeRegex = new(
        @"(?i)\brecibiste\b|\brecibimos\b|dep[oó]sito|abono|transferencia recibida|transferencia a tu favor|reembolso|devoluci[oó]n|n[oó]mina|ingreso recibido|pago recibido|received|credited|deposit",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ExpenseRegex = new(
        @"(?i)\benviamos\b|\benvi[oó]\b|\bretiraste\b|compra|cargo|pago realizado|pago aprobado|retiro|transferencia enviada|consumo|operaci[oó]n con tarjeta|purchase|charged|withdrawal|debit|payment",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex TypeFieldRegex = new(
        @"(?im)^\s*Tipo\s*[:=]\s*(?<type>Ingreso|Gasto|Dep[oó]sito|Abono|Cargo|Compra|Pago|Retiro)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex ConceptFieldRegex = new(
        @"(?im)^\s*(?:Concepto|Comercio|Descripci[oó]n)\s*[:=]\s*(?<value>[^\r\n]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CategoryFieldRegex = new(
        @"(?im)^\s*Categor[ií]a\s*[:=]\s*(?<value>[^\r\n]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex DateFieldRegex = new(
        @"(?im)^\s*Fecha\s*[:=]\s*(?<value>\d{1,4}[/-]\d{1,2}[/-]\d{1,4})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<GmailReadResult> ReadRecentTransactionsAsync(
        string email,
        string appPassword,
        IEnumerable<string> allowedSenders,
        CancellationToken cancellationToken = default)
    {
        email = (email ?? string.Empty).Trim();
        if (!Regex.IsMatch(email, @"^[^\s@]+@gmail\.com$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Escribe una dirección Gmail válida para el buzón que recibirá los avisos.");

        var senders = (allowedSenders ?? Array.Empty<string>())
            .Select(x => (x ?? string.Empty).Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (senders.Count == 0)
            throw new InvalidOperationException("Agrega al menos un correo remitente autorizado antes de consultar esta bandeja.");
        if (senders.Any(x => !Regex.IsMatch(x, @"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.CultureInvariant)))
            throw new InvalidOperationException("La lista contiene un correo remitente no válido.");

        var normalizedPassword = Regex.Replace(appPassword ?? string.Empty, @"\s+", string.Empty);
        if (normalizedPassword.Length < 16)
            throw new InvalidOperationException("Escribe la contraseña de aplicación de Gmail de 16 caracteres. No uses la contraseña normal de Google.");

        using var client = new ImapClient();
        client.Timeout = 30000;

#if ANDROID
        client.CheckCertificateRevocation = false;
#endif

        try
        {
            await client.ConnectAsync(ImapHost, ImapPort, SecureSocketOptions.SslOnConnect, cancellationToken);
            await client.AuthenticateAsync(email, normalizedPassword, cancellationToken);

            var inbox = client.Inbox;
            IMailFolder searchFolder = inbox;
            try
            {
                var allMail = client.GetFolder(SpecialFolder.All);
                if (allMail is not null)
                    searchFolder = allMail;
                await searchFolder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                searchFolder = inbox;
                await searchFolder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            }

            var uidSet = new HashSet<UniqueId>();
            foreach (var sender in senders)
            {
                var matches = await searchFolder.SearchAsync(SearchQuery.FromContains(sender), cancellationToken);
                foreach (var uid in matches) uidSet.Add(uid);
            }

            var recentUids = uidSet.OrderByDescending(x => x.Id).Take(MaxMessagesToInspect).ToList();
            var candidates = new List<GmailTransactionCandidate>();
            var authorizedCount = 0;
            var recentSubjects = new List<string>();

            foreach (var uid in recentUids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var message = await searchFolder.GetMessageAsync(uid, cancellationToken);
                var isAuthorized = message.From.Mailboxes.Any(x =>
                    senders.Contains(x.Address, StringComparer.OrdinalIgnoreCase));
                if (!isAuthorized)
                    continue;

                authorizedCount++;
                var subject = WebUtility.HtmlDecode(message.Subject ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(subject) && recentSubjects.Count < 5 &&
                    !recentSubjects.Contains(subject, StringComparer.OrdinalIgnoreCase))
                    recentSubjects.Add(subject);

                var candidate = TryParseMessage(message, $"{email}:{uid.Id}", email, senders);
                if (candidate is not null)
                    candidates.Add(candidate);
            }

            await client.DisconnectAsync(true, cancellationToken);
            return new GmailReadResult
            {
                SearchMatchCount = uidSet.Count,
                AuthorizedMessageCount = authorizedCount,
                Candidates = candidates.OrderByDescending(x => x.Date).ToList(),
                RecentSubjects = recentSubjects
            };
        }
        catch (MailKit.Security.AuthenticationException)
        {
            throw new InvalidOperationException(
                "Gmail rechazó el acceso. Comprueba que sea una contraseña de aplicación válida y que la cuenta tenga activada la verificación en dos pasos. No uses la contraseña habitual de Gmail.");
        }
        catch (MailKit.Net.Imap.ImapCommandException ex)
        {
            throw new InvalidOperationException(
                "Gmail no permitió consultar la bandeja. Verifica que la cuenta pueda usar contraseñas de aplicación y vuelve a intentarlo.", ex);
        }
    }

    private static GmailTransactionCandidate? TryParseMessage(
        MimeMessage message,
        string uidFallback,
        string mailboxEmail,
        IReadOnlyCollection<string> allowedSenders)
    {
        var authorizedMailbox = message.From.Mailboxes.FirstOrDefault(x =>
            allowedSenders.Contains(x.Address, StringComparer.OrdinalIgnoreCase));

        if (authorizedMailbox is null)
            return null;
        var senderAddress = authorizedMailbox.Address;

        var subject = WebUtility.HtmlDecode(message.Subject ?? string.Empty).Trim();
        var sender = senderAddress;
        var body = !string.IsNullOrWhiteSpace(message.TextBody)
            ? message.TextBody
            : HtmlTags.Replace(message.HtmlBody ?? string.Empty, " ");
        body = WebUtility.HtmlDecode(body);
        var combined = WhiteSpace.Replace($"{subject} {sender} {body}", " ").Trim();

        if (combined.Length == 0)
            return null;

        var amount = ExtractAmount(combined, out var hasExplicitSign, out var isNegativeAmount, out var isPositiveAmount);
        if (amount is null || amount <= 0)
            return null;

        var typeMatch = TypeFieldRegex.Match(body);
        var explicitType = typeMatch.Success ? typeMatch.Groups["type"].Value : string.Empty;

        bool isIncome;
        if (isNegativeAmount)
            isIncome = false;
        else if (isPositiveAmount)
            isIncome = true;
        else if (IncomeRegex.IsMatch(combined) && !ExpenseRegex.IsMatch(combined))
            isIncome = true;
        else if (ExpenseRegex.IsMatch(combined) && !IncomeRegex.IsMatch(combined))
            isIncome = false;
        else if (!string.IsNullOrWhiteSpace(explicitType))
            isIncome = Regex.IsMatch(explicitType, @"(?i)^Ingreso$|Dep[oó]sito|Abono|Recibiste");
        else
 
            isIncome = !hasExplicitSign || isPositiveAmount;

        var categoryMatch = CategoryFieldRegex.Match(body);
        var category = categoryMatch.Success
            ? NormalizeCategory(categoryMatch.Groups["value"].Value)
            : ClassifyCategory(combined, isIncome);

        var date = message.Date == DateTimeOffset.MinValue ? DateTime.Now : message.Date.LocalDateTime;
        var dateMatch = DateFieldRegex.Match(body);
        if (dateMatch.Success && TryParseBankDate(dateMatch.Groups["value"].Value, out var parsedDate))
            date = parsedDate;

        var conceptMatch = ConceptFieldRegex.Match(body);
        var title = conceptMatch.Success
            ? conceptMatch.Groups["value"].Value.Trim()
            : (string.IsNullOrWhiteSpace(subject) ? "Movimiento detectado en Gmail" : subject);
        if (title.Length > 90) title = title[..90];

        return new GmailTransactionCandidate
        {
            MessageId = $"{mailboxEmail.ToLowerInvariant()}|{(string.IsNullOrWhiteSpace(message.MessageId) ? uidFallback : message.MessageId)}",
            Subject = title,
            Sender = sender,
            MailboxEmail = mailboxEmail,
            Amount = amount.Value,
            Date = date,
            IsIncome = isIncome,
            Category = category
        };
    }

    private static bool TryParseBankDate(string value, out DateTime date)
    {
        var formats = new[] { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "yyyy-MM-dd", "yyyy/MM/dd" };
        return DateTime.TryParseExact(value.Trim(), formats,
            System.Globalization.CultureInfo.GetCultureInfo("es-MX"),
            System.Globalization.DateTimeStyles.AssumeLocal, out date);
    }

    private static string NormalizeCategory(string value)
    {
        var normalized = value.Trim().TrimEnd('.', ';', ',');
        if (Regex.IsMatch(normalized, @"(?i)^comida$|alimentaci[oó]n")) return "Comida";
        if (Regex.IsMatch(normalized, @"(?i)^transporte$|movilidad")) return "Transporte";
        if (Regex.IsMatch(normalized, @"(?i)^escuela$|educaci[oó]n")) return "Escuela";
        if (Regex.IsMatch(normalized, @"(?i)^ocio$|entretenimiento")) return "Ocio";
        return "Otros";
    }

    private static decimal? ExtractAmount(
        string text,
        out bool hasExplicitSign,
        out bool isNegative,
        out bool isPositive)
    {
        hasExplicitSign = false;
        isNegative = false;
        isPositive = false;

        var matches = AmountRegex.Matches(text).Cast<Match>().ToList();
        if (matches.Count == 0)
            matches = SuffixCurrencyRegex.Matches(text).Cast<Match>().ToList();
        if (matches.Count == 0)
            matches = PlainAmountRegex.Matches(text).Cast<Match>().ToList();
        if (matches.Count == 0) return null;

        var selected = matches
            .Select(m => new
            {
                Match = m,
                Score = ScoreAmountContext(text, m.Index, m.Length)
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Match.Index)
            .First().Match;

        var sign = selected.Groups["sign"].Value;
        if (string.IsNullOrEmpty(sign))
            sign = selected.Groups["signAfterCurrency"].Value;
        hasExplicitSign = sign == "-" || sign == "+";
        isNegative = sign == "-";
        isPositive = sign == "+";

        var raw = selected.Groups["amount"].Value.Replace(",", string.Empty);
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static int ScoreAmountContext(string text, int index, int length)
    {
        var start = Math.Max(0, index - 90);
        var end = Math.Min(text.Length, index + length + 45);
        var before = text[start..index];
        var after = text[(index + length)..end];
        var score = 0;
        var transactionPattern = @"(?i)monto|importe|compra|cargo|pago|retiro|dep[oó]sito|abono|transferencia|recibiste|enviamos|total de la operaci[oó]n";
        var transactionMatches = Regex.Matches(before, transactionPattern);
        if (transactionMatches.Count > 0)
        {
            var last = transactionMatches[^1];
            var distance = before.Length - (last.Index + last.Length);
            score += Math.Max(1, 9 - (distance / 12));
        }

        var balanceMatches = Regex.Matches(before, @"(?i)saldo disponible|saldo actual|saldo anterior|l[ií]mite de cr[eé]dito");
        if (balanceMatches.Count > 0)
        {
            var lastBalance = balanceMatches[^1];
            var distance = before.Length - (lastBalance.Index + lastBalance.Length);
            if (distance < 45) score -= 10;
        }
        if (Regex.IsMatch(after, @"(?i)^.{0,20}(?:de la compra|por la operaci[oó]n)")) score += 2;
        return score;
    }

    private static string ClassifyCategory(string text, bool income)
    {
        if (income) return "Otros";
        if (Regex.IsMatch(text, @"(?i)restaurante|caf[eé]|comida|supermercado|tienda de autoservicio|alimentos|walmart|soriana|oxxo")) return "Comida";
        if (Regex.IsMatch(text, @"(?i)gasolina|combustible|uber|didi|taxi|transporte|autob[uú]s|cam[ií]on")) return "Transporte";
        if (Regex.IsMatch(text, @"(?i)escuela|universidad|colegiatura|libro|papeler[ií]a|inscripci[oó]n|copias")) return "Escuela";
        if (Regex.IsMatch(text, @"(?i)cine|netflix|spotify|juego|entretenimiento|concierto|ocio")) return "Ocio";
        return "Otros";
    }
}
