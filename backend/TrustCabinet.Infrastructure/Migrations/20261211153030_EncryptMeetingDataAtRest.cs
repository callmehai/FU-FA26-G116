using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrustCabinet.Infrastructure.Migrations
{
    /// <summary>
    /// ADR-0105 — the summary, minutes and vote columns become text that holds either a value written before encryption or
    /// <c>enc:v1:…</c>; the values themselves are encrypted by the application and by <c>--encrypt-existing</c>, never here
    /// (the key is not in the database). A choice keeps its option, as text, in place of the foreign key.
    /// <para>
    /// deploy: not-additive — the previous version cannot count a ballot on this schema. The deploy workflow looks for these
    /// words: it stops the app before migrating and restores the backup if it has to go back (deploy/README.md).
    /// </para>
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

        /// <summary>
        /// Only for a database nothing encrypted was written to: neither by <c>--encrypt-existing</c> nor by the app, which
        /// encrypts whatever it saves. After that the one way back is the <c>pg_dump</c> taken before the deploy
        /// (deploy/README.md), so this refuses, rather than leave ciphertext in columns the previous version shows as text.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM vote_choices WHERE voting_option LIKE 'enc:v1:%')
                        OR EXISTS (SELECT 1 FROM voting_options WHERE ballot_count LIKE 'enc:v1:%')
                        OR EXISTS (SELECT 1 FROM voting_sessions WHERE conclusion LIKE 'enc:v1:%' OR conclusion_note LIKE 'enc:v1:%')
                        OR EXISTS (SELECT 1 FROM meeting_summaries WHERE content LIKE 'enc:v1:%')
                        OR EXISTS (SELECT 1 FROM meeting_minutes WHERE content LIKE 'enc:v1:%' OR rejection_reason LIKE 'enc:v1:%')
                    THEN RAISE EXCEPTION 'EncryptMeetingDataAtRest cannot be undone once data is encrypted: restore the pg_dump taken before the deploy';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "ix_vote_choices_voting_session_id",
                table: "vote_choices");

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
