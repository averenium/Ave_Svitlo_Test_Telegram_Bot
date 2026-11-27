using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AVE.ElectricityBot.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutageEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "light_point_overrides",
                columns: table => new
                {
                    channel_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    group_id = table.Column<short>(type: "smallint", nullable: true),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_light_point_overrides", x => x.channel_id);
                    table.ForeignKey(
                        name: "fk_light_point_overrides_outage_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "outage_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outage_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    dso_id = table.Column<int>(type: "integer", nullable: false),
                    group_id = table.Column<short>(type: "smallint", nullable: true),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    confidence = table.Column<int>(type: "integer", nullable: false),
                    end_reason = table.Column<int>(type: "integer", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outage_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_outage_events_outage_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "outage_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outage_event_sources",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    event_id = table.Column<long>(type: "bigint", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    detected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    channel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    message_id = table.Column<long>(type: "bigint", nullable: true),
                    excerpt = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outage_event_sources", x => x.id);
                    table.ForeignKey(
                        name: "fk_outage_event_sources_outage_events_event_id",
                        column: x => x.event_id,
                        principalTable: "outage_events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_light_point_overrides_group_id",
                table: "light_point_overrides",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_outage_event_sources_event_id_source_kind",
                table: "outage_event_sources",
                columns: new[] { "event_id", "source", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outage_events_dso_id_ended_at",
                table: "outage_events",
                columns: new[] { "dso_id", "ended_at" });

            migrationBuilder.CreateIndex(
                name: "ix_outage_events_group_id",
                table: "outage_events",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_outage_events_started_at",
                table: "outage_events",
                column: "started_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "light_point_overrides");

            migrationBuilder.DropTable(
                name: "outage_event_sources");

            migrationBuilder.DropTable(
                name: "outage_events");
        }
    }
}
