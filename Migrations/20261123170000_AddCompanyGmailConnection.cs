using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Web.Migrations;

[DbContext(typeof(TeamlyDbContext))]
[Migration("20261123170000_AddCompanyGmailConnection")]
public sealed class AddCompanyGmailConnection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ProtectedGmailAppPassword",
            table: "ProviderProfiles",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ProtectedGmailAppPassword", table: "ProviderProfiles");
    }
}