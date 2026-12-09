using System.Globalization;

namespace MiBolsillo.Services;
public static class MoneyFormatter
{
    private static readonly CultureInfo MexicanCulture = CultureInfo.GetCultureInfo("es-MX");

    public static string Format(decimal amount, int decimals = 2)
    {
        var pattern = decimals <= 0 ? "#,##0" : "#,##0." + new string('0', Math.Clamp(decimals, 1, 4));
        return "$" + amount.ToString(pattern, MexicanCulture);
    }
}
