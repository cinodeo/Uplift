using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Uplift.API.Migrations
{
    /// <inheritdoc />
    public partial class GardenShop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GardenItems",
                columns: table => new
                {
                    Code = table.Column<string>(type: "text", nullable: false),
                    Slot = table.Column<string>(type: "text", nullable: false),
                    PricePaid = table.Column<int>(type: "integer", nullable: false),
                    PurchasedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Equipped = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GardenItems", x => x.Code);
                    table.CheckConstraint("CK_GardenItems_Price", " \"PricePaid\" > 0 ");
                    table.CheckConstraint("CK_GardenItems_Slot", " \"Slot\" IN ('head','eyes','neck') ");
                });

            migrationBuilder.CreateIndex(
                name: "IX_GardenItems_Slot",
                table: "GardenItems",
                column: "Slot",
                unique: true,
                filter: " \"Equipped\" ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GardenItems");
        }
    }
}
