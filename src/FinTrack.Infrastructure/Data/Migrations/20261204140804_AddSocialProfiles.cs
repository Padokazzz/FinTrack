using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSocialProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SocialProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Username = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Bio = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: false),
                    Visible = table.Column<bool>(type: "boolean", nullable: false),
                    ShowBadges = table.Column<bool>(type: "boolean", nullable: false),
                    AvatarPng = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocialProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_SocialProfiles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProfileApplause",
                columns: table => new
                {
                    SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfileApplause", x => new { x.SenderId, x.RecipientId });
                    table.CheckConstraint("CK_ProfileApplause_DifferentProfiles", " \"SenderId\" <> \"RecipientId\" ");
                    table.ForeignKey(
                        name: "FK_ProfileApplause_SocialProfiles_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "SocialProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProfileApplause_SocialProfiles_SenderId",
                        column: x => x.SenderId,
                        principalTable: "SocialProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProfileApplause_RecipientId",
                table: "ProfileApplause",
                column: "RecipientId");

            migrationBuilder.CreateIndex(
                name: "IX_SocialProfiles_Username",
                table: "SocialProfiles",
                column: "Username",
                unique: true);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'fintrack_runtime') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON "SocialProfiles", "ProfileApplause" TO fintrack_runtime;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProfileApplause");

            migrationBuilder.DropTable(
                name: "SocialProfiles");
        }
    }
}
