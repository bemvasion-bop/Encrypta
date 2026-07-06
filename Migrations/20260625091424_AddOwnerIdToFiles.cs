using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecureFileEncryption.API.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerIdToFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OwnerId",
                table: "Files",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Files");
        }
    }
}
