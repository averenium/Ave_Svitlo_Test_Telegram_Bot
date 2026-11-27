using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AVE.ElectricityBot.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupportDtek18Groups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "group_name",
                table: "schedule_history",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10);

            migrationBuilder.InsertData(
                table: "outage_groups",
                columns: new[] { "id", "dso_id", "group_no", "name", "subgroup" },
                values: new object[,]
                {
                    { (short)30171, 301, (short)7, "7.1", (short)1 },
                    { (short)30172, 301, (short)7, "7.2", (short)2 },
                    { (short)30181, 301, (short)8, "8.1", (short)1 },
                    { (short)30182, 301, (short)8, "8.2", (short)2 },
                    { (short)30191, 301, (short)9, "9.1", (short)1 },
                    { (short)30192, 301, (short)9, "9.2", (short)2 },
                    { (short)30201, 301, (short)10, "10.1", (short)1 },
                    { (short)30202, 301, (short)10, "10.2", (short)2 },
                    { (short)30211, 301, (short)11, "11.1", (short)1 },
                    { (short)30212, 301, (short)11, "11.2", (short)2 },
                    { (short)30221, 301, (short)12, "12.1", (short)1 },
                    { (short)30222, 301, (short)12, "12.2", (short)2 },
                    { (short)30231, 301, (short)13, "13.1", (short)1 },
                    { (short)30232, 301, (short)13, "13.2", (short)2 },
                    { (short)30241, 301, (short)14, "14.1", (short)1 },
                    { (short)30242, 301, (short)14, "14.2", (short)2 },
                    { (short)30251, 301, (short)15, "15.1", (short)1 },
                    { (short)30252, 301, (short)15, "15.2", (short)2 },
                    { (short)30261, 301, (short)16, "16.1", (short)1 },
                    { (short)30262, 301, (short)16, "16.2", (short)2 },
                    { (short)30271, 301, (short)17, "17.1", (short)1 },
                    { (short)30272, 301, (short)17, "17.2", (short)2 },
                    { (short)30281, 301, (short)18, "18.1", (short)1 },
                    { (short)30282, 301, (short)18, "18.2", (short)2 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30171);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30172);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30181);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30182);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30191);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30192);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30201);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30202);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30211);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30212);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30221);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30222);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30231);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30232);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30241);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30242);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30251);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30252);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30261);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30262);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30271);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30272);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30281);

            migrationBuilder.DeleteData(
                table: "outage_groups",
                keyColumn: "id",
                keyValue: (short)30282);

            migrationBuilder.AlterColumn<string>(
                name: "group_name",
                table: "schedule_history",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);
        }
    }
}
