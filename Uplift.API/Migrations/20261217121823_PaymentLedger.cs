using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Uplift.API.Migrations
{
    /// <inheritdoc />
    public partial class PaymentLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentEntries",
                columns: table => new
                {
                    DebtId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    InstallmentDue = table.Column<DateOnly>(type: "date", nullable: true),
                    Replaces = table.Column<int>(type: "integer", nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentEntries", x => new { x.DebtId, x.Sequence });
                    table.CheckConstraint("CK_Entry_Amount", "(\"Kind\" IN ('payment','fee','waiver','increase','decrease')\n  AND \"Amount\" IS NOT NULL AND \"Amount\" BETWEEN 0.01 AND 999999999)\nOR (\"Kind\" IN ('settlement','undo') AND \"Amount\" IS NULL)");
                    table.CheckConstraint("CK_Entry_Link", "\"Sequence\" > 0 AND (\"Replaces\" IS NULL OR \"Replaces\" < \"Sequence\")\nAND (\"Kind\" <> 'undo' OR \"Replaces\" IS NOT NULL)\nAND (\"InstallmentDue\" IS NULL OR (\"Kind\" = 'payment' AND \"Replaces\" IS NULL))");
                    table.ForeignKey(
                        name: "FK_PaymentEntries_Debts_DebtId",
                        column: x => x.DebtId,
                        principalTable: "Debts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentEntries_PaymentEntries_DebtId_Replaces",
                        columns: x => new { x.DebtId, x.Replaces },
                        principalTable: "PaymentEntries",
                        principalColumns: new[] { "DebtId", "Sequence" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEntries_DebtId_Replaces",
                table: "PaymentEntries",
                columns: new[] { "DebtId", "Replaces" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentEntries_DebtId_RequestId",
                table: "PaymentEntries",
                columns: new[] { "DebtId", "RequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentEntries");
        }
    }
}
