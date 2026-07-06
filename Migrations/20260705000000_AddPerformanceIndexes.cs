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
            // Performance indexes for User queries
            migrationBuilder.CreateIndex(
                name: "IX_Users_RoleId",
                table: "Users",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DepartmentId",
                table: "Users",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IsActive",
                table: "Users",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedAt",
                table: "Users",
                column: "CreatedAt");

            // Performance indexes for FileRecord queries
            migrationBuilder.CreateIndex(
                name: "IX_Files_OwnerId",
                table: "Files",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Files_UploadedAt",
                table: "Files",
                column: "UploadedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Files_IsEncrypted",
                table: "Files",
                column: "IsEncrypted");

            migrationBuilder.CreateIndex(
                name: "IX_Files_IsArchived",
                table: "Files",
                column: "IsArchived");

            // Performance indexes for FileShare queries
            migrationBuilder.CreateIndex(
                name: "IX_FileShares_FileId",
                table: "FileShares",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_FileShares_SharedWithUserId",
                table: "FileShares",
                column: "SharedWithUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FileShares_IsRevoked",
                table: "FileShares",
                column: "IsRevoked");

            migrationBuilder.CreateIndex(
                name: "IX_FileShares_ExpirationDate",
                table: "FileShares",
                column: "ExpirationDate");

            // Performance indexes for ActivityLog queries
            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_UserId",
                table: "ActivityLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLogs_Timestamp",
                table: "ActivityLogs",
                column: "Timestamp");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Drop User indexes
            migrationBuilder.DropIndex(
                name: "IX_Users_RoleId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_DepartmentId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_IsActive",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_CreatedAt",
                table: "Users");

            // Drop FileRecord indexes
            migrationBuilder.DropIndex(
                name: "IX_Files_OwnerId",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_UploadedAt",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_IsEncrypted",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_IsArchived",
                table: "Files");

            // Drop FileShare indexes
            migrationBuilder.DropIndex(
                name: "IX_FileShares_FileId",
                table: "FileShares");

            migrationBuilder.DropIndex(
                name: "IX_FileShares_SharedWithUserId",
                table: "FileShares");

            migrationBuilder.DropIndex(
                name: "IX_FileShares_IsRevoked",
                table: "FileShares");

            migrationBuilder.DropIndex(
                name: "IX_FileShares_ExpirationDate",
                table: "FileShares");

            // Drop ActivityLog indexes
            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_UserId",
                table: "ActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ActivityLogs_Timestamp",
                table: "ActivityLogs");
        }
    }
}
