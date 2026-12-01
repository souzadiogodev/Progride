using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Treino.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "treino");

            migrationBuilder.CreateTable(
                name: "mesociclo",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origem = table.Column<string>(type: "text", nullable: false),
                    modelo_origem_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: true),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    fase = table.Column<string>(type: "text", nullable: false),
                    semanas_total = table.Column<int>(type: "integer", nullable: false),
                    data_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    briefing = table.Column<string>(type: "text", nullable: true),
                    metas = table.Column<string>(type: "jsonb", nullable: true),
                    escala_esforco = table.Column<string>(type: "text", nullable: false),
                    perfil_progressao_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mesociclo", x => x.id);
                    table.CheckConstraint("ck_mesociclo_escala", "escala_esforco IN ('sensacao3','rpe','rir','nenhuma')");
                    table.CheckConstraint("ck_mesociclo_origem", "origem IN ('manual','modelo','ia')");
                    table.CheckConstraint("ck_mesociclo_semanas", "semanas_total BETWEEN 1 AND 16");
                    table.CheckConstraint("ck_mesociclo_status", "status IN ('rascunho','publicado','ativo','encerrado')");
                });

            migrationBuilder.CreateTable(
                name: "semana",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    mesociclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    tipo = table.Column<string>(type: "text", nullable: false),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_semana", x => x.id);
                    table.CheckConstraint("ck_semana_tipo", "tipo IN ('normal','deload')");
                    table.ForeignKey(
                        name: "fk_semana_mesociclos_mesociclo_id",
                        column: x => x.mesociclo_id,
                        principalSchema: "treino",
                        principalTable: "mesociclo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sessao",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    mesociclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    dia_semana_sugerido = table.Column<int>(type: "integer", nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessao", x => x.id);
                    table.CheckConstraint("ck_sessao_dia", "dia_semana_sugerido BETWEEN 1 AND 7");
                    table.ForeignKey(
                        name: "fk_sessao_mesociclos_mesociclo_id",
                        column: x => x.mesociclo_id,
                        principalSchema: "treino",
                        principalTable: "mesociclo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exercicio_prescrito",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    grupo_superset = table.Column<string>(type: "text", nullable: true),
                    reps_min = table.Column<int>(type: "integer", nullable: true),
                    reps_max = table.Column<int>(type: "integer", nullable: true),
                    tempo_min_seg = table.Column<int>(type: "integer", nullable: true),
                    tempo_max_seg = table.Column<int>(type: "integer", nullable: true),
                    descanso_seg = table.Column<int>(type: "integer", nullable: true),
                    limite_esforco = table.Column<string>(type: "text", nullable: false),
                    cadencia = table.Column<string>(type: "text", nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    substituto_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exercicio_prescrito", x => x.id);
                    table.CheckConstraint("ck_exercicio_prescrito_limite", "limite_esforco IN ('pode_no_talo','ultima_no_talo','parar_no_apertado')");
                    table.ForeignKey(
                        name: "fk_exercicio_prescrito_sessao_sessao_id",
                        column: x => x.sessao_id,
                        principalSchema: "treino",
                        principalTable: "sessao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "serie_prescrita",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_prescrito_id = table.Column<Guid>(type: "uuid", nullable: false),
                    semana_numero = table.Column<int>(type: "integer", nullable: false),
                    numero_serie = table.Column<int>(type: "integer", nullable: false),
                    tipo_serie = table.Column<string>(type: "text", nullable: false),
                    intensidade_tipo = table.Column<string>(type: "text", nullable: false),
                    carga_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    intensidade_valor = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    tecnica = table.Column<string>(type: "text", nullable: true),
                    tecnica_params = table.Column<string>(type: "jsonb", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_serie_prescrita", x => x.id);
                    table.CheckConstraint("ck_serie_prescrita_intensidade", "intensidade_tipo IN ('carga','rpe','rir','pct_1rm','faixa_carga','livre')");
                    table.CheckConstraint("ck_serie_prescrita_tipo", "tipo_serie IN ('aquecimento','trabalho','back_off')");
                    table.ForeignKey(
                        name: "fk_serie_prescrita_exercicio_prescrito_exercicio_prescrito_id",
                        column: x => x.exercicio_prescrito_id,
                        principalSchema: "treino",
                        principalTable: "exercicio_prescrito",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_prescrito_exercicio_id",
                schema: "treino",
                table: "exercicio_prescrito",
                column: "exercicio_id");

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_prescrito_sessao_id",
                schema: "treino",
                table: "exercicio_prescrito",
                column: "sessao_id");

            migrationBuilder.CreateIndex(
                name: "ix_mesociclo_cliente_id_numero",
                schema: "treino",
                table: "mesociclo",
                columns: new[] { "cliente_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_mesociclo_um_ativo_por_cliente",
                schema: "treino",
                table: "mesociclo",
                column: "cliente_id",
                unique: true,
                filter: "status = 'ativo'");

            migrationBuilder.CreateIndex(
                name: "ix_semana_mesociclo_id_numero",
                schema: "treino",
                table: "semana",
                columns: new[] { "mesociclo_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_serie_prescrita_exercicio_prescrito_id_semana_numero_numero",
                schema: "treino",
                table: "serie_prescrita",
                columns: new[] { "exercicio_prescrito_id", "semana_numero", "numero_serie" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sessao_mesociclo_id",
                schema: "treino",
                table: "sessao",
                column: "mesociclo_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "semana",
                schema: "treino");

            migrationBuilder.DropTable(
                name: "serie_prescrita",
                schema: "treino");

            migrationBuilder.DropTable(
                name: "exercicio_prescrito",
                schema: "treino");

            migrationBuilder.DropTable(
                name: "sessao",
                schema: "treino");

            migrationBuilder.DropTable(
                name: "mesociclo",
                schema: "treino");
        }
    }
}
