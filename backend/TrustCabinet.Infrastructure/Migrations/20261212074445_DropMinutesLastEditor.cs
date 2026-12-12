using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrustCabinet.Infrastructure.Migrations
{
    /// <summary>
    /// ADR-0106 — the Chair issues the minutes at any time after the meeting has ended, whoever wrote them last (PO
    /// 12/12/2026), so the last editor of a revision (migration <c>MinutesLastEditor</c>) is no longer stored.
    /// <para>
    /// deploy: not-additive — the previous version writes <c>last_edited_by_id</c> when it builds, saves or corrects the
    /// minutes and reads it to decide whether the Chair may issue, so it cannot run on this schema. The deploy workflow looks
    /// for these words: it stops the app before migrating and restores the backup if it has to go back (deploy/README.md).
    /// </para>
    /// </summary>
    public partial class DropMinutesLastEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_meeting_minutes_users_last_edited_by_id",
                table: "meeting_minutes");

            migrationBuilder.DropIndex(
                name: "ix_meeting_minutes_last_edited_by_id",
                table: "meeting_minutes");

            migrationBuilder.DropColumn(
                name: "last_edited_by_id",
                table: "meeting_minutes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "last_edited_by_id",
                table: "meeting_minutes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_meeting_minutes_last_edited_by_id",
                table: "meeting_minutes",
                column: "last_edited_by_id");

            migrationBuilder.AddForeignKey(
                name: "fk_meeting_minutes_users_last_edited_by_id",
                table: "meeting_minutes",
                column: "last_edited_by_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
