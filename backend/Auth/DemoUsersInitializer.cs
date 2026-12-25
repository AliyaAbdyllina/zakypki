using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public static class DemoUsersInitializer
{
    public static readonly string[] Logins =
        ["supply.employee", "supply.manager", "purchasing.specialist.1", "purchasing.specialist.2"];

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var users = await db.Users.Where(x => Logins.Contains(x.Login)).ToArrayAsync();
        if (users.Length != Logins.Length) throw new InvalidOperationException("Не найдены демонстрационные пользователи миграции ЛР10.");
        foreach (var user in users)
        {
            var password = configuration[$"DemoUsers:{user.Login}:Password"];
            if (password is null || password.Length is < 12 or > 128)
                throw new InvalidOperationException("Задайте локальные пароли DemoUsers длиной 12–128 символов.");
            var matches = false;
            try { matches = hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Success; }
            catch (FormatException) { /* Заглушка заменяется стандартным hash. */ }
            if (!matches) user.PasswordHash = hasher.HashPassword(user, password);
        }
        // Одна транзакция SaveChanges: заявки, роли, ID и остальные записи не изменяются.
        await db.SaveChangesAsync();
        Console.WriteLine("Демонстрационные пароли инициализированы: 4 пользователя; значения не выводятся.");
    }
}
