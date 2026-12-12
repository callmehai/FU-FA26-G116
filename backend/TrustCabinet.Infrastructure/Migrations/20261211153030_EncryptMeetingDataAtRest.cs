using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrustCabinet.Infrastructure.Migrations
{
    /// <summary>
    /// ADR-0105 — the summary, minutes and vote columns become text that holds either a value written before encryption or
    /// <c>enc:v1:…</c>; the values themselves are encrypted by the application and by <c>--encrypt-existing</c>, never here
    /// (the key is not in the database). A choice keeps its option, as text, in place of the foreign key.
    /// </summary>
    public partial class EncryptMeetingDataAtRest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_vote_choices_voting_options_voting_option_id",
                table: "vote_choices");

            migrationBuilder.DropCheckConstraint(
                name: "ck_voting_options_ballot_count",
                table: "voting_options");

            migrationBuilder.DropIndex(
                name: "ix_vote_choices_voting_option_id",
                table: "vote_choices");

            migrationBuilder.DropIndex(
                name: "ix_vote_choices_voting_session_id_voting_option_id",
                table: "vote_choices");

            migrationBuilder.RenameColumn(
                name: "voting_option_id",
                table: "vote_choices",
                newName: "voting_option");

            migrationBuilder.Sql("ALTER TABLE vote_choices ALTER COLUMN voting_option TYPE text USING voting_option::text;");

            migrationBuilder.AlterColumn<string>(
                name: "conclusion_note",
                table: "voting_sessions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "conclusion",
                table: "voting_sessions",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.Sql("ALTER TABLE voting_options ALTER COLUMN ballot_count TYPE text USING ballot_count::text;");

            migrationBuilder.AlterColumn<string>(
                name: "content",
                table: "meeting_summaries",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50000)",
                oldMaxLength: 50000);

            migrationBuilder.AlterColumn<string>(
                name: "rejection_reason",
                table: "meeting_minutes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "content",
                table: "meeting_minutes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(300000)",
                oldMaxLength: 300000);

            migrationBuilder.CreateIndex(
                name: "ix_vote_choices_voting_session_id",
                table: "vote_choices",
                column: "voting_session_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vote_choices_voting_session_id",
                table: "vote_choices");

            // Only while nothing is encrypted yet: an encrypted value does not cast back.
            migrationBuilder.Sql("ALTER TABLE vote_choices ALTER COLUMN voting_option TYPE uuid USING voting_option::uuid;");

            migrationBuilder.RenameColumn(
                name: "voting_option",
                table: "vote_choices",
                newName: "voting_option_id");

            migrationBuilder.AlterColumn<string>(
                name: "conclusion_note",
                table: "voting_sessions",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "conclusion",
                table: "voting_sessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.Sql("ALTER TABLE voting_options ALTER COLUMN ballot_count TYPE integer USING ballot_count::integer;");

            migrationBuilder.AlterColumn<string>(
                name: "content",
                table: "meeting_summaries",
                type: "character varying(50000)",
                maxLength: 50000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "rejection_reason",
                table: "meeting_minutes",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "content",
                table: "meeting_minutes",
                type: "character varying(300000)",
                maxLength: 300000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddCheckConstraint(
                name: "ck_voting_options_ballot_count",
                table: "voting_options",
                sql: "ballot_count >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_vote_choices_voting_option_id",
                table: "vote_choices",
                column: "voting_option_id");

            migrationBuilder.CreateIndex(
                name: "ix_vote_choices_voting_session_id_voting_option_id",
                table: "vote_choices",
                columns: new[] { "voting_session_id", "voting_option_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_vote_choices_voting_options_voting_option_id",
                table: "vote_choices",
                column: "voting_option_id",
                principalTable: "voting_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
