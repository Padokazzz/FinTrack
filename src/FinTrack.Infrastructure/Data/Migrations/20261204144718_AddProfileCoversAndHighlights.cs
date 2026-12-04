using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileCoversAndHighlights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccentColor",
                table: "SocialProfiles",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "CoverPng",
                table: "SocialProfiles",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HighlightsJson",
                table: "SocialProfiles",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "PageColor",
                table: "SocialProfiles",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccentColor",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "CoverPng",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "HighlightsJson",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "PageColor",
                table: "SocialProfiles");
        }
    }
}
