using System.Globalization;
using Microsoft.Extensions.Logging;

namespace MiBolsillo;

public static class MauiProgram
{
    private static bool _sqliteProviderInitialized;

    public static MauiApp CreateMauiApp()
    {
        var mexicanCulture = CultureInfo.GetCultureInfo("es-MX");
        CultureInfo.DefaultThreadCurrentCulture = mexicanCulture;
        CultureInfo.DefaultThreadCurrentUICulture = mexicanCulture;

        if (!_sqliteProviderInitialized)
        {
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
            _sqliteProviderInitialized = true;
        }

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
