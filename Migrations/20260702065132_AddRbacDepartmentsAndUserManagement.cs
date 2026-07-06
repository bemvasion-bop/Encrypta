using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SecureFileEncryption.API.Data;

#nullable disable

namespace SecureFileEncryption.API.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260702065132_AddRbacDepartmentsAndUserManagement")]
    public partial class AddRbacDepartmentsAndUserManagement : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "RoleId",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "ActivityLogs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserName",
                table: "ActivityLogs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateTable(
                name: "Departments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DepartmentName = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleName = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.Sql("""
                SET IDENTITY_INSERT [Departments] ON;
                INSERT INTO [Departments] ([Id], [DepartmentName])
                SELECT 1, N'Human Resources' WHERE NOT EXISTS (SELECT 1 FROM [Departments] WHERE [Id] = 1);
                INSERT INTO [Departments] ([Id], [DepartmentName])
                SELECT 2, N'Finance' WHERE NOT EXISTS (SELECT 1 FROM [Departments] WHERE [Id] = 2);
                INSERT INTO [Departments] ([Id], [DepartmentName])
                SELECT 3, N'Information Technology' WHERE NOT EXISTS (SELECT 1 FROM [Departments] WHERE [Id] = 3);
                INSERT INTO [Departments] ([Id], [DepartmentName])
                SELECT 4, N'Marketing' WHERE NOT EXISTS (SELECT 1 FROM [Departments] WHERE [Id] = 4);
                INSERT INTO [Departments] ([Id], [DepartmentName])
                SELECT 5, N'Operations' WHERE NOT EXISTS (SELECT 1 FROM [Departments] WHERE [Id] = 5);
                SET IDENTITY_INSERT [Departments] OFF;
                """);

            migrationBuilder.Sql("""
                SET IDENTITY_INSERT [Roles] ON;
                INSERT INTO [Roles] ([Id], [RoleName])
                SELECT 1, N'Administrator' WHERE NOT EXISTS (SELECT 1 FROM [Roles] WHERE [Id] = 1);
                INSERT INTO [Roles] ([Id], [RoleName])
                SELECT 2, N'Employee' WHERE NOT EXISTS (SELECT 1 FROM [Roles] WHERE [Id] = 2);
                INSERT INTO [Roles] ([Id], [RoleName])
                SELECT 3, N'Auditor' WHERE NOT EXISTS (SELECT 1 FROM [Roles] WHERE [Id] = 3);
                SET IDENTITY_INSERT [Roles] OFF;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Users_DepartmentId",
                table: "Users",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_DepartmentName",
                table: "Departments",
                column: "DepartmentName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_RoleName",
                table: "Roles",
                column: "RoleName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Departments_DepartmentId",
                table: "Users",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Departments_DepartmentId",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Roles_RoleId",
                table: "Users");

            migrationBuilder.DropTable(name: "Departments");

            migrationBuilder.DropTable(name: "Roles");

            migrationBuilder.DropIndex(name: "IX_Users_DepartmentId", table: "Users");
            migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
            migrationBuilder.DropIndex(name: "IX_Users_RoleId", table: "Users");

            migrationBuilder.DropColumn(name: "DepartmentId", table: "Users");
            migrationBuilder.DropColumn(name: "IsActive", table: "Users");
            migrationBuilder.DropColumn(name: "RoleId", table: "Users");
            migrationBuilder.DropColumn(name: "UserId", table: "ActivityLogs");
            migrationBuilder.DropColumn(name: "UserName", table: "ActivityLogs");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
