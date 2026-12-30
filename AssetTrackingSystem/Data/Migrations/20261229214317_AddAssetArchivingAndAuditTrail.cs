using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTrackingSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetArchivingAndAuditTrail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Assets",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Assets");
        }
    }
}
