using System.Security.Claims;
using Academia.Application;
using Avaliacao.Application;
using Catalogo.Application;
using IA.Application;
using Identidade.Application;
using Microsoft.IdentityModel.JsonWebTokens;
using Progressao.Application;
using Treino.Application;

namespace Progride.Api.Endpoints;

public static class Endpoints
{
    public static Guid UsuarioId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    /// <summary>Sessão (refresh token) emitida junto com este acesso.</summary>
    private static Guid? SessaoId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sid), out var id) ? id : null;

    /// <summary>Converte erros de validação do domínio em 400 com a mensagem em português.</summary>
    public static async Task<IResult> Validar<T>(Func<Task<T>> acao)
    {
        try { return Results.Ok(await acao()); }
        catch (ArgumentException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
        catch (ErroValidacao e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
    }

    /// <summary>Como <see cref="Validar{T}"/>, mas null vira 404.</summary>
    public static async Task<IResult> ValidarOuNaoEncontrado<T>(Func<Task<T?>> acao) where T : class
    {
        try { return await acao() is { } r ? Results.Ok(r) : Results.NotFound(); }
        catch (ArgumentException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
        catch (ErroValidacao e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
    }

    /// <summary>RN-003: sem o consentimento específico, a API não grava dado de saúde.</summary>
    private static async Task<IResult> ComConsentimentoSaude(Guid usuarioId, ServicoPerfil perfil, CancellationToken ct, Func<Task<IResult>> acao) =>
        await perfil.ConsentiuSaudeAsync(usuarioId, ct)
            ? await acao()
            : Results.Problem("Autorize o uso dos seus dados de saúde no Perfil para registrar isto.", statusCode: StatusCodes.Status403Forbidden);

    /// <summary>M2: motor de progressão e revisão (T09, RN-043 a RN-049G).</summary>
    public static void MapProgressao(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/progressao").RequireAuthorization();
        g.MapGet("/pendente", async (ClaimsPrincipal user, ServicoProgressao s, CancellationToken ct) =>
            await s.PendenteAsync(user.UsuarioId(), ct) is { } p ? Results.Ok(p) : Results.NoContent());
        g.MapGet("/revisao", (Guid? mesocicloId, int? semana, ClaimsPrincipal user, ServicoProgressao s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.RevisaoAsync(user.UsuarioId(), mesocicloId, semana, ct)));
        g.MapPost("/decisoes/{id:guid}", (Guid id, AcaoDecisaoDto acao, ClaimsPrincipal user, ServicoProgressao s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.DecidirAsync(user.UsuarioId(), id, acao, ct)));
        g.MapPost("/mesociclos/{id:guid}/semanas/{semana:int}/aceitar-todas", (Guid id, int semana, ClaimsPrincipal user, ServicoProgressao s, CancellationToken ct) =>
            Validar(async () => new { aceitas = await s.AceitarTodasAsync(user.UsuarioId(), id, semana, ct) }));
        g.MapPost("/mesociclos/{id:guid}/proximo-mes", (Guid id, bool? deload, ClaimsPrincipal user, ServicoProgressao s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.GerarProximoMesAsync(user.UsuarioId(), id, deload ?? false, ct)));
    }

    public static void MapIdentidade(this IEndpointRouteBuilder app)
    {
        static async Task<IResult> Executar<T>(Func<Task<T>> acao, int statusErro = StatusCodes.Status400BadRequest)
        {
            try { return Results.Ok(await acao()); }
            catch (ErroAutenticacao e) { return Results.Problem(e.Message, statusCode: statusErro); }
        }

        var auth = app.MapGroup("/auth").AllowAnonymous();
        auth.MapPost("/registrar", (RegistrarRequisicao req, ServicoAutenticacao s, IConfiguration config, CancellationToken ct) =>
            config.GetValue("Cadastro:Aberto", true)
                ? Executar(() => s.RegistrarAsync(req, ct))
                : Task.FromResult(Results.Problem("O cadastro está fechado no momento.", statusCode: StatusCodes.Status403Forbidden)))
            .RequireRateLimiting(Seguranca.PoliticaAuth);
        auth.MapPost("/login", async (LoginRequisicao req, ServicoAutenticacao s, LimitadorPorConta limite, HttpContext http,
            ILoggerFactory logs, CancellationToken ct) =>
        {
            var log = logs.CreateLogger("Progride.Login");
            if (!limite.Permite(req.Email))
            {
                log.LogWarning("Login bloqueado por excesso de tentativas na conta. Origem {Origem}", Seguranca.Origem(http));
                return Results.Problem("Muitas tentativas. Aguarde alguns minutos.", statusCode: StatusCodes.Status429TooManyRequests);
            }
            try { return Results.Ok(await s.LoginAsync(req, ct)); }
            catch (ErroAutenticacao e)
            {
                log.LogWarning("Login recusado. Origem {Origem}", Seguranca.Origem(http)); // sem o e-mail: dado pessoal
                return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        }).RequireRateLimiting(Seguranca.PoliticaAuth);
        auth.MapPost("/renovar", (RenovarRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
            Executar(() => s.RenovarAsync(req, ct), StatusCodes.Status401Unauthorized)).RequireRateLimiting(Seguranca.PoliticaSessao);
        auth.MapPost("/sair", async (SairRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
        {
            await s.SairAsync(req, ct);
            return Results.NoContent();
        }).RequireRateLimiting(Seguranca.PoliticaSessao);

        var eu = app.MapGroup("/eu").RequireAuthorization();
        eu.MapGet("", (ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.ResumoAsync(user.UsuarioId(), ct)));
        // RN-008: conta. O limite por conta segura quem tenta adivinhar a senha com uma sessão roubada.
        eu.MapPut("/senha", (TrocarSenhaRequisicao req, ClaimsPrincipal user, ServicoAutenticacao s, LimitadorPorConta limite, CancellationToken ct) =>
            limite.Permite($"senha:{user.UsuarioId()}")
                ? Executar(() => s.TrocarSenhaAsync(user.UsuarioId(), user.SessaoId(), req, ct))
                : Task.FromResult(Results.Problem("Muitas tentativas. Aguarde alguns minutos.", statusCode: StatusCodes.Status429TooManyRequests)))
            .RequireRateLimiting(Seguranca.PoliticaAuth);
        eu.MapGet("/sessoes", async (ClaimsPrincipal user, ServicoAutenticacao s, CancellationToken ct) =>
            Results.Ok(await s.SessoesAsync(user.UsuarioId(), user.SessaoId(), ct)));
        eu.MapPost("/sessoes/encerrar-outras", (ClaimsPrincipal user, ServicoAutenticacao s, CancellationToken ct) =>
            Executar(() => s.EncerrarOutrasSessoesAsync(user.UsuarioId(), user.SessaoId(), ct)));
        eu.MapGet("/dados", (ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.DadosAsync(user.UsuarioId(), ct)));
        eu.MapPut("/dados", (DadosPessoaisDto dados, ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
            ValidarOuNaoEncontrado(() => s.AlterarDadosAsync(user.UsuarioId(), dados, ct)));
        eu.MapPost("/onboarding", async (ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
        {
            await s.ConcluirOnboardingAsync(user.UsuarioId(), ct);
            return Results.NoContent();
        });
        eu.MapPut("/consentimento-saude", async (ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
        {
            await s.ConsentirSaudeAsync(user.UsuarioId(), ct);
            return Results.NoContent();
        });
        eu.MapDelete("/consentimento-saude", async (ClaimsPrincipal user, ServicoPerfil s, CancellationToken ct) =>
        {
            await s.RevogarSaudeAsync(user.UsuarioId(), ct);
            return Results.NoContent();
        });
    }

    public static void MapCatalogo(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/catalogo").RequireAuthorization();
        g.MapGet("/exercicios", async (string? busca, bool? incluirEvitados, ClaimsPrincipal user, IConsultaCatalogo c,
            IConsultaAcademia academia, CancellationToken ct) =>
        {
            var lista = await c.ListarAsync(busca, user.UsuarioId(), ct);
            if (incluirEvitados == true) return Results.Ok(lista);
            var evitados = await academia.ExerciciosEvitadosAsync(user.UsuarioId(), ct); // RN-014
            return Results.Ok(lista.Where(e => !evitados.Contains(e.Id)));
        });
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
            if (corpo?.Motivo?.Length > MotivoMax) return Results.Problem($"Motivo muito longo (máx. {MotivoMax}).", statusCode: StatusCodes.Status400BadRequest);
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
        g.MapPost("/", (NovaRestricao n, ClaimsPrincipal user, ServicoRestricoes s, ServicoPerfil perfil, IConsultaCatalogo catalogo, CancellationToken ct) =>
            ComConsentimentoSaude(user.UsuarioId(), perfil, ct, async () =>
                n.GrupoMuscularId is { } g && (await catalogo.GruposAsync(ct)).All(x => x.Id != g)
                    ? Results.Problem("Grupo muscular não encontrado.", statusCode: StatusCodes.Status400BadRequest)
                    : await Validar(() => s.CriarAsync(user.UsuarioId(), n, ct))));
        g.MapPost("/{id:guid}/resolver", async (Guid id, ClaimsPrincipal user, ServicoRestricoes s, CancellationToken ct) =>
            await s.ResolverAsync(user.UsuarioId(), id, ct) is { } r ? Results.Ok(r) : Results.NotFound());

        var a = app.MapGroup("/avaliacoes").RequireAuthorization();
        a.MapGet("/", async (ClaimsPrincipal user, ServicoAvaliacoes s, CancellationToken ct) =>
            Results.Ok(await s.ListarAsync(user.UsuarioId(), ct)));
        a.MapPost("/", (NovaAvaliacao n, ClaimsPrincipal user, ServicoAvaliacoes s, ServicoPerfil perfil, CancellationToken ct) =>
            ComConsentimentoSaude(user.UsuarioId(), perfil, ct, () => Validar(() => s.CriarAsync(user.UsuarioId(), n, ct))));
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
        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
        {
            try { return await s.DescartarRascunhoAsync(user.UsuarioId(), id, ct) ? Results.NoContent() : Results.NotFound(); }
            catch (ErroValidacao ex) { return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest); }
        });
        g.MapPost("/{id:guid}/ativar", async (Guid id, ClaimsPrincipal user, ServicoMesociclos s, CancellationToken ct) =>
        {
            try { return await s.AtivarAsync(user.UsuarioId(), id, ct) is { } r ? Results.Ok(r) : Results.NotFound(); }
            catch (ArgumentException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status400BadRequest); }
        });
    }

    /// <summary>M5 / ADR-012: memória e rascunhos do personal com IA, usados pelo Progride.Mcp e pelo Perfil.</summary>
    public static void MapIA(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/ia").RequireAuthorization();
        g.MapPost("/acompanhamentos", (ClaimsPrincipal user, ServicoAcompanhamento s, ServicoPerfil perfil, CancellationToken ct) =>
            Validar(async () => await s.IniciarAsync(user.UsuarioId(), await perfil.ConsentiuSaudeAsync(user.UsuarioId(), ct), ct)));
        g.MapPost("/acompanhamentos/{id:guid}/encerrar", (Guid id, EncerramentoDto e, ClaimsPrincipal user, ServicoAcompanhamento s, ServicoPerfil perfil, CancellationToken ct) =>
            ValidarOuNaoEncontrado(async () => await s.EncerrarAsync(user.UsuarioId(), id, e, await perfil.ConsentiuSaudeAsync(user.UsuarioId(), ct), ct)));
        g.MapPost("/rascunhos", (PedidoRascunho p, ClaimsPrincipal user, ServicoRascunho s, CancellationToken ct) =>
            Validar(() => s.CriarAsync(user.UsuarioId(), p, ct)));
        // RN-077: o usuário vê e apaga o que o personal guarda
        g.MapGet("/memoria", async (ClaimsPrincipal user, ServicoAcompanhamento s, CancellationToken ct) =>
            Results.Ok(await s.MemoriaAsync(user.UsuarioId(), ct)));
        g.MapDelete("/memoria/ficha", async (ClaimsPrincipal user, ServicoAcompanhamento s, CancellationToken ct) =>
        {
            await s.ApagarFichasAsync(user.UsuarioId(), ct);
            return Results.NoContent();
        });
        g.MapDelete("/memoria/diario", async (ClaimsPrincipal user, ServicoAcompanhamento s, CancellationToken ct) =>
        {
            await s.ApagarDiariosAsync(user.UsuarioId(), ct);
            return Results.NoContent();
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

        // T10 / RN-056
        var evolucao = app.MapGroup("/treino/evolucao").RequireAuthorization();
        evolucao.MapGet("/", async (ClaimsPrincipal user, ServicoEvolucao s, CancellationToken ct) =>
            Results.Ok(await s.ExerciciosAsync(user.UsuarioId(), ct)));
        evolucao.MapGet("/mapa-muscular", async (int? semana, ClaimsPrincipal user, ServicoMapaMuscular s, CancellationToken ct) =>
            await s.DaSemanaAsync(user.UsuarioId(), semana, ct) is { } r ? Results.Ok(r) : Results.NotFound()); // RN-057
        evolucao.MapGet("/{exercicioId:guid}", async (Guid exercicioId, ClaimsPrincipal user, ServicoEvolucao s, CancellationToken ct) =>
            await s.DoExercicioAsync(user.UsuarioId(), exercicioId, ct) is { } r ? Results.Ok(r) : Results.NotFound());
    }

    private const int MotivoMax = 200;
    public record MotivoDto(string? Motivo);
}
