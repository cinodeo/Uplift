using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Uplift.API.Migrations
{
    /// <inheritdoc />
    public partial class PathPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PathPriority",
                table: "Debts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Debts_PathPriority",
                table: "Debts",
                sql: " \"PathPriority\" > 0 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Debts_PathPriority",
                table: "Debts");

            migrationBuilder.DropColumn(
                name: "PathPriority",
                table: "Debts");
        }
    }
}
