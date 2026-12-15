using System.Security.Claims;
using Academia.Application;
using Avaliacao.Application;
using Catalogo.Application;
using Identidade.Application;
using Microsoft.IdentityModel.JsonWebTokens;
using Treino.Application;

namespace Progride.Api.Endpoints;

public static class Endpoints
{
    public static Guid UsuarioId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    /// <summary>Converte erros de validação do domínio em 400 com a mensagem em português.</summary>
    public static async Task<IResult> Validar<T>(Func<Task<T>> acao)
    {
        try { return Results.Ok(await acao()); }
        catch (ArgumentException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
        catch (ErroValidacao e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
    }

    public static void MapIdentidade(this IEndpointRouteBuilder app)
    {
        static async Task<IResult> Executar<T>(Func<Task<T>> acao, int statusErro = StatusCodes.Status400BadRequest)
        {
            try { return Results.Ok(await acao()); }
            catch (ErroAutenticacao e) { return Results.Problem(e.Message, statusCode: statusErro); }
        }

        var auth = app.MapGroup("/auth");
        auth.MapPost("/registrar", (RegistrarRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
            Executar(() => s.RegistrarAsync(req, ct))).RequireRateLimiting("auth");
        auth.MapPost("/login", (LoginRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
            Executar(() => s.LoginAsync(req, ct))).RequireRateLimiting("auth");
        auth.MapPost("/renovar", (RenovarRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
            Executar(() => s.RenovarAsync(req, ct), StatusCodes.Status401Unauthorized));
        auth.MapPost("/sair", async (SairRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
        {
            await s.SairAsync(req, ct);
            return Results.NoContent();
        });

        app.MapGet("/eu", async (ClaimsPrincipal user, ServicoAutenticacao s, CancellationToken ct) =>
        {
            var perfil = await s.ObterPerfilAsync(user.UsuarioId(), ct);
            return perfil is null ? Results.NotFound() : Results.Ok(perfil);
        }).RequireAuthorization();
    }

    public static void MapCatalogo(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/catalogo").RequireAuthorization();
        g.MapGet("/exercicios", async (string? busca, ClaimsPrincipal user, IConsultaCatalogo c, CancellationToken ct) =>
            Results.Ok(await c.ListarAsync(busca, user.UsuarioId(), ct)));
        g.MapGet("/grupos-musculares", async (IConsultaCatalogo c, CancellationToken ct) =>
            Results.Ok(await c.GruposAsync(ct)));
    }

    public static void MapAcademia(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/academia").RequireAuthorization();
        g.MapGet("/perfil", async (ClaimsPrincipal user, ServicoAcademia s, CancellationToken ct) =>
            Results.Ok(await s.ObterPerfilAsync(user.UsuarioId(), ct)));
        g.MapPut("/perfil/incrementos", (IncrementoDto dto, ClaimsPrincipal user, ServicoAcademia s, CancellationToken ct) =>
            Validar(() => s.DefinirIncrementoAsync(user.UsuarioId(), dto, ct)));

        g.MapGet("/exercicios-evitados", async (ClaimsPrincipal user, ServicoAcademia s, CancellationToken ct) =>
            Results.Ok(await s.ListarEvitadosAsync(user.UsuarioId(), ct)));
        g.MapPut("/exercicios-evitados/{exercicioId:guid}", async (Guid exercicioId, MotivoDto? corpo, ClaimsPrincipal user,
            ServicoAcademia s, IConsultaCatalogo catalogo, CancellationToken ct) =>
        {
            if ((await catalogo.ObterAsync([exercicioId], ct)).Count == 0) return Results.NotFound();
            await s.EvitarAsync(user.UsuarioId(), exercicioId, corpo?.Motivo, ct);
            return Results.NoContent();
        });
        g.MapDelete("/exercicios-evitados/{exercicioId:guid}", async (Guid exercicioId, ClaimsPrincipal user, ServicoAcademia s, CancellationToken ct) =>
        {
            await s.DeixarDeEvitarAsync(user.UsuarioId(), exercicioId, ct);
            return Results.NoContent();
        });
    }

    public static void MapAvaliacao(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/restricoes").RequireAuthorization();
        g.MapGet("/", async (ClaimsPrincipal user, ServicoRestricoes s, CancellationToken ct) =>
            Results.Ok(await s.ListarAsync(user.UsuarioId(), ct)));
        g.MapPost("/", (NovaRestricao n, ClaimsPrincipal user, ServicoRestricoes s, CancellationToken ct) =>
            Validar(() => s.CriarAsync(user.UsuarioId(), n, ct)));
        g.MapPost("/{id:guid}/resolver", async (Guid id, ClaimsPrincipal user, ServicoRestricoes s, CancellationToken ct) =>
            await s.ResolverAsync(user.UsuarioId(), id, ct) is { } r ? Results.Ok(r) : Results.NotFound());
    }

    public static void MapTreino(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/mesociclos").RequireAuthorization();
        g.MapGet("/", async (ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
            Results.Ok(await s.ListarAsync(user.UsuarioId(), ct)));
        g.MapGet("/ativo", async (ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
            await s.AtivoAsync(user.UsuarioId(), ct) is { } m ? Results.Ok(m) : Results.NoContent());
        g.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
            await s.ObterAsync(user.UsuarioId(), id, ct) is { } m ? Results.Ok(m) : Results.NotFound());
        g.MapPost("/", (NovoMesociclo n, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
            Validar(() => s.CriarAsync(user.UsuarioId(), n, ct)));
        g.MapPut("/{id:guid}", async (Guid id, EdicaoMesocicloDto e, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
        {
            try { return await s.EditarAsync(user.UsuarioId(), id, e, ct) is { } r ? Results.Ok(r) : Results.NotFound(); }
            catch (Exception ex) when (ex is ErroValidacao or ArgumentException) { return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest); }
        });
        g.MapPost("/{id:guid}/ativar", async (Guid id, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
        {
            try { return await s.AtivarAsync(user.UsuarioId(), id, ct) is { } r ? Results.Ok(r) : Results.NotFound(); }
            catch (ArgumentException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
        });
    }

    public static void MapExecucao(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/treino/execucoes").RequireAuthorization();
        // ADR-004 / RN-039C: lote idempotente (upsert por id gerado no app)
        g.MapPost("/lote", (LoteExecucao lote, ClaimsPrincipal user, ServicoExecucao s, CancellationToken ct) =>
            Validar(() => s.ReceberLoteAsync(user.UsuarioId(), lote, ct)));
        g.MapGet("/recentes", async (int? dias, ClaimsPrincipal user, ServicoExecucao s, CancellationToken ct) =>
            Results.Ok(await s.RecentesAsync(user.UsuarioId(), dias ?? 30, ct)));
    }

    public record MotivoDto(string? Motivo);
}
