using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecureFileEncryption.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ActivityLogs performance indexes
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ActivityLogs_Timestamp' AND object_id = OBJECT_ID('ActivityLogs'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_ActivityLogs_Timestamp] ON [ActivityLogs] ([Timestamp]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ActivityLogs_UserId' AND object_id = OBJECT_ID('ActivityLogs'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_ActivityLogs_UserId] ON [ActivityLogs] ([UserId]);
                END
            ");

            // Files performance indexes
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Files_IsArchived' AND object_id = OBJECT_ID('Files'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Files_IsArchived] ON [Files] ([IsArchived]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Files_IsEncrypted' AND object_id = OBJECT_ID('Files'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Files_IsEncrypted] ON [Files] ([IsEncrypted]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Files_OwnerId' AND object_id = OBJECT_ID('Files'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Files_OwnerId] ON [Files] ([OwnerId]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Files_UploadedAt' AND object_id = OBJECT_ID('Files'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Files_UploadedAt] ON [Files] ([UploadedAt]);
                END
            ");

            // FileShares performance indexes
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_FileShares_ExpirationDate' AND object_id = OBJECT_ID('FileShares'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_FileShares_ExpirationDate] ON [FileShares] ([ExpirationDate]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_FileShares_FileId' AND object_id = OBJECT_ID('FileShares'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_FileShares_FileId] ON [FileShares] ([FileId]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_FileShares_IsRevoked' AND object_id = OBJECT_ID('FileShares'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_FileShares_IsRevoked] ON [FileShares] ([IsRevoked]);
                END
            ");

            // Users performance indexes
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_CreatedAt' AND object_id = OBJECT_ID('Users'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Users_CreatedAt] ON [Users] ([CreatedAt]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_IsActive' AND object_id = OBJECT_ID('Users'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Users_IsActive] ON [Users] ([IsActive]);
                END
            ");

            // Sessions performance indexes
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Sessions_Id' AND object_id = OBJECT_ID('Sessions'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Sessions_Id] ON [Sessions] ([Id]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Sessions_IsActive' AND object_id = OBJECT_ID('Sessions'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Sessions_IsActive] ON [Sessions] ([IsActive]);
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Sessions_LastActivity' AND object_id = OBJECT_ID('Sessions'))
                BEGIN
                    CREATE NONCLUSTERED INDEX [IX_Sessions_LastActivity] ON [Sessions] ([LastActivity]);
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Drop indexes in reverse order
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Sessions_LastActivity] ON [Sessions]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Sessions_IsActive] ON [Sessions]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Sessions_Id] ON [Sessions]");
            
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Users_IsActive] ON [Users]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Users_CreatedAt] ON [Users]");
            
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_FileShares_IsRevoked] ON [FileShares]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_FileShares_FileId] ON [FileShares]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_FileShares_ExpirationDate] ON [FileShares]");
            
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Files_UploadedAt] ON [Files]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Files_OwnerId] ON [Files]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Files_IsEncrypted] ON [Files]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Files_IsArchived] ON [Files]");
            
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_ActivityLogs_UserId] ON [ActivityLogs]");
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_ActivityLogs_Timestamp] ON [ActivityLogs]");
        }
    }
}
