using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academia.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "academia");

            migrationBuilder.CreateTable(
                name: "exercicio_evitado",
                schema: "academia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exercicio_evitado", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "perfil_academia",
                schema: "academia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    padrao = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_perfil_academia", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "incremento_equipamento",
                schema: "academia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    perfil_academia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_equipamento = table.Column<string>(type: "text", nullable: false),
                    incremento_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    carga_min_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    carga_max_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    valores_especificos = table.Column<decimal[]>(type: "numeric(6,2)[]", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_incremento_equipamento", x => x.id);
                    table.CheckConstraint("ck_incremento_tipo", "tipo_equipamento IN ('halter','barra','polia','maquina','anilha','peso_corporal','outro')");
                    table.ForeignKey(
                        name: "fk_incremento_equipamento_perfis_perfil_academia_id",
                        column: x => x.perfil_academia_id,
                        principalSchema: "academia",
                        principalTable: "perfil_academia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exercicio_evitado_usuario_id_exercicio_id",
                schema: "academia",
                table: "exercicio_evitado",
                columns: new[] { "usuario_id", "exercicio_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_incremento_equipamento_perfil_academia_id_tipo_equipamento",
                schema: "academia",
                table: "incremento_equipamento",
                columns: new[] { "perfil_academia_id", "tipo_equipamento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_perfil_academia_usuario_id",
                schema: "academia",
                table: "perfil_academia",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exercicio_evitado",
                schema: "academia");

            migrationBuilder.DropTable(
                name: "incremento_equipamento",
                schema: "academia");

            migrationBuilder.DropTable(
                name: "perfil_academia",
                schema: "academia");
        }
    }
}
