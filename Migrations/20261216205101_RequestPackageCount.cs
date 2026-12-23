using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <inheritdoc />
    public partial class RequestPackageCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PackageCount",
                table: "ProjectRequests",
                type: "int",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PackageCount",
                table: "ProjectRequests");
        }
    }
}
