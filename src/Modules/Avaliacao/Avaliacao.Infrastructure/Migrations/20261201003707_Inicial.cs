using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avaliacao.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "avaliacao");

            migrationBuilder.CreateTable(
                name: "restricao",
                schema: "avaliacao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    grupo_muscular_id = table.Column<Guid>(type: "uuid", nullable: true),
                    regiao = table.Column<string>(type: "text", nullable: true),
                    descricao = table.Column<string>(type: "text", nullable: false),
                    orientacao = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    inicio_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolvida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resolvida_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_restricao", x => x.id);
                    table.CheckConstraint("ck_restricao_status", "status IN ('ativa','resolvida')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_restricao_usuario_id_status",
                schema: "avaliacao",
                table: "restricao",
                columns: new[] { "usuario_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "restricao",
                schema: "avaliacao");
        }
    }
}
