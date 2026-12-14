using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMessagingIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_NextAttemptAt_CreatedAt_Id",
                table: "OutboxMessages");

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAt",
                table: "OutboxMessages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Signature",
                table: "OutboxMessages",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Signature",
                table: "CsvReports",
                type: "bytea",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_NextAttemptAt_CreatedAt_Id",
                table: "OutboxMessages",
                columns: new[] { "NextAttemptAt", "CreatedAt", "Id" },
                filter: "\"ProcessedAt\" IS NULL AND \"RejectedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_NextAttemptAt_CreatedAt_Id",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "RejectedAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Signature",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Signature",
                table: "CsvReports");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_NextAttemptAt_CreatedAt_Id",
                table: "OutboxMessages",
                columns: new[] { "NextAttemptAt", "CreatedAt", "Id" },
                filter: "\"ProcessedAt\" IS NULL");
        }
    }
}
