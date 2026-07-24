namespace MSG.BlazorApp.Contracts.Permissions;

public static class AppFeatures
{
    public const string ItemCategories = "ItemCategories";
    public const string Items          = "Items";
    public const string Currencies     = "Currencies";
    public const string Languages      = "Languages";
    public const string Users          = "Users";
    public const string Roles          = "Roles";
    public const string AuditLog       = "AuditLog";
    public const string SystemLog = "SystemLog";
    public const string BackgroundJobs = "BackgroundJobs";
    public const string Countries = "Countries";
    public const string Provinces = "Provinces";
    public const string Cities = "Cities";
    public const string LinkedIn = "LinkedIn";
    public const string Posts = "Posts";

    public static class Actions
    {
        public const string View   = "View";
        public const string Add    = "Add";
        public const string Edit   = "Edit";
        public const string Delete = "Delete";

        public static readonly IReadOnlyList<string> All = [View, Add, Edit, Delete];
    }

    public static readonly IReadOnlyDictionary<string, string[]> Groups =
        new Dictionary<string, string[]>
        {
            ["Catalog"] = [ItemCategories, Items],
            ["Georeferences"] = [Countries, Provinces, Cities],
            ["Admin"]   = [Users, Roles, Currencies, Languages, AuditLog, SystemLog, BackgroundJobs],
            ["Social"] = [LinkedIn],
            ["Content"] = [Posts]
        };

    public static readonly IReadOnlyList<string> All =
        Groups.Values.SelectMany(v => v).ToList();

    public static string Permission(string feature, string action) => $"{feature}.{action}";
}
