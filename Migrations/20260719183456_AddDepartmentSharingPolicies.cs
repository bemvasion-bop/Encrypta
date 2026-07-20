using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecureFileEncryption.API.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartmentSharingPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Create DepartmentSharingPolicies table with existence check
            migrationBuilder.Sql(@"
                IF OBJECT_ID(N'[dbo].[DepartmentSharingPolicies]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [DepartmentSharingPolicies] (
                        [Id] int NOT NULL IDENTITY,
                        [SourceDepartmentId] int NOT NULL,
                        [TargetDepartmentId] int NOT NULL,
                        CONSTRAINT [PK_DepartmentSharingPolicies] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_DepartmentSharingPolicies_Departments_SourceDepartmentId] FOREIGN KEY ([SourceDepartmentId]) REFERENCES [Departments] ([Id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_DepartmentSharingPolicies_Departments_TargetDepartmentId] FOREIGN KEY ([TargetDepartmentId]) REFERENCES [Departments] ([Id]) ON DELETE NO ACTION
                    );
                END
            ");

            // Create unique composite index
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_DepartmentSharingPolicies_SourceDepartmentId_TargetDepartmentId' AND object_id = OBJECT_ID('DepartmentSharingPolicies'))
                BEGIN
                    CREATE UNIQUE NONCLUSTERED INDEX [IX_DepartmentSharingPolicies_SourceDepartmentId_TargetDepartmentId] ON [DepartmentSharingPolicies] ([SourceDepartmentId], [TargetDepartmentId]);
                END
            ");

            // Create foreign key index
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_DepartmentSharingPolicies_TargetDepartmentId' AND object_id = OBJECT_ID('DepartmentSharingPolicies'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_DepartmentSharingPolicies_TargetDepartmentId] ON [DepartmentSharingPolicies] ([TargetDepartmentId]);
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS [DepartmentSharingPolicies]");
        }
    }
}
