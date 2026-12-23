using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <inheritdoc />
    public partial class ProviderPricingUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PricingUnit", table: "ProviderProfiles", type: "nvarchar(16)",
                maxLength: 16, nullable: false, defaultValue: "package");

            migrationBuilder.AddColumn<int>(
                name: "PricingQuantity",
                table: "ProviderProfiles",
                type: "int",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "PricingUnit", table: "ProviderProfiles");
            migrationBuilder.DropColumn(
                name: "PricingQuantity",
                table: "ProviderProfiles");
        }
    }
}
