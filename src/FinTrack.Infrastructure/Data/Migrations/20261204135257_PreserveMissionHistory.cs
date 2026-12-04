using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinTrack.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreserveMissionHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MissionCategory",
                table: "ExperienceEvents",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            // Freeze the classification already used by the historical catalog.
            migrationBuilder.Sql("""
                UPDATE "ExperienceEvents" AS event
                SET "MissionCategory" = catalog.category
                FROM (VALUES
                    ('cash-flow', 'finances'),
                    ('expense-categories', 'finances'),
                    ('cash-versus-income', 'finances'),
                    ('recurring-expenses', 'finances'),
                    ('inflation', 'learning'),
                    ('compound-interest', 'learning'),
                    ('revenue-profit', 'learning'),
                    ('emergency-fund', 'learning'),
                    ('liquidity', 'learning'),
                    ('diversification', 'learning'),
                    ('fixed-variable', 'market'),
                    ('portfolio-return', 'market'),
                    ('selic', 'market'),
                    ('etf', 'market'),
                    ('volatility', 'market'),
                    ('stocks-funds', 'market'),
                    ('goal-basics', 'goals'),
                    ('goal-progress', 'goals'),
                    ('simulation-assumptions', 'goals'),
                    ('review-transaction', 'finances'),
                    ('review-goal', 'goals'),
                    ('run-simulation', 'goals')
                ) AS catalog(activity, category)
                WHERE event."Key" LIKE 'mission:done:%'
                  AND event."Activity" = catalog.activity;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MissionCategory",
                table: "ExperienceEvents");
        }
    }
}
