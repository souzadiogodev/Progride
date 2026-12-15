using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Treino.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OcorrenciaDor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ocorrencia_dor",
                schema: "treino",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    serie_executada_id = table.Column<Guid>(type: "uuid", nullable: true),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    notificado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ocorrencia_dor", x => x.id);
                    table.CheckConstraint("ck_ocorrencia_dor_descricao", "char_length(descricao) BETWEEN 1 AND 500");
                    table.ForeignKey(
                        name: "fk_ocorrencia_dor_serie_executada_serie_executada_id",
                        column: x => x.serie_executada_id,
                        principalSchema: "treino",
                        principalTable: "serie_executada",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ocorrencia_dor_cliente_id_registrada_em",
                schema: "treino",
                table: "ocorrencia_dor",
                columns: new[] { "cliente_id", "registrada_em" });

            migrationBuilder.CreateIndex(
                name: "ix_ocorrencia_dor_serie_executada_id",
                schema: "treino",
                table: "ocorrencia_dor",
                column: "serie_executada_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ocorrencia_dor",
                schema: "treino");
        }
    }
}
