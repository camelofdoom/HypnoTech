using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HypnoTech.Demo.Admin.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CatalogueOffersPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Availability",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Colour",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Condition",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gtin",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MerchantListing",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mpn",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Price",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Size",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sku",
                table: "merches_Options",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Availability",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Colour",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Condition",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gtin",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MerchantListing",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mpn",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Size",
                table: "merches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sku",
                table: "merches",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Availability",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Brand",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Colour",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Condition",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Gtin",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "ImagePath",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "MerchantListing",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Mpn",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Size",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Sku",
                table: "merches_Options");

            migrationBuilder.DropColumn(
                name: "Availability",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Brand",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Colour",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Condition",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Gtin",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "MerchantListing",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Mpn",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Size",
                table: "merches");

            migrationBuilder.DropColumn(
                name: "Sku",
                table: "merches");
        }
    }
}
