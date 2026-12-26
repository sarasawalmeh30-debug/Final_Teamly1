using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Mvc.Migrations
{
    /// <summary>Adds two tables. Existing tables and records are not changed.</summary>
    [DbContext(typeof(TeamlyDbContext))]
    [Migration("20261225080000_AdminActivity")]
    public partial class AdminActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminNotificationReads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    NotificationId = table.Column<int>(type: "int", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminNotificationReads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminNotificationReads_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FollowedProjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ProjectId = table.Column<int>(type: "int", nullable: false),
                    FollowedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FollowedProjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FollowedProjects_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminNotificationReads_AdminUserId_NotificationId",
                table: "AdminNotificationReads",
                columns: new[] { "AdminUserId", "NotificationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminNotificationReads_NotificationId",
                table: "AdminNotificationReads",
                column: "NotificationId");

            migrationBuilder.CreateIndex(
                name: "IX_FollowedProjects_AdminUserId_ProjectId",
                table: "FollowedProjects",
                columns: new[] { "AdminUserId", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FollowedProjects_ProjectId",
                table: "FollowedProjects",
                column: "ProjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminNotificationReads");
            migrationBuilder.DropTable(name: "FollowedProjects");
        }
    }
}
