using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Treino.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Execucao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sessao_executada",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semana_numero = table.Column<int>(type: "integer", nullable: false),
                    iniciada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    concluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    versao_mesociclo = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessao_executada", x => x.id);
                    table.CheckConstraint("ck_sessao_executada_semana", "semana_numero BETWEEN 1 AND 16");
                    table.CheckConstraint("ck_sessao_executada_status", "status IN ('em_andamento','concluida','parcial')");
                    table.ForeignKey(
                        name: "fk_sessao_executada_sessao_sessao_id",
                        column: x => x.sessao_id,
                        principalSchema: "treino",
                        principalTable: "sessao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "serie_executada",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sessao_executada_id = table.Column<Guid>(type: "uuid", nullable: false),
                    serie_prescrita_id = table.Column<Guid>(type: "uuid", nullable: true),
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_serie = table.Column<int>(type: "integer", nullable: false),
                    carga_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    reps = table.Column<int>(type: "integer", nullable: true),
                    tempo_seg = table.Column<int>(type: "integer", nullable: true),
                    esforco_valor = table.Column<string>(type: "text", nullable: true),
                    rir_normalizado = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    motivo_nao_realizada = table.Column<string>(type: "text", nullable: true),
                    corrige_serie_id = table.Column<Guid>(type: "uuid", nullable: true),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    recebida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_serie_executada", x => x.id);
                    table.CheckConstraint("ck_serie_executada_esforco", "esforco_valor IS NULL OR esforco_valor IN ('sobrou','apertado','no_talo')");
                    table.CheckConstraint("ck_serie_executada_nao_corrige_a_si", "corrige_serie_id IS NULL OR corrige_serie_id <> id");
                    table.CheckConstraint("ck_serie_executada_status", "status IN ('realizada','nao_realizada')");
                    table.ForeignKey(
                        name: "fk_serie_executada_serie_executada_corrige_serie_id",
                        column: x => x.corrige_serie_id,
                        principalSchema: "treino",
                        principalTable: "serie_executada",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_serie_executada_sessao_executada_sessao_executada_id",
                        column: x => x.sessao_executada_id,
                        principalSchema: "treino",
                        principalTable: "sessao_executada",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_serie_executada_corrige_serie_id",
                schema: "treino",
                table: "serie_executada",
                column: "corrige_serie_id");

            migrationBuilder.CreateIndex(
                name: "ix_serie_executada_exercicio_id_registrada_em",
                schema: "treino",
                table: "serie_executada",
                columns: new[] { "exercicio_id", "registrada_em" });

            migrationBuilder.CreateIndex(
                name: "ix_serie_executada_sessao_executada_id",
                schema: "treino",
                table: "serie_executada",
                column: "sessao_executada_id");

            migrationBuilder.CreateIndex(
                name: "ix_sessao_executada_cliente_id_iniciada_em",
                schema: "treino",
                table: "sessao_executada",
                columns: new[] { "cliente_id", "iniciada_em" });

            migrationBuilder.CreateIndex(
                name: "ix_sessao_executada_sessao_id",
                schema: "treino",
                table: "sessao_executada",
                column: "sessao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "serie_executada",
                schema: "treino");

            migrationBuilder.DropTable(
                name: "sessao_executada",
                schema: "treino");
        }
    }
}
