using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <summary>Adds two tables. Existing tables and records are not changed.</summary>
    [DbContext(typeof(TeamlyDbContext))]
    [Migration("20261225120000_ClientTeam")]
    public partial class ClientTeam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TeamDrafts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerKey = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ProjectName = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    ProjectId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamDrafts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamDrafts_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TeamSelections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerKey = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ProviderProfileId = table.Column<int>(type: "int", nullable: false),
                    OfferId = table.Column<int>(type: "int", nullable: true),
                    ProjectId = table.Column<int>(type: "int", nullable: true),
                    ScheduledFor = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DurationHours = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    PackageCount = table.Column<int>(type: "int", nullable: false),
                    DeliveryLocation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DeliveryNotes = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamSelections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamSelections_Offers_OfferId",
                        column: x => x.OfferId,
                        principalTable: "Offers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamSelections_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamSelections_ProviderProfiles_ProviderProfileId",
                        column: x => x.ProviderProfileId,
                        principalTable: "ProviderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TeamDrafts_OwnerKey",
                table: "TeamDrafts",
                column: "OwnerKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeamDrafts_ProjectId",
                table: "TeamDrafts",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamSelections_OfferId",
                table: "TeamSelections",
                column: "OfferId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamSelections_OwnerKey",
                table: "TeamSelections",
                column: "OwnerKey");

            migrationBuilder.CreateIndex(
                name: "IX_TeamSelections_ProjectId",
                table: "TeamSelections",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamSelections_ProviderProfileId",
                table: "TeamSelections",
                column: "ProviderProfileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TeamDrafts");
            migrationBuilder.DropTable(name: "TeamSelections");
        }
    }
}
