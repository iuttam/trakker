using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trakker.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCoachRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "coach_recommendations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recommendation_date = table.Column<DateOnly>(type: "date", nullable: false),
                    last_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    summary = table.Column<string>(type: "text", nullable: false),
                    suggested_routine_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coach_recommendations", x => x.id);
                    table.ForeignKey(
                        name: "FK_coach_recommendations_routines_suggested_routine_id",
                        column: x => x.suggested_routine_id,
                        principalTable: "routines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_coach_recommendations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_coach_recommendations_workout_sessions_last_session_id",
                        column: x => x.last_session_id,
                        principalTable: "workout_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_coach_recommendations_last_session_id",
                table: "coach_recommendations",
                column: "last_session_id");

            migrationBuilder.CreateIndex(
                name: "IX_coach_recommendations_suggested_routine_id",
                table: "coach_recommendations",
                column: "suggested_routine_id");

            migrationBuilder.CreateIndex(
                name: "IX_coach_recommendations_user_id_recommendation_date",
                table: "coach_recommendations",
                columns: new[] { "user_id", "recommendation_date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coach_recommendations");
        }
    }
}
