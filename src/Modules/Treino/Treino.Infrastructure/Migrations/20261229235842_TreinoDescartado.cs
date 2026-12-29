using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Treino.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TreinoDescartado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sessao_executada_status",
                schema: "treino",
                table: "sessao_executada");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessao_executada_status",
                schema: "treino",
                table: "sessao_executada",
                sql: "status IN ('em_andamento','concluida','parcial','descartada')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sessao_executada_status",
                schema: "treino",
                table: "sessao_executada");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessao_executada_status",
                schema: "treino",
                table: "sessao_executada",
                sql: "status IN ('em_andamento','concluida','parcial')");
        }
    }
}
