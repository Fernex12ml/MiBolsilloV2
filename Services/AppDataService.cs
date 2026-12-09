using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Storage;
using MiBolsillo.Models;
using SQLite;

namespace MiBolsillo.Services;
public sealed class AppDataService
{
    private const string LegacyStorageKey = "mibolsillo_app_data_v1";
    private const string DatabaseFilename = "mibolsillo.db3";
    private const int CurrentSchemaVersion = 1;

    private static readonly Lazy<AppDataService> LazyInstance = new(() => new AppDataService());
    public static AppDataService Instance => LazyInstance.Value;

    private readonly SQLiteConnection _database;
    private readonly object _sync = new();
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };

    public AppData Data { get; private set; }
    public string DatabasePath { get; }
    public bool IsInitialSetupCompleted { get; private set; }

    private AppDataService()
    {
        DatabasePath = Path.Combine(FileSystem.AppDataDirectory, DatabaseFilename);
        Directory.CreateDirectory(FileSystem.AppDataDirectory);
        _database = new SQLiteConnection(
            DatabasePath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);

        _database.CreateTable<MovementRow>();
        _database.CreateTable<CategoryRow>();
        _database.CreateTable<AppSettingsRow>();
        _database.CreateTable<GmailAccountRow>();
        _database.CreateTable<DatabaseMetadataRow>();
        _database.CreateTable<OnboardingStateRow>();

        var metadata = _database.Table<DatabaseMetadataRow>().FirstOrDefault(x => x.Id == 1);
        if (metadata is null)
        {
            Data = LoadLegacyPreferences() ?? CreateInitialData();
            NormalizeData();
            RestoreInitialSetupState();
            SaveToDatabase();

            try { Preferences.Default.Remove(LegacyStorageKey); } catch { }
        }
        else
        {
            Data = LoadFromDatabase();
            NormalizeData();
            RestoreInitialSetupState();
            if (metadata.SchemaVersion < CurrentSchemaVersion ||
                _database.Table<OnboardingStateRow>().FirstOrDefault(x => x.Id == 1) is null)
                SaveToDatabase();
        }
    }

    private void RestoreInitialSetupState()
    {
        var savedState = _database.Table<OnboardingStateRow>().FirstOrDefault(x => x.Id == 1);

        IsInitialSetupCompleted = savedState?.IsCompleted
            ?? (Data.MonthlyBudget > 0 || Data.Movements.Count > 0);
    }

    public void CompleteInitialSetup()
    {
        IsInitialSetupCompleted = true;
        _database.InsertOrReplace(new OnboardingStateRow { Id = 1, IsCompleted = true });
    }

    private static AppData CreateInitialData() => new()
    {
        Categories = CreateDefaultCategories(),
        Movements = new List<MoneyMovement>(),
        Settings = new AppSettings()
    };

    private AppData? LoadLegacyPreferences()
    {
        try
        {
            var json = Preferences.Default.Get(LegacyStorageKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonSerializer.Deserialize<AppData>(json, _jsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private AppData LoadFromDatabase()
    {
        var settingsRow = _database.Table<AppSettingsRow>().FirstOrDefault(x => x.Id == 1);
        var data = new AppData
        {
            MonthlyBudget = ParseDecimal(settingsRow?.MonthlyBudget),
            Categories = _database.Table<CategoryRow>().ToList().Select(row => new BudgetCategory
            {
                Id = row.Id,
                Name = row.Name,
                MonthlyLimit = ParseDecimal(row.MonthlyLimit),
                Icon = row.Icon
            }).ToList(),
            Movements = _database.Table<MovementRow>().ToList().Select(row => new MoneyMovement
            {
                Id = row.Id,
                Title = row.Title,
                Amount = ParseDecimal(row.Amount),
                CategoryId = row.CategoryId,
                Date = ParseDate(row.DateValue),
                IsIncome = row.IsIncome,
                Note = row.Note,
                SourceMessageId = row.SourceMessageId
            }).ToList(),
            Settings = new AppSettings
            {
                StudentName = settingsRow?.StudentName ?? "Estudiante",
                Career = settingsRow?.Career ?? "Carrera · Semestre",
                Semester = settingsRow?.Semester ?? "1.er semestre",
                AlertNearLimit = settingsRow?.AlertNearLimit ?? true,
                AlertThresholdPercent = settingsRow?.AlertThresholdPercent ?? 80,
                DailyReminder = settingsRow?.DailyReminder ?? false,
                GmailAccountsInitialized = settingsRow?.GmailAccountsInitialized ?? false,
                GmailAccounts = _database.Table<GmailAccountRow>().ToList().Select(row => new GmailAccountProfile
                {
                    Id = row.Id,
                    Email = row.Email,
                    AllowedSenders = DeserializeSenders(row.AllowedSendersJson)
                }).ToList()
            }
        };

        return data;
    }

    private static List<string> DeserializeSenders(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private void NormalizeData()
    {
        Data.Categories ??= new List<BudgetCategory>();
        Data.Movements ??= new List<MoneyMovement>();
        Data.Settings ??= new AppSettings();
        Data.Settings.GmailAccounts ??= new List<GmailAccountProfile>();

        if (Data.Categories.Count == 0)
            Data.Categories = CreateDefaultCategories();

        foreach (var account in Data.Settings.GmailAccounts)
            account.AllowedSenders ??= new List<string>();
    }

    private static List<BudgetCategory> CreateDefaultCategories() => new()
    {
        new() { Name = "Comida", Icon = "🍽", MonthlyLimit = 0 },
        new() { Name = "Transporte", Icon = "🚌", MonthlyLimit = 0 },
        new() { Name = "Escuela", Icon = "📚", MonthlyLimit = 0 },
        new() { Name = "Ocio", Icon = "★", MonthlyLimit = 0 },
        new() { Name = "Otros", Icon = "●", MonthlyLimit = 0 }
    };

    public void Save()
    {
        NormalizeData();
        SaveToDatabase();
    }

    private void SaveToDatabase()
    {
        lock (_sync)
        {
            _database.RunInTransaction(() =>
            {
                _database.DeleteAll<MovementRow>();
                _database.DeleteAll<CategoryRow>();
                _database.DeleteAll<GmailAccountRow>();

                foreach (var movement in Data.Movements)
                {
                    _database.InsertOrReplace(new MovementRow
                    {
                        Id = movement.Id,
                        Title = movement.Title ?? string.Empty,
                        Amount = movement.Amount.ToString(CultureInfo.InvariantCulture),
                        CategoryId = movement.CategoryId ?? string.Empty,
                        DateValue = movement.Date.ToString("O", CultureInfo.InvariantCulture),
                        IsIncome = movement.IsIncome,
                        Note = movement.Note ?? string.Empty,
                        SourceMessageId = movement.SourceMessageId
                    });
                }

                foreach (var category in Data.Categories)
                {
                    _database.InsertOrReplace(new CategoryRow
                    {
                        Id = category.Id,
                        Name = category.Name ?? string.Empty,
                        MonthlyLimit = category.MonthlyLimit.ToString(CultureInfo.InvariantCulture),
                        Icon = category.Icon ?? "●"
                    });
                }

                foreach (var account in Data.Settings.GmailAccounts)
                {
                    _database.InsertOrReplace(new GmailAccountRow
                    {
                        Id = account.Id,
                        Email = account.Email ?? string.Empty,
                        AllowedSendersJson = JsonSerializer.Serialize(account.AllowedSenders ?? new List<string>())
                    });
                }

                var settings = Data.Settings;
                _database.InsertOrReplace(new AppSettingsRow
                {
                    Id = 1,
                    MonthlyBudget = Data.MonthlyBudget.ToString(CultureInfo.InvariantCulture),
                    StudentName = settings.StudentName ?? "Estudiante",
                    Career = settings.Career ?? "Carrera · Semestre",
                    Semester = settings.Semester ?? "1.er semestre",
                    AlertNearLimit = settings.AlertNearLimit,
                    AlertThresholdPercent = settings.AlertThresholdPercent,
                    DailyReminder = settings.DailyReminder,
                    GmailAccountsInitialized = settings.GmailAccountsInitialized
                });

                _database.InsertOrReplace(new OnboardingStateRow
                {
                    Id = 1,
                    IsCompleted = IsInitialSetupCompleted
                });

                _database.InsertOrReplace(new DatabaseMetadataRow
                {
                    Id = 1,
                    SchemaVersion = CurrentSchemaVersion
                });
            });
        }
    }

    private static decimal ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var result) ? result : 0m;

    private static DateTime ParseDate(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var result)
            ? result
            : DateTime.Today;

    public decimal ExpensesThisMonth => Data.Movements
        .Where(x => !x.IsIncome && IsCurrentMonth(x.Date)).Sum(x => x.Amount);

    public decimal IncomeThisMonth => Data.Movements
        .Where(x => x.IsIncome && IsCurrentMonth(x.Date)).Sum(x => x.Amount);

    public decimal BalanceThisMonth => IncomeThisMonth - ExpensesThisMonth;
    public decimal AvailableThisMonth => Data.MonthlyBudget - ExpensesThisMonth;

    public bool IsCurrentMonth(DateTime date) => date.Month == DateTime.Today.Month && date.Year == DateTime.Today.Year;

    public decimal SpentForCategory(string categoryId) => Data.Movements
        .Where(x => !x.IsIncome && x.CategoryId == categoryId && IsCurrentMonth(x.Date))
        .Sum(x => x.Amount);

    public string GetCategoryName(string id) => Data.Categories.FirstOrDefault(c => c.Id == id)?.Name ?? "Sin categoría";
    public string GetCategoryIcon(string id) => Data.Categories.FirstOrDefault(c => c.Id == id)?.Icon ?? "●";

    public List<MoneyMovement> GetMovements(string? filter = null, string? search = null)
    {
        IEnumerable<MoneyMovement> query = Data.Movements.OrderByDescending(x => x.Date);
        if (filter == "Gastos") query = query.Where(x => !x.IsIncome);
        if (filter == "Ingresos") query = query.Where(x => x.IsIncome);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || GetCategoryName(x.CategoryId).Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.Note.Contains(term, StringComparison.OrdinalIgnoreCase));
        }
        return query.Select(CloneForDisplay).ToList();
    }

    private MoneyMovement CloneForDisplay(MoneyMovement item) => new()
    {
        Id = item.Id,
        Title = item.Title,
        Amount = item.Amount,
        CategoryId = item.CategoryId,
        Date = item.Date,
        IsIncome = item.IsIncome,
        Note = item.Note,
        SourceMessageId = item.SourceMessageId,
        CategoryName = GetCategoryName(item.CategoryId),
        CategoryIcon = GetCategoryIcon(item.CategoryId)
    };

    public MoneyMovement? FindMovement(string id) => Data.Movements.FirstOrDefault(x => x.Id == id);

    public void AddMovement(MoneyMovement movement)
    {
        if (string.IsNullOrWhiteSpace(movement.Title)) movement.Title = movement.IsIncome ? "Ingreso" : "Gasto";
        Data.Movements.Add(movement);
        CompleteInitialSetup();
        Save();
    }

    public void UpdateMovement(MoneyMovement movement)
    {
        var index = Data.Movements.FindIndex(x => x.Id == movement.Id);
        if (index >= 0) Data.Movements[index] = movement;
        Save();
    }

    public void DeleteMovement(string id)
    {
        Data.Movements.RemoveAll(x => x.Id == id);
        Save();
    }

    public void UpsertCategory(BudgetCategory category)
    {
        var existing = Data.Categories.FirstOrDefault(x => x.Id == category.Id);
        if (existing is null) Data.Categories.Add(category);
        else
        {
            existing.Name = category.Name;
            existing.MonthlyLimit = category.MonthlyLimit;
            existing.Icon = category.Icon;
        }
        Save();
    }

    public void DeleteCategory(string id)
    {
        if (Data.Movements.Any(x => x.CategoryId == id))
            throw new InvalidOperationException("No puedes eliminar una categoría que tiene movimientos registrados.");
        Data.Categories.RemoveAll(x => x.Id == id);
        Save();
    }

    public void SetMonthlyBudget(decimal amount, IDictionary<string, decimal>? limits = null)
    {
        Data.MonthlyBudget = amount;
        if (amount > 0) CompleteInitialSetup();
        if (limits is not null)
            foreach (var category in Data.Categories)
                if (limits.TryGetValue(category.Id, out var value)) category.MonthlyLimit = value;
        Save();
    }

    public void Reset()
    {
        Data = CreateInitialData();
        IsInitialSetupCompleted = false;
        Save();
    }

    public string ExportCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Fecha,Tipo,Nombre,Categoria,Monto,Nota");
        foreach (var item in Data.Movements.OrderBy(x => x.Date))
        {
            static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
            sb.AppendLine(string.Join(",", new[]
            {
                item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                item.IsIncome ? "Ingreso" : "Gasto", Csv(item.Title), Csv(GetCategoryName(item.CategoryId)),
                item.Amount.ToString(CultureInfo.InvariantCulture), Csv(item.Note)
            }));
        }
        return sb.ToString();
    }

    [Table("movements")]
    public sealed class MovementRow
    {
        [PrimaryKey] public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Amount { get; set; } = "0";
        public string CategoryId { get; set; } = string.Empty;
        public string DateValue { get; set; } = string.Empty;
        public bool IsIncome { get; set; }
        public string Note { get; set; } = string.Empty;
        public string? SourceMessageId { get; set; }
    }

    [Table("categories")]
    public sealed class CategoryRow
    {
        [PrimaryKey] public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string MonthlyLimit { get; set; } = "0";
        public string Icon { get; set; } = "●";
    }

    [Table("app_settings")]
    public sealed class AppSettingsRow
    {
        [PrimaryKey] public int Id { get; set; }
        public string MonthlyBudget { get; set; } = "0";
        public string StudentName { get; set; } = "Estudiante";
        public string Career { get; set; } = "Carrera · Semestre";
        public string Semester { get; set; } = "1.er semestre";
        public bool AlertNearLimit { get; set; }
        public int AlertThresholdPercent { get; set; }
        public bool DailyReminder { get; set; }
        public bool GmailAccountsInitialized { get; set; }
    }

    [Table("gmail_accounts")]
    public sealed class GmailAccountRow
    {
        [PrimaryKey] public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string AllowedSendersJson { get; set; } = "[]";
    }

    [Table("onboarding_state")]
    public sealed class OnboardingStateRow
    {
        [PrimaryKey] public int Id { get; set; }
        public bool IsCompleted { get; set; }
    }

    [Table("database_metadata")]
    public sealed class DatabaseMetadataRow
    {
        [PrimaryKey] public int Id { get; set; }
        public int SchemaVersion { get; set; }
    }
}
