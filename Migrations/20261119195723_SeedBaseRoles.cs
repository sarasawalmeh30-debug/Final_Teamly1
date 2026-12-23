using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TEAMLY.Web.Migrations
{
    public partial class SeedBaseRoles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'AspNetRoles') IS NOT NULL
                BEGIN
                    INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
                    SELECT CONVERT(nvarchar(450), NEWID()), roles.Name, UPPER(roles.Name), CONVERT(nvarchar(36), NEWID())
                    FROM (VALUES (N'Client'), (N'IndividualProvider'), (N'CompanyProvider'), (N'Admin')) AS roles(Name)
                    WHERE NOT EXISTS (SELECT 1 FROM AspNetRoles existing WHERE existing.NormalizedName = UPPER(roles.Name));
                END
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep seeded roles on downgrade because accounts may already reference them.
        }
    }
}
