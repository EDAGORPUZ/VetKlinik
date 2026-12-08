using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace VetKlinik.Data.Migrations
{
    /// <inheritdoc />
    public partial class KlinikCalismaSaatleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CalismaSaatleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Gun = table.Column<int>(type: "INTEGER", nullable: false),
                    Acik = table.Column<bool>(type: "INTEGER", nullable: false),
                    AcilisSaati = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    KapanisSaati = table.Column<TimeOnly>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalismaSaatleri", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "CalismaSaatleri",
                columns: new[] { "Id", "Acik", "AcilisSaati", "Gun", "KapanisSaati" },
                values: new object[,]
                {
                    { 1, false, new TimeOnly(9, 0, 0), 0, new TimeOnly(18, 0, 0) },
                    { 2, true, new TimeOnly(9, 0, 0), 1, new TimeOnly(18, 0, 0) },
                    { 3, true, new TimeOnly(9, 0, 0), 2, new TimeOnly(18, 0, 0) },
                    { 4, true, new TimeOnly(9, 0, 0), 3, new TimeOnly(18, 0, 0) },
                    { 5, true, new TimeOnly(9, 0, 0), 4, new TimeOnly(18, 0, 0) },
                    { 6, true, new TimeOnly(9, 0, 0), 5, new TimeOnly(18, 0, 0) },
                    { 7, true, new TimeOnly(10, 0, 0), 6, new TimeOnly(16, 0, 0) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalismaSaatleri_Gun",
                table: "CalismaSaatleri",
                column: "Gun",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalismaSaatleri");
        }
    }
}
