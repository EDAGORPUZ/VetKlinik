using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetKlinik.Data.Migrations
{
    /// <inheritdoc />
    public partial class McpErisimAnahtarlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "McpErisimAnahtarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KullaniciId = table.Column<string>(type: "TEXT", nullable: false),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    AnahtarOzeti = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    OnEk = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                    OlusturulmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SonKullanimTarihi = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_McpErisimAnahtarlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_McpErisimAnahtarlari_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_McpErisimAnahtarlari_AnahtarOzeti",
                table: "McpErisimAnahtarlari",
                column: "AnahtarOzeti",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_McpErisimAnahtarlari_KullaniciId",
                table: "McpErisimAnahtarlari",
                column: "KullaniciId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "McpErisimAnahtarlari");
        }
    }
}
