using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrustCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VoiceIdProvisionalConsentAndRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expiry_warned_at",
                table: "voice_samples",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmed_at",
                table: "voice_consents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "granted_by_id",
                table: "voice_consents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_voice_consents_granted_by_id",
                table: "voice_consents",
                column: "granted_by_id");

            migrationBuilder.AddForeignKey(
                name: "fk_voice_consents_users_granted_by_id",
                table: "voice_consents",
                column: "granted_by_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_voice_consents_users_granted_by_id",
                table: "voice_consents");

            migrationBuilder.DropIndex(
                name: "ix_voice_consents_granted_by_id",
                table: "voice_consents");

            migrationBuilder.DropColumn(
                name: "expiry_warned_at",
                table: "voice_samples");

            migrationBuilder.DropColumn(
                name: "confirmed_at",
                table: "voice_consents");

            migrationBuilder.DropColumn(
                name: "granted_by_id",
                table: "voice_consents");
        }
    }
}
