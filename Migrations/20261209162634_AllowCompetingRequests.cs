using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <inheritdoc />
    public partial class AllowCompetingRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProviderSlotReservations_ProviderProfileId_ScheduledFor",
                table: "ProviderSlotReservations");

            migrationBuilder.DropIndex(
                name: "IX_ProjectRequests_ProjectId_ProviderProfileId",
                table: "ProjectRequests");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderSlotReservations_ProviderProfileId_ScheduledFor",
                table: "ProviderSlotReservations",
                columns: new[] { "ProviderProfileId", "ScheduledFor" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRequests_ProjectId_ProviderProfileId",
                table: "ProjectRequests",
                columns: new[] { "ProjectId", "ProviderProfileId" },
                unique: true,
                filter: "[Status] IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProviderSlotReservations_ProviderProfileId_ScheduledFor",
                table: "ProviderSlotReservations");

            migrationBuilder.DropIndex(
                name: "IX_ProjectRequests_ProjectId_ProviderProfileId",
                table: "ProjectRequests");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderSlotReservations_ProviderProfileId_ScheduledFor",
                table: "ProviderSlotReservations",
                columns: new[] { "ProviderProfileId", "ScheduledFor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRequests_ProjectId_ProviderProfileId",
                table: "ProjectRequests",
                columns: new[] { "ProjectId", "ProviderProfileId" },
                unique: true);
        }
    }
}
