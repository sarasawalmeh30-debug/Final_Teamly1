using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <summary>Adds the client's service choices to picks and bookings, and one table for style photos. Existing records are kept as they are.</summary>
    [DbContext(typeof(TeamlyDbContext))]
    [Migration("20261229090000_ServiceChoices")]
    public partial class ServiceChoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "Choices", table: "TeamSelections", type: "nvarchar(max)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "Choices", table: "Bookings", type: "nvarchar(max)", nullable: true);

            migrationBuilder.CreateTable(
                name: "RequestPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeamSelectionId = table.Column<int>(type: "int", nullable: true),
                    BookingId = table.Column<int>(type: "int", nullable: true),
                    Image = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequestPhotos_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestPhotos_TeamSelections_TeamSelectionId",
                        column: x => x.TeamSelectionId,
                        principalTable: "TeamSelections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(name: "IX_RequestPhotos_BookingId", table: "RequestPhotos", column: "BookingId");
            migrationBuilder.CreateIndex(name: "IX_RequestPhotos_TeamSelectionId", table: "RequestPhotos", column: "TeamSelectionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "RequestPhotos");
            migrationBuilder.DropColumn(name: "Choices", table: "TeamSelections");
            migrationBuilder.DropColumn(name: "Choices", table: "Bookings");
        }
    }
}
