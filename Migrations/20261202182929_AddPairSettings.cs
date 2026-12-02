using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PairExpensesAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddPairSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PairSettings",
                columns: table => new
                {
                    PairRole = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Percentage = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PairSettings", x => x.PairRole);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PairSettings");
        }
    }
}
