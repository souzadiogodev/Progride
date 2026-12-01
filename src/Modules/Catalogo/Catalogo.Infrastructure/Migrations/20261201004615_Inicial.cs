using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalogo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Busca sem acento no catálogo (EF.Functions.Unaccent)
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent SCHEMA public;");

            migrationBuilder.EnsureSchema(
                name: "catalogo");

            migrationBuilder.CreateTable(
                name: "equipamento",
                schema: "catalogo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    tipo = table.Column<string>(type: "text", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_equipamento", x => x.id);
                    table.CheckConstraint("ck_equipamento_tipo", "tipo IN ('halter','barra','polia','maquina','anilha','peso_corporal','outro')");
                });

            migrationBuilder.CreateTable(
                name: "grupo_muscular",
                schema: "catalogo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    codigo_malha3d = table.Column<string>(type: "text", nullable: false),
                    regiao = table.Column<string>(type: "text", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grupo_muscular", x => x.id);
                    table.CheckConstraint("ck_grupo_muscular_regiao", "regiao IN ('superior','inferior','core')");
                });

            migrationBuilder.CreateTable(
                name: "exercicio",
                schema: "catalogo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    equipamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    padrao_movimento = table.Column<string>(type: "text", nullable: false),
                    tipo_medida = table.Column<string>(type: "text", nullable: false),
                    multiarticular = table.Column<bool>(type: "boolean", nullable: false),
                    dicas_tecnicas = table.Column<string>(type: "text", nullable: true),
                    animacao_url = table.Column<string>(type: "text", nullable: true),
                    animacao_erro_url = table.Column<string>(type: "text", nullable: true),
                    miniatura_url = table.Column<string>(type: "text", nullable: true),
                    animacao_validada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exercicio", x => x.id);
                    table.CheckConstraint("ck_exercicio_tipo_medida", "tipo_medida IN ('carga_reps','reps','tempo')");
                    table.ForeignKey(
                        name: "fk_exercicio_equipamento_equipamento_id",
                        column: x => x.equipamento_id,
                        principalSchema: "catalogo",
                        principalTable: "equipamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exercicio_musculo",
                schema: "catalogo",
                columns: table => new
                {
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    grupo_muscular_id = table.Column<Guid>(type: "uuid", nullable: false),
                    papel = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exercicio_musculo", x => new { x.exercicio_id, x.grupo_muscular_id });
                    table.CheckConstraint("ck_exercicio_musculo_papel", "papel IN ('principal','secundario')");
                    table.ForeignKey(
                        name: "fk_exercicio_musculo_exercicios_exercicio_id",
                        column: x => x.exercicio_id,
                        principalSchema: "catalogo",
                        principalTable: "exercicio",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_exercicio_musculo_grupos_grupo_muscular_id",
                        column: x => x.grupo_muscular_id,
                        principalSchema: "catalogo",
                        principalTable: "grupo_muscular",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exercicio_substituto",
                schema: "catalogo",
                columns: table => new
                {
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    substituto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exercicio_substituto", x => new { x.exercicio_id, x.substituto_id });
                    table.ForeignKey(
                        name: "fk_exercicio_substituto_exercicio_substituto_id",
                        column: x => x.substituto_id,
                        principalSchema: "catalogo",
                        principalTable: "exercicio",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_exercicio_substituto_exercicios_exercicio_id",
                        column: x => x.exercicio_id,
                        principalSchema: "catalogo",
                        principalTable: "exercicio",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_equipamento_id",
                schema: "catalogo",
                table: "exercicio",
                column: "equipamento_id");

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_nome",
                schema: "catalogo",
                table: "exercicio",
                column: "nome");

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_musculo_grupo_muscular_id",
                schema: "catalogo",
                table: "exercicio_musculo",
                column: "grupo_muscular_id");

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_substituto_substituto_id",
                schema: "catalogo",
                table: "exercicio_substituto",
                column: "substituto_id");

            migrationBuilder.CreateIndex(
                name: "ix_grupo_muscular_codigo_malha3d",
                schema: "catalogo",
                table: "grupo_muscular",
                column: "codigo_malha3d",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exercicio_musculo",
                schema: "catalogo");

            migrationBuilder.DropTable(
                name: "exercicio_substituto",
                schema: "catalogo");

            migrationBuilder.DropTable(
                name: "grupo_muscular",
                schema: "catalogo");

            migrationBuilder.DropTable(
                name: "exercicio",
                schema: "catalogo");

            migrationBuilder.DropTable(
                name: "equipamento",
                schema: "catalogo");
        }
    }
}
