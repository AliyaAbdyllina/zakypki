using backend.Models;

namespace backend.Data;

/// <summary>
/// Локальные тестовые записи для ЛР8. Это не производственный справочник.
/// </summary>
public static class InMemoryReferenceData
{
    private static readonly IReadOnlyDictionary<int, Material> MaterialsById =
        new Dictionary<int, Material>
        {
            [1] = new() { Id = 1, Name = "Лист стальной" },
            [2] = new() { Id = 2, Name = "Лист алюминиевый" },
        };

    private static readonly IReadOnlyDictionary<int, User> UsersById =
        new Dictionary<int, User>
        {
            [1] = new() { Id = 1, FullName = "Сотрудник отдела снабжения", Role = UserRoles.SupplyEmployee },
            [2] = new() { Id = 2, FullName = "Руководитель отдела снабжения", Role = UserRoles.SupplyManager },
            [5] = new() { Id = 5, FullName = "Специалист по закупкам 1", Role = UserRoles.PurchasingSpecialist },
            [6] = new() { Id = 6, FullName = "Специалист по закупкам 2", Role = UserRoles.PurchasingSpecialist },
        };

    public static bool TryGetMaterial(int id, out Material material) => MaterialsById.TryGetValue(id, out material!);

    public static bool TryGetUser(int id, out User user) => UsersById.TryGetValue(id, out user!);
}
