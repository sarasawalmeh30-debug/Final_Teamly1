using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Web.Migrations;

[DbContext(typeof(TeamlyDbContext))]
[Migration("20261123090000_ExpandProviderServices")]
public sealed class ExpandProviderServices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AlterColumn<string>(
        name: "ServiceCategory", table: "ProviderProfiles", type: "nvarchar(600)", maxLength: 600,
        nullable: false, oldClrType: typeof(string), oldType: "nvarchar(120)", oldMaxLength: 120);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.AlterColumn<string>(
        name: "ServiceCategory", table: "ProviderProfiles", type: "nvarchar(120)", maxLength: 120,
        nullable: false, oldClrType: typeof(string), oldType: "nvarchar(600)", oldMaxLength: 600);
}
