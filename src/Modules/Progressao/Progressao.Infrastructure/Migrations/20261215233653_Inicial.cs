using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Progressao.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "progressao");

            migrationBuilder.CreateTable(
                name: "decisao_progressao",
                schema: "progressao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mesociclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_prescrito_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semana_origem = table.Column<int>(type: "integer", nullable: false),
                    semana_destino = table.Column<int>(type: "integer", nullable: false),
                    series_destino = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    cargas_antes = table.Column<decimal?[]>(type: "numeric(6,2)[]", nullable: false),
                    cargas_depois = table.Column<decimal?[]>(type: "numeric(6,2)[]", nullable: false),
                    regra_aplicada = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    decidido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decidido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisao_progressao", x => x.id);
                    table.CheckConstraint("ck_decisao_semanas", "semana_origem >= 0 AND semana_destino >= 1");
                    table.CheckConstraint("ck_decisao_status", "status IN ('sugerida','aprovada','alterada','rejeitada')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_decisao_progressao_cliente_id_mesociclo_id_semana_destino",
                schema: "progressao",
                table: "decisao_progressao",
                columns: new[] { "cliente_id", "mesociclo_id", "semana_destino" });

            migrationBuilder.CreateIndex(
                name: "ix_decisao_progressao_exercicio_prescrito_id_semana_destino",
                schema: "progressao",
                table: "decisao_progressao",
                columns: new[] { "exercicio_prescrito_id", "semana_destino" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "decisao_progressao",
                schema: "progressao");
        }
    }
}
