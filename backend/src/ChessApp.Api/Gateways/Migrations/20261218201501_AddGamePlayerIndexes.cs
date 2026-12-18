using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChessApp.Api.Gateways.Migrations
{
    /// <inheritdoc />
    public partial class AddGamePlayerIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Games_BlackClientId",
                table: "Games",
                column: "BlackClientId");

            migrationBuilder.CreateIndex(
                name: "IX_Games_WhiteClientId",
                table: "Games",
                column: "WhiteClientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Games_BlackClientId",
                table: "Games");

            migrationBuilder.DropIndex(
                name: "IX_Games_WhiteClientId",
                table: "Games");
        }
    }
}
