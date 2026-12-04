using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileAppearance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvatarStyle",
                table: "SocialProfiles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "photo");

            migrationBuilder.AddColumn<string>(
                name: "Cover",
                table: "SocialProfiles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "horizonte");

            migrationBuilder.AddColumn<string>(
                name: "Palette",
                table: "SocialProfiles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "mata");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvatarStyle",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "Cover",
                table: "SocialProfiles");

            migrationBuilder.DropColumn(
                name: "Palette",
                table: "SocialProfiles");
        }
    }
}
