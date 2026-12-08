using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrustCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MinutesLastEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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
    }
}
