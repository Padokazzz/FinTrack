using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandMarketAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MarketAlerts_Symbol_Enabled",
                table: "MarketAlerts");

            migrationBuilder.AddColumn<Guid>(
                name: "AssetId",
                table: "MarketAlerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoalId",
                table: "MarketAlerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "MarketAlerts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "MarketAlerts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "brapi");

            migrationBuilder.AlterColumn<decimal>(
                name: "Value",
                table: "MarketAlertOccurrences",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(24,10)",
                oldPrecision: 24,
                oldScale: 10);

            migrationBuilder.CreateIndex(
                name: "IX_MarketAlerts_AssetId",
                table: "MarketAlerts",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketAlerts_GoalId",
                table: "MarketAlerts",
                column: "GoalId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketAlerts_Kind_Enabled",
                table: "MarketAlerts",
                columns: new[] { "Kind", "Enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketAlerts_Source_Symbol_Enabled",
                table: "MarketAlerts",
                columns: new[] { "Source", "Symbol", "Enabled" });

            migrationBuilder.AddForeignKey(
                name: "FK_MarketAlerts_FinancialGoals_GoalId",
                table: "MarketAlerts",
                column: "GoalId",
                principalTable: "FinancialGoals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MarketAlerts_InvestmentAssets_AssetId",
                table: "MarketAlerts",
                column: "AssetId",
                principalTable: "InvestmentAssets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'fintrack_runtime') THEN
                        GRANT SELECT, INSERT, UPDATE ON "RecurrenceAmortizations" TO fintrack_runtime;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MarketAlerts_FinancialGoals_GoalId",
                table: "MarketAlerts");

            migrationBuilder.DropForeignKey(
                name: "FK_MarketAlerts_InvestmentAssets_AssetId",
                table: "MarketAlerts");

            migrationBuilder.DropIndex(
                name: "IX_MarketAlerts_AssetId",
                table: "MarketAlerts");

            migrationBuilder.DropIndex(
                name: "IX_MarketAlerts_GoalId",
                table: "MarketAlerts");

            migrationBuilder.DropIndex(
                name: "IX_MarketAlerts_Kind_Enabled",
                table: "MarketAlerts");

            migrationBuilder.DropIndex(
                name: "IX_MarketAlerts_Source_Symbol_Enabled",
                table: "MarketAlerts");

            migrationBuilder.DropColumn(
                name: "AssetId",
                table: "MarketAlerts");

            migrationBuilder.DropColumn(
                name: "GoalId",
                table: "MarketAlerts");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "MarketAlerts");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "MarketAlerts");

            migrationBuilder.AlterColumn<decimal>(
                name: "Value",
                table: "MarketAlertOccurrences",
                type: "numeric(24,10)",
                precision: 24,
                scale: 10,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.CreateIndex(
                name: "IX_MarketAlerts_Symbol_Enabled",
                table: "MarketAlerts",
                columns: new[] { "Symbol", "Enabled" });
        }
    }
}
