using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TEAMLY.Web.Migrations
{
    /// <inheritdoc />
    public partial class BookingAndMeetingWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiredAt",
                table: "ProjectRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResponseDueAt",
                table: "ProjectRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScheduledFor",
                table: "ProjectRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoomName",
                table: "Conversations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExpiredAt",
                table: "ProjectRequests");

            migrationBuilder.DropColumn(
                name: "ResponseDueAt",
                table: "ProjectRequests");

            migrationBuilder.DropColumn(
                name: "ScheduledFor",
                table: "ProjectRequests");

            migrationBuilder.DropColumn(
                name: "RoomName",
                table: "Conversations");
        }
    }
}
