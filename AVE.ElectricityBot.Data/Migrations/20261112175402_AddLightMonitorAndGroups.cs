using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AVE.ElectricityBot.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLightMonitorAndGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "dso_id",
                table: "schedule_history",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "group_id",
                table: "schedule_history",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "outage_groups",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    dso_id = table.Column<int>(type: "integer", nullable: false),
                    group_no = table.Column<short>(type: "smallint", nullable: false),
                    subgroup = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outage_groups", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "light_point_status_changes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    channel_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    status_since = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    observed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    group_id = table.Column<short>(type: "smallint", nullable: true),
                    dso_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_light_point_status_changes", x => x.id);
                    table.ForeignKey(
                        name: "fk_light_point_status_changes_outage_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "outage_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "light_points",
                columns: table => new
                {
                    channel_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    street = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    group_id = table.Column<short>(type: "smallint", nullable: true),
                    dso_id = table.Column<int>(type: "integer", nullable: true),
                    group_raw = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    status_since = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    observed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    subscribers = table.Column<int>(type: "integer", nullable: true),
                    first_seen_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_light_points", x => x.channel_id);
                    table.ForeignKey(
                        name: "fk_light_points_outage_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "outage_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "outage_groups",
                columns: new[] { "id", "dso_id", "group_no", "name", "subgroup" },
                values: new object[,]
                {
                    { (short)30111, 301, (short)1, "1.1", (short)1 },
                    { (short)30112, 301, (short)1, "1.2", (short)2 },
                    { (short)30121, 301, (short)2, "2.1", (short)1 },
                    { (short)30122, 301, (short)2, "2.2", (short)2 },
                    { (short)30131, 301, (short)3, "3.1", (short)1 },
                    { (short)30132, 301, (short)3, "3.2", (short)2 },
                    { (short)30141, 301, (short)4, "4.1", (short)1 },
                    { (short)30142, 301, (short)4, "4.2", (short)2 },
                    { (short)30151, 301, (short)5, "5.1", (short)1 },
                    { (short)30152, 301, (short)5, "5.2", (short)2 },
                    { (short)30161, 301, (short)6, "6.1", (short)1 },
                    { (short)30162, 301, (short)6, "6.2", (short)2 },
                    { (short)30311, 303, (short)1, "1.1", (short)1 },
                    { (short)30312, 303, (short)1, "1.2", (short)2 },
                    { (short)30321, 303, (short)2, "2.1", (short)1 },
                    { (short)30322, 303, (short)2, "2.2", (short)2 },
                    { (short)30331, 303, (short)3, "3.1", (short)1 },
                    { (short)30332, 303, (short)3, "3.2", (short)2 },
                    { (short)30341, 303, (short)4, "4.1", (short)1 },
                    { (short)30342, 303, (short)4, "4.2", (short)2 },
                    { (short)30351, 303, (short)5, "5.1", (short)1 },
                    { (short)30352, 303, (short)5, "5.2", (short)2 },
                    { (short)30361, 303, (short)6, "6.1", (short)1 },
                    { (short)30362, 303, (short)6, "6.2", (short)2 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_schedule_history_group_id_schedule_date_recorded_at",
                table: "schedule_history",
                columns: new[] { "group_id", "schedule_date", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_light_point_status_changes_channel_id_status_since_status",
                table: "light_point_status_changes",
                columns: new[] { "channel_id", "status_since", "status" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_light_point_status_changes_group_id_status_since",
                table: "light_point_status_changes",
                columns: new[] { "group_id", "status_since" });

            migrationBuilder.CreateIndex(
                name: "ix_light_points_group_id",
                table: "light_points",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_light_points_last_seen_at",
                table: "light_points",
                column: "last_seen_at");

            migrationBuilder.CreateIndex(
                name: "ix_outage_groups_dso_id_name",
                table: "outage_groups",
                columns: new[] { "dso_id", "name" },
                unique: true);

            // Заповнити dso_id і group_id для наявної історії з назви групи ("5.1 (ДТЕК)" / "5.2 (ЦЕК)").
            // Рядки без суфікса DSO (старі записи) лишаються з null.
            migrationBuilder.Sql("""
                UPDATE schedule_history
                SET dso_id = CASE
                    WHEN group_name LIKE '%(ДТЕК)%' THEN 301
                    WHEN group_name LIKE '%(ЦЕК)%' THEN 303
                END
                WHERE dso_id IS NULL;

                UPDATE schedule_history h
                SET group_id = g.id
                FROM outage_groups g
                WHERE h.group_id IS NULL
                  AND h.dso_id = g.dso_id
                  AND split_part(h.group_name, ' ', 1) = g.name;
                """);

            migrationBuilder.AddForeignKey(
                name: "fk_schedule_history_outage_groups_group_id",
                table: "schedule_history",
                column: "group_id",
                principalTable: "outage_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_schedule_history_outage_groups_group_id",
                table: "schedule_history");

            migrationBuilder.DropTable(
                name: "light_point_status_changes");

            migrationBuilder.DropTable(
                name: "light_points");

            migrationBuilder.DropTable(
                name: "outage_groups");

            migrationBuilder.DropIndex(
                name: "ix_schedule_history_group_id_schedule_date_recorded_at",
                table: "schedule_history");

            migrationBuilder.DropColumn(
                name: "dso_id",
                table: "schedule_history");

            migrationBuilder.DropColumn(
                name: "group_id",
                table: "schedule_history");
        }
    }
}
