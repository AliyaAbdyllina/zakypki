namespace backend.Models;

public static class UserRoles
{
    public const string SupplyEmployee = "SupplyEmployee";
    public const string SupplyManager = "SupplyManager";
    public const string PurchasingSpecialist = "PurchasingSpecialist";
}

public sealed class User
{
    public required int Id { get; init; }
    public required string Login { get; init; }
    public required string FullName { get; init; }
    public required string PasswordHash { get; init; }
    public required string Role { get; init; }
}
