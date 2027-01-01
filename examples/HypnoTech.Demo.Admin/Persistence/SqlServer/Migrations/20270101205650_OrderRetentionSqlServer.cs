using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class OrderRetentionSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignmentGroup",
                table: "orders",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                table: "orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RedactedAtUtc",
                table: "orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RetentionHold",
                table: "orders",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ShippedAtUtc",
                table: "orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AssignedAtUtc",
                table: "downloadcodes_Codes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignmentGroup",
                table: "downloadcodes_Codes",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssignmentGroup",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "CancelledAtUtc",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "RedactedAtUtc",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "RetentionHold",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "ShippedAtUtc",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "AssignedAtUtc",
                table: "downloadcodes_Codes");

            migrationBuilder.DropColumn(
                name: "AssignmentGroup",
                table: "downloadcodes_Codes");
        }
    }
}
