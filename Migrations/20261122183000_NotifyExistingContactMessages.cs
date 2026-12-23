using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TEAMLY.Web.Data;

#nullable disable

namespace TEAMLY.Web.Migrations;

[DbContext(typeof(TeamlyDbContext))]
[Migration("20261122183000_NotifyExistingContactMessages")]
public sealed class NotifyExistingContactMessages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        INSERT INTO [Notifications] ([UserId], [Kind], [Title], [Body], [CreatedAt], [ReadAt])
        SELECT DISTINCT ur.[UserId], N'contact', N'New Contact Us message',
            CONCAT(N'Contact message #', cm.[Id], N' from ', cm.[Email], N': ', cm.[Subject]), cm.[SubmittedAt], NULL
        FROM [ContactMessages] AS cm
        CROSS JOIN [AspNetRoles] AS role
        INNER JOIN [AspNetUserRoles] AS ur ON ur.[RoleId] = role.[Id]
        WHERE role.[Name] = N'Admin'
          AND NOT EXISTS (
              SELECT 1 FROM [Notifications] AS n
              WHERE n.[UserId] = ur.[UserId]
                AND n.[Kind] = N'contact'
                AND n.[Body] LIKE CONCAT(N'Contact message #', cm.[Id], N' %')
          );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) { }
}
