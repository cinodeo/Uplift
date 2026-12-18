using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Uplift.API.Migrations
{
    /// <inheritdoc />
    public partial class DebtDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "BalanceAsOf",
                table: "Debts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ConfirmedBalance",
                table: "Debts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FirstDueDate",
                table: "Debts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InterestPeriod",
                table: "Debts",
                type: "text",
                nullable: false,
                defaultValue: "unknown");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Debts_Period",
                table: "Debts",
                sql: " \"InterestPeriod\" IN ('unknown','monthly','annual') ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Debts_Snapshot",
                table: "Debts",
                sql: " (\"ConfirmedBalance\" IS NOT NULL AND \"BalanceAsOf\" IS NOT NULL AND \"ConfirmedBalance\" BETWEEN 0 AND 999999999) OR (\"ConfirmedBalance\" IS NULL AND \"BalanceAsOf\" IS NULL) ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Debts_Period",
                table: "Debts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Debts_Snapshot",
                table: "Debts");

            migrationBuilder.DropColumn(
                name: "BalanceAsOf",
                table: "Debts");

            migrationBuilder.DropColumn(
                name: "ConfirmedBalance",
                table: "Debts");

            migrationBuilder.DropColumn(
                name: "FirstDueDate",
                table: "Debts");

            migrationBuilder.DropColumn(
                name: "InterestPeriod",
                table: "Debts");
        }
    }
}
