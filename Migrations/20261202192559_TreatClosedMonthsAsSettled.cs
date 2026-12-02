using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PairExpensesAPI.Migrations
{
    /// <inheritdoc />
    public partial class TreatClosedMonthsAsSettled : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaidAtUtc",
                table: "ClosedMonths");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAtUtc",
                table: "ClosedMonths",
                type: "TEXT",
                nullable: true);
        }
    }
}
