using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Calibra.Api.Migrations
{
    /// <inheritdoc />
    public partial class Sprint3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Appeals_OutcomeId",
                table: "Appeals");

            migrationBuilder.AddColumn<int>(
                name: "OutcomeRevision",
                table: "Appeals",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_Appeals_OutcomeId_AuthorId_OutcomeRevision",
                table: "Appeals",
                columns: new[] { "OutcomeId", "AuthorId", "OutcomeRevision" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_appeal_revision",
                table: "Appeals",
                sql: "\"OutcomeRevision\" >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_outcome_revision",
                table: "Outcomes",
                sql: "\"Revision\" >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_brier",
                table: "RewardEvents",
                sql: "\"Brier\" BETWEEN 0 AND 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reward_revision",
                table: "RewardEvents",
                sql: "\"OutcomeRevision\" >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_revision",
                table: "RewardEvents");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reward_brier",
                table: "RewardEvents");

            migrationBuilder.DropCheckConstraint(
                name: "ck_outcome_revision",
                table: "Outcomes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_appeal_revision",
                table: "Appeals");

            migrationBuilder.DropIndex(
                name: "IX_Appeals_OutcomeId_AuthorId_OutcomeRevision",
                table: "Appeals");

            migrationBuilder.DropColumn(
                name: "OutcomeRevision",
                table: "Appeals");

            migrationBuilder.CreateIndex(
                name: "IX_Appeals_OutcomeId",
                table: "Appeals",
                column: "OutcomeId");
        }
    }
}
