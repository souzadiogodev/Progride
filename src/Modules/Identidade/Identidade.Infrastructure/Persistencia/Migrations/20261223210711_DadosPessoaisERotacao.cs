using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identidade.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DadosPessoaisERotacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "altura_cm",
                schema: "identidade",
                table: "usuario",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "dias_por_semana",
                schema: "identidade",
                table: "usuario",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "experiencia",
                schema: "identidade",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "objetivo",
                schema: "identidade",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "onboarding_em",
                schema: "identidade",
                table: "usuario",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rotacionado_em",
                schema: "identidade",
                table: "refresh_token",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_dias_por_semana",
                schema: "identidade",
                table: "usuario",
                sql: "dias_por_semana BETWEEN 1 AND 7");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_experiencia",
                schema: "identidade",
                table: "usuario",
                sql: "experiencia IN ('iniciante','intermediario','avancado')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_objetivo",
                schema: "identidade",
                table: "usuario",
                sql: "objetivo IN ('hipertrofia','secar','manutencao','forca')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_sexo",
                schema: "identidade",
                table: "usuario",
                sql: "sexo IN ('feminino','masculino','outro')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_dias_por_semana",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_experiencia",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_objetivo",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_sexo",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "altura_cm",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "dias_por_semana",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "experiencia",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "objetivo",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "onboarding_em",
                schema: "identidade",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "rotacionado_em",
                schema: "identidade",
                table: "refresh_token");
        }
    }
}
