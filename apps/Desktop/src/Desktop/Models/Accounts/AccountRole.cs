namespace Desktop.Models.Accounts;

internal sealed record AccountRole(string Value, string Name)
{
    public const string Administrator = "Administrator";
    public const string Chef = "Chef";
    public const string Manager = "Manager";

    public static IReadOnlyList<AccountRole> All { get; } =
    [
        new(Chef, "Шеф-повар"),
        new(Manager, "Менеджер"),
        new(Administrator, "Администратор")
    ];

    public static string GetName(string value) => All.FirstOrDefault(role => role.Value == value)?.Name ?? value;
}
