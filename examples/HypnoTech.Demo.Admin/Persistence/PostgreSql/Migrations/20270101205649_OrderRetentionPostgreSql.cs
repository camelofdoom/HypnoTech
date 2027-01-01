using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class OrderRetentionPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignmentGroup",
                table: "orders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RedactedAtUtc",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RetentionHold",
                table: "orders",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ShippedAtUtc",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AssignedAtUtc",
                table: "downloadcodes_Codes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignmentGroup",
                table: "downloadcodes_Codes",
                type: "character varying(32)",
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
