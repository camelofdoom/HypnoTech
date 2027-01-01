using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class MailingListsSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mailingListSubscribers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(129)", maxLength: 129, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    ConsentText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConsentedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UnsubscribeToken = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mailingListSubscribers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mailingListSubscribers_Scope_Email",
                table: "mailingListSubscribers",
                columns: new[] { "Scope", "Email" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mailingListSubscribers");
        }
    }
}
