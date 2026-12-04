using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileFollows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProfileFollows",
                columns: table => new
                {
                    FollowerId = table.Column<Guid>(type: "uuid", nullable: false),
                    FollowedId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfileFollows", x => new { x.FollowerId, x.FollowedId });
                    table.CheckConstraint("CK_ProfileFollows_DifferentProfiles", " \"FollowerId\" <> \"FollowedId\" ");
                    table.ForeignKey(
                        name: "FK_ProfileFollows_SocialProfiles_FollowedId",
                        column: x => x.FollowedId,
                        principalTable: "SocialProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProfileFollows_SocialProfiles_FollowerId",
                        column: x => x.FollowerId,
                        principalTable: "SocialProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProfileFollows_FollowedId",
                table: "ProfileFollows",
                column: "FollowedId");

            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'fintrack_runtime') THEN
                        GRANT SELECT, INSERT, DELETE ON "ProfileFollows" TO fintrack_runtime;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProfileFollows");
        }
    }
}
