using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "purchase_request_number_seq",
                startValue: 5L,
                minValue: 1L);

            migrationBuilder.CreateTable(
                name: "materials",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'3', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("materials_pkey", x => x.id);
                    table.UniqueConstraint("materials_name_key", x => x.name);
                    table.CheckConstraint("materials_name_check", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("roles_pkey", x => x.code);
                    table.CheckConstraint("roles_code_check", "code IN ('SupplyEmployee', 'PurchasingSpecialist', 'SupplyManager')");
                });

            migrationBuilder.CreateTable(
                name: "statuses",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("statuses_pkey", x => x.code);
                    table.CheckConstraint("statuses_code_check", "code IN ('New', 'InProgress', 'Closed', 'Cancelled')");
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'7', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    login = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                    full_name = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                    password_hash = table.Column<string>(type: "varchar(1024)", maxLength: 1024, nullable: false),
                    role = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("users_pkey", x => x.id);
                    table.UniqueConstraint("users_login_key", x => x.login);
                    table.CheckConstraint("users_full_name_check", "btrim(full_name) <> ''");
                    table.CheckConstraint("users_login_check", "btrim(login) <> ''");
                    table.CheckConstraint("users_password_hash_check", "btrim(password_hash) <> ''");
                    table.ForeignKey(
                        name: "users_role_fkey",
                        column: x => x.role,
                        principalTable: "roles",
                        principalColumn: "code");
                });

            migrationBuilder.CreateTable(
                name: "purchase_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'5', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    number = table.Column<string>(type: "varchar(13)", maxLength: 13, nullable: false),
                    title = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    material_id = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    created_by_user_id = table.Column<int>(type: "integer", nullable: false),
                    assignee_user_id = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("purchase_requests_pkey", x => x.id);
                    table.UniqueConstraint("purchase_requests_number_key", x => x.number);
                    table.CheckConstraint("purchase_requests_assignee_user_id_check", "assignee_user_id IS NULL OR assignee_user_id > 0");
                    table.CheckConstraint("purchase_requests_created_by_user_id_check", "created_by_user_id > 0");
                    table.CheckConstraint("purchase_requests_description_check", "char_length(description) BETWEEN 10 AND 500 AND btrim(description) <> ''");
                    table.CheckConstraint("purchase_requests_material_id_check", "material_id > 0");
                    table.CheckConstraint("purchase_requests_number_check", "btrim(number) <> ''");
                    table.CheckConstraint("purchase_requests_title_check", "char_length(btrim(title)) BETWEEN 5 AND 80");
                    table.ForeignKey(
                        name: "purchase_requests_assignee_user_id_fkey",
                        column: x => x.assignee_user_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "purchase_requests_created_by_user_id_fkey",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "purchase_requests_material_id_fkey",
                        column: x => x.material_id,
                        principalTable: "materials",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "purchase_requests_status_fkey",
                        column: x => x.status,
                        principalTable: "statuses",
                        principalColumn: "code");
                });

            migrationBuilder.InsertData(
                table: "materials",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 1, "Лист стальной" },
                    { 2, "Лист алюминиевый" }
                });

            migrationBuilder.InsertData(
                table: "roles",
                column: "code",
                values: new object[]
                {
                    "PurchasingSpecialist",
                    "SupplyEmployee",
                    "SupplyManager"
                });

            migrationBuilder.InsertData(
                table: "statuses",
                column: "code",
                values: new object[]
                {
                    "Cancelled",
                    "Closed",
                    "InProgress",
                    "New"
                });

            migrationBuilder.InsertData(
                table: "users",
                columns: new[] { "id", "full_name", "login", "password_hash", "role" },
                values: new object[,]
                {
                    { 1, "Сотрудник отдела снабжения", "supply.employee", "local-test-placeholder-1", "SupplyEmployee" },
                    { 2, "Руководитель отдела снабжения", "supply.manager", "local-test-placeholder-2", "SupplyManager" },
                    { 5, "Специалист по закупкам 1", "purchasing.specialist.1", "local-test-placeholder-5", "PurchasingSpecialist" },
                    { 6, "Специалист по закупкам 2", "purchasing.specialist.2", "local-test-placeholder-6", "PurchasingSpecialist" }
                });

            migrationBuilder.InsertData(
                table: "purchase_requests",
                columns: new[] { "id", "assignee_user_id", "created_at", "created_by_user_id", "description", "material_id", "number", "status", "title" },
                values: new object[,]
                {
                    { 1, null, new DateTimeOffset(new DateTime(2026, 12, 1, 6, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1, "Стальной лист для учебной демонстрации закупки.", 1, "ЗК-1", "New", "Закупка стального листа" },
                    { 2, 5, new DateTimeOffset(new DateTime(2026, 12, 2, 7, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1, "Алюминиевый лист передан специалисту в работу.", 2, "ЗК-2", "InProgress", "Закупка алюминиевого листа" },
                    { 3, 5, new DateTimeOffset(new DateTime(2026, 12, 3, 8, 15, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1, "Заявка на листовой материал успешно завершена.", 1, "ЗК-3", "Closed", "Закупка листового материала" },
                    { 4, 6, new DateTimeOffset(new DateTime(2026, 12, 4, 9, 45, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1, "Потребность в листовом материале больше отсутствует.", 2, "ЗК-4", "Cancelled", "Отмена закупки материала" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_purchase_requests_assignee_user_id",
                table: "purchase_requests",
                column: "assignee_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_purchase_requests_created_by_user_id",
                table: "purchase_requests",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "purchase_requests_material_id_idx",
                table: "purchase_requests",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "purchase_requests_status_idx",
                table: "purchase_requests",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_users_role",
                table: "users",
                column: "role");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "purchase_requests");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "materials");

            migrationBuilder.DropTable(
                name: "statuses");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropSequence(
                name: "purchase_request_number_seq");
        }
    }
}
