using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IA.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MemoriaDoPersonal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ia");

            migrationBuilder.CreateTable(
                name: "acompanhamento",
                schema: "ia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    iniciado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    encerrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    diario = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    pode_ter_saude = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acompanhamento", x => x.id);
                    table.CheckConstraint("ck_acompanhamento_encerrado_com_diario", "(encerrado_em IS NULL) = (diario IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "ficha_atleta",
                schema: "ia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    conteudo = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    pode_ter_saude = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ficha_atleta", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_acompanhamento_usuario_id_encerrado_em",
                schema: "ia",
                table: "acompanhamento",
                columns: new[] { "usuario_id", "encerrado_em" });

            migrationBuilder.CreateIndex(
                name: "ux_acompanhamento_um_aberto_por_usuario",
                schema: "ia",
                table: "acompanhamento",
                column: "usuario_id",
                unique: true,
                filter: "encerrado_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_ficha_atleta_usuario_id_versao",
                schema: "ia",
                table: "ficha_atleta",
                columns: new[] { "usuario_id", "versao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acompanhamento",
                schema: "ia");

            migrationBuilder.DropTable(
                name: "ficha_atleta",
                schema: "ia");
        }
    }
}
