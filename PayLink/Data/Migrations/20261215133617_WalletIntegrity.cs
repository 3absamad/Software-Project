using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayLink.Data.Migrations
{
    /// <inheritdoc />
    public partial class WalletIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Principal",
                table: "ledger_transactions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_AccountId",
                table: "wallet_top_ups",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_ActorId",
                table: "wallet_top_ups",
                column: "ActorId");

            migrationBuilder.AddForeignKey(
                name: "FK_wallet_top_ups_accounts_ActorId",
                table: "wallet_top_ups",
                column: "ActorId",
                principalTable: "accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_wallet_top_ups_wallets_AccountId",
                table: "wallet_top_ups",
                column: "AccountId",
                principalTable: "wallets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_wallets_accounts_Id",
                table: "wallets",
                column: "Id",
                principalTable: "accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_wallet_top_ups_accounts_ActorId",
                table: "wallet_top_ups");

            migrationBuilder.DropForeignKey(
                name: "FK_wallet_top_ups_wallets_AccountId",
                table: "wallet_top_ups");

            migrationBuilder.DropForeignKey(
                name: "FK_wallets_accounts_Id",
                table: "wallets");

            migrationBuilder.DropIndex(
                name: "IX_wallet_top_ups_AccountId",
                table: "wallet_top_ups");

            migrationBuilder.DropIndex(
                name: "IX_wallet_top_ups_ActorId",
                table: "wallet_top_ups");

            migrationBuilder.DropColumn(
                name: "Principal",
                table: "ledger_transactions");
        }
    }
}
