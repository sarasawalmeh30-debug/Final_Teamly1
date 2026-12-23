using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Web.Migrations;

[DbContext(typeof(TeamlyDbContext))]
[Migration("20261123150000_CompanyEmployeeApprovals")]
public sealed class CompanyEmployeeApprovals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_CompanyEmployees_CompanyProviderProfileId_UserId", table: "CompanyEmployees");
        migrationBuilder.DropIndex(name: "IX_CompanyEmployees_UserId", table: "CompanyEmployees");
        migrationBuilder.AddColumn<string>(name: "Email", table: "CompanyEmployees", type: "nvarchar(256)", maxLength: 256, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>(name: "Name", table: "CompanyEmployees", type: "nvarchar(120)", maxLength: 120, nullable: false, defaultValue: "");
        migrationBuilder.AlterColumn<string>(name: "UserId", table: "CompanyEmployees", type: "nvarchar(450)", nullable: true, oldClrType: typeof(string), oldType: "nvarchar(450)");
        migrationBuilder.Sql("UPDATE ce SET ce.Name = u.DisplayName, ce.Email = COALESCE(u.Email, N'') FROM CompanyEmployees ce INNER JOIN AspNetUsers u ON u.Id = ce.UserId;");
        migrationBuilder.CreateIndex(name: "IX_CompanyEmployees_CompanyProviderProfileId_Email", table: "CompanyEmployees", columns: new[] { "CompanyProviderProfileId", "Email" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_CompanyEmployees_UserId", table: "CompanyEmployees", column: "UserId", unique: true, filter: "[UserId] IS NOT NULL");

        migrationBuilder.CreateTable(name: "CompanyRequestAssignments", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
            ProjectRequestId = table.Column<int>(type: "int", nullable: false),
            CompanyEmployeeId = table.Column<int>(type: "int", nullable: false),
            CompanyNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
            Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
            TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
            TokenExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
            RespondedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
            InvitationEmailSent = table.Column<bool>(type: "bit", nullable: false),
            InvitationEmailError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_CompanyRequestAssignments", x => x.Id);
            table.ForeignKey("FK_CompanyRequestAssignments_CompanyEmployees_CompanyEmployeeId", x => x.CompanyEmployeeId, "CompanyEmployees", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_CompanyRequestAssignments_ProjectRequests_ProjectRequestId", x => x.ProjectRequestId, "ProjectRequests", "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateIndex(name: "IX_CompanyRequestAssignments_CompanyEmployeeId", table: "CompanyRequestAssignments", column: "CompanyEmployeeId");
        migrationBuilder.CreateIndex(name: "IX_CompanyRequestAssignments_ProjectRequestId_CompanyEmployeeId", table: "CompanyRequestAssignments", columns: new[] { "ProjectRequestId", "CompanyEmployeeId" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_CompanyRequestAssignments_TokenHash", table: "CompanyRequestAssignments", column: "TokenHash", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CompanyRequestAssignments");
        migrationBuilder.DropIndex(name: "IX_CompanyEmployees_CompanyProviderProfileId_Email", table: "CompanyEmployees");
        migrationBuilder.DropIndex(name: "IX_CompanyEmployees_UserId", table: "CompanyEmployees");
        migrationBuilder.DropColumn(name: "Email", table: "CompanyEmployees");
        migrationBuilder.DropColumn(name: "Name", table: "CompanyEmployees");
        migrationBuilder.AlterColumn<string>(name: "UserId", table: "CompanyEmployees", type: "nvarchar(450)", nullable: false, defaultValue: "", oldClrType: typeof(string), oldType: "nvarchar(450)", oldNullable: true);
        migrationBuilder.CreateIndex(name: "IX_CompanyEmployees_CompanyProviderProfileId_UserId", table: "CompanyEmployees", columns: new[] { "CompanyProviderProfileId", "UserId" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_CompanyEmployees_UserId", table: "CompanyEmployees", column: "UserId", unique: true);
    }
}
