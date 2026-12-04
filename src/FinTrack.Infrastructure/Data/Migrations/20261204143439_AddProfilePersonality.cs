using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfilePersonality : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "Interests",
                table: "SocialProfiles",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<string>(
                name: "PinnedBadgeId",
                table: "SocialProfiles",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tagline",
                table: "SocialProfiles",
                type: "character varying(72)",
                maxLength: 72,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Interests",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "PinnedBadgeId",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "Tagline",
                table: "SocialProfiles");
        }
    }
}
