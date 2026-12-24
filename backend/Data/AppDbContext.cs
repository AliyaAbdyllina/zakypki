using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RequestStatus> Statuses => Set<RequestStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>("purchase_request_number_seq").StartsAt(5).HasMin(1);

        var roles = modelBuilder.Entity<Role>();
        roles.ToTable("roles", table => table.HasCheckConstraint("roles_code_check",
            "code IN ('SupplyEmployee', 'PurchasingSpecialist', 'SupplyManager')"));
        roles.HasKey(x => x.Code).HasName("roles_pkey");
        roles.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(20)").HasMaxLength(20).IsRequired();
        roles.HasData(new[] { UserRoles.SupplyEmployee, UserRoles.PurchasingSpecialist, UserRoles.SupplyManager }
            .Select(code => new Role { Code = code }));

        var statuses = modelBuilder.Entity<RequestStatus>();
        statuses.ToTable("statuses", table => table.HasCheckConstraint("statuses_code_check",
            "code IN ('New', 'InProgress', 'Closed', 'Cancelled')"));
        statuses.HasKey(x => x.Code).HasName("statuses_pkey");
        statuses.Property(x => x.Code).HasColumnName("code").HasColumnType("varchar(10)").HasMaxLength(10).IsRequired();
        statuses.HasData(PurchaseRequestStatuses.All.Select(code => new RequestStatus { Code = code }));

        var users = modelBuilder.Entity<User>();
        users.ToTable("users", table =>
        {
            table.HasCheckConstraint("users_login_check", "btrim(login) <> ''");
            table.HasCheckConstraint("users_full_name_check", "btrim(full_name) <> ''");
            table.HasCheckConstraint("users_password_hash_check", "btrim(password_hash) <> ''");
        });
        users.HasKey(x => x.Id).HasName("users_pkey");
        users.Property(x => x.Id).HasColumnName("id").HasColumnType("integer").UseIdentityByDefaultColumn().HasIdentityOptions(startValue: 7);
        users.Property(x => x.Login).HasColumnName("login").HasColumnType("varchar(256)").HasMaxLength(256).IsRequired();
        users.Property(x => x.FullName).HasColumnName("full_name").HasColumnType("varchar(256)").HasMaxLength(256).IsRequired();
        users.Property(x => x.PasswordHash).HasColumnName("password_hash").HasColumnType("varchar(1024)").HasMaxLength(1024).IsRequired();
        users.Property(x => x.Role).HasColumnName("role").HasColumnType("varchar(20)").HasMaxLength(20).IsRequired();
        users.HasAlternateKey(x => x.Login).HasName("users_login_key");
        users.HasOne<Role>().WithMany().HasForeignKey(x => x.Role).OnDelete(DeleteBehavior.NoAction).HasConstraintName("users_role_fkey");
        users.HasData(
            new User { Id = 1, Login = "supply.employee", FullName = "Сотрудник отдела снабжения", PasswordHash = "local-test-placeholder-1", Role = UserRoles.SupplyEmployee },
            new User { Id = 2, Login = "supply.manager", FullName = "Руководитель отдела снабжения", PasswordHash = "local-test-placeholder-2", Role = UserRoles.SupplyManager },
            new User { Id = 5, Login = "purchasing.specialist.1", FullName = "Специалист по закупкам 1", PasswordHash = "local-test-placeholder-5", Role = UserRoles.PurchasingSpecialist },
            new User { Id = 6, Login = "purchasing.specialist.2", FullName = "Специалист по закупкам 2", PasswordHash = "local-test-placeholder-6", Role = UserRoles.PurchasingSpecialist });

        var materials = modelBuilder.Entity<Material>();
        materials.ToTable("materials", table => table.HasCheckConstraint("materials_name_check", "btrim(name) <> ''"));
        materials.HasKey(x => x.Id).HasName("materials_pkey");
        materials.Property(x => x.Id).HasColumnName("id").HasColumnType("integer").UseIdentityByDefaultColumn().HasIdentityOptions(startValue: 3);
        materials.Property(x => x.Name).HasColumnName("name").HasColumnType("varchar(256)").HasMaxLength(256).IsRequired();
        materials.HasAlternateKey(x => x.Name).HasName("materials_name_key");
        materials.HasData(new Material { Id = 1, Name = "Лист стальной" }, new Material { Id = 2, Name = "Лист алюминиевый" });

        var requests = modelBuilder.Entity<PurchaseRequest>();
        requests.ToTable("purchase_requests", table =>
        {
            table.HasCheckConstraint("purchase_requests_number_check", "btrim(number) <> ''");
            table.HasCheckConstraint("purchase_requests_title_check", "char_length(btrim(title)) BETWEEN 5 AND 80");
            table.HasCheckConstraint("purchase_requests_description_check", "char_length(description) BETWEEN 10 AND 500 AND btrim(description) <> ''");
            table.HasCheckConstraint("purchase_requests_material_id_check", "material_id > 0");
            table.HasCheckConstraint("purchase_requests_created_by_user_id_check", "created_by_user_id > 0");
            table.HasCheckConstraint("purchase_requests_assignee_user_id_check", "assignee_user_id IS NULL OR assignee_user_id > 0");
        });
        requests.HasKey(x => x.Id).HasName("purchase_requests_pkey");
        requests.Property(x => x.Id).HasColumnName("id").HasColumnType("integer").UseIdentityByDefaultColumn().HasIdentityOptions(startValue: 5);
        requests.Property(x => x.Number).HasColumnName("number").HasColumnType("varchar(13)").HasMaxLength(13).IsRequired();
        requests.Property(x => x.Title).HasColumnName("title").HasColumnType("varchar(80)").HasMaxLength(80).IsRequired();
        requests.Property(x => x.Description).HasColumnName("description").HasColumnType("varchar(500)").HasMaxLength(500).IsRequired();
        requests.Property(x => x.MaterialId).HasColumnName("material_id").HasColumnType("integer").IsRequired();
        requests.Property(x => x.Status).HasColumnName("status").HasColumnType("varchar(10)").HasMaxLength(10).IsRequired().IsConcurrencyToken();
        requests.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP").IsRequired();
        requests.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").HasColumnType("integer").IsRequired();
        requests.Property(x => x.AssigneeUserId).HasColumnName("assignee_user_id").HasColumnType("integer").IsRequired(false).IsConcurrencyToken();
        requests.HasAlternateKey(x => x.Number).HasName("purchase_requests_number_key");
        requests.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("purchase_requests_material_id_fkey");
        requests.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("purchase_requests_created_by_user_id_fkey");
        requests.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeUserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("purchase_requests_assignee_user_id_fkey");
        requests.HasOne<RequestStatus>().WithMany().HasForeignKey(x => x.Status).OnDelete(DeleteBehavior.NoAction).HasConstraintName("purchase_requests_status_fkey");
        requests.HasIndex(x => x.Status).HasDatabaseName("purchase_requests_status_idx");
        requests.HasIndex(x => x.MaterialId).HasDatabaseName("purchase_requests_material_id_idx");
        requests.HasData(
            SeedRequest(1, "Закупка стального листа", "Стальной лист для учебной демонстрации закупки.", 1, PurchaseRequestStatuses.New, null, new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero)),
            SeedRequest(2, "Закупка алюминиевого листа", "Алюминиевый лист передан специалисту в работу.", 2, PurchaseRequestStatuses.InProgress, 5, new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.Zero)),
            SeedRequest(3, "Закупка листового материала", "Заявка на листовой материал успешно завершена.", 1, PurchaseRequestStatuses.Closed, 5, new DateTimeOffset(2026, 12, 3, 8, 15, 0, TimeSpan.Zero)),
            SeedRequest(4, "Отмена закупки материала", "Потребность в листовом материале больше отсутствует.", 2, PurchaseRequestStatuses.Cancelled, 6, new DateTimeOffset(2026, 12, 4, 9, 45, 0, TimeSpan.Zero)));
    }

    private static PurchaseRequest SeedRequest(int id, string title, string description, int materialId, string status, int? assignee, DateTimeOffset createdAt) => new()
    {
        Id = id, Number = $"ЗК-{id}", Title = title, Description = description,
        MaterialId = materialId, Status = status, CreatedByUserId = 1,
        AssigneeUserId = assignee, CreatedAt = createdAt,
    };
}
