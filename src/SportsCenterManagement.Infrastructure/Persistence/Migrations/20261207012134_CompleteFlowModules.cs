using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteFlowModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "freeze_reason",
                table: "subscriptions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "frozen_at",
                table: "subscriptions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "frozen_until",
                table: "subscriptions",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "member_checkins",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    member_id = table.Column<long>(type: "bigint", nullable: false),
                    subscription_id = table.Column<long>(type: "bigint", nullable: true),
                    class_booking_id = table.Column<long>(type: "bigint", nullable: true),
                    checked_in_by = table.Column<long>(type: "bigint", nullable: false),
                    checkin_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "ALLOWED"),
                    warning_message = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    checked_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    note = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_checkins", x => x.id);
                    table.ForeignKey(
                        name: "FK_member_checkins_class_bookings_class_booking_id",
                        column: x => x.class_booking_id,
                        principalTable: "class_bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_member_checkins_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_member_checkins_users_checked_in_by",
                        column: x => x.checked_in_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_member_checkins_users_member_id",
                        column: x => x.member_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "support_requests",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ticket_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    member_id = table.Column<long>(type: "bigint", nullable: false),
                    created_by = table.Column<long>(type: "bigint", nullable: false),
                    assigned_to = table.Column<long>(type: "bigint", nullable: true),
                    category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "OTHER"),
                    priority = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, defaultValue: "NORMAL"),
                    subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "PENDING"),
                    resolution_note = table.Column<string>(type: "text", nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_support_requests_users_assigned_to",
                        column: x => x.assigned_to,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_support_requests_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_support_requests_users_member_id",
                        column: x => x.member_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "idx_member_checkins_checked_in_at",
                table: "member_checkins",
                column: "checked_in_at");

            migrationBuilder.CreateIndex(
                name: "idx_member_checkins_member_date",
                table: "member_checkins",
                columns: new[] { "member_id", "checked_in_at" });

            migrationBuilder.CreateIndex(
                name: "IX_member_checkins_checked_in_by",
                table: "member_checkins",
                column: "checked_in_by");

            migrationBuilder.CreateIndex(
                name: "IX_member_checkins_class_booking_id",
                table: "member_checkins",
                column: "class_booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_member_checkins_subscription_id",
                table: "member_checkins",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "idx_support_requests_member",
                table: "support_requests",
                columns: new[] { "member_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "idx_support_requests_status_priority",
                table: "support_requests",
                columns: new[] { "status", "priority", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_support_requests_assigned_to",
                table: "support_requests",
                column: "assigned_to");

            migrationBuilder.CreateIndex(
                name: "IX_support_requests_created_by",
                table: "support_requests",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_support_requests_ticket_code",
                table: "support_requests",
                column: "ticket_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_checkins");

            migrationBuilder.DropTable(
                name: "support_requests");

            migrationBuilder.DropColumn(
                name: "freeze_reason",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "frozen_at",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "frozen_until",
                table: "subscriptions");
        }
    }
}
