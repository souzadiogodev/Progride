using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Identidade.Application;
using Identidade.Infrastructure;
using Identidade.Infrastructure.Persistencia;
using Identidade.Infrastructure.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddModuloIdentidade(builder.Configuration);

var jwt = builder.Configuration.GetSection(OpcoesJwt.Secao).Get<OpcoesJwt>() ?? new OpcoesJwt();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emissor,
            ValidAudience = jwt.Audiencia,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Chave)),
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorization();

// Rate limiting no login/registro: 5 tentativas por minuto por IP
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddProblemDetails();

var app = builder.Build();

if (app.Configuration.GetValue("AplicarMigrationsAoIniciar", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<IdentidadeDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));

var auth = app.MapGroup("/auth").RequireRateLimiting("auth");

auth.MapPost("/registrar", (RegistrarRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
    Executar(() => s.RegistrarAsync(req, ct)));
auth.MapPost("/login", (LoginRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
    Executar(() => s.LoginAsync(req, ct)));
app.MapPost("/auth/renovar", (RenovarRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
    Executar(() => s.RenovarAsync(req, ct), StatusCodes.Status401Unauthorized));
app.MapPost("/auth/sair", async (SairRequisicao req, ServicoAutenticacao s, CancellationToken ct) =>
{
    await s.SairAsync(req, ct);
    return Results.NoContent();
});

app.MapGet("/eu", async (ClaimsPrincipal user, ServicoAutenticacao s, CancellationToken ct) =>
{
    var id = Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
    var perfil = await s.ObterPerfilAsync(id, ct);
    return perfil is null ? Results.NotFound() : Results.Ok(perfil);
}).RequireAuthorization();

app.Run();

static async Task<IResult> Executar<T>(Func<Task<T>> acao, int statusErro = StatusCodes.Status400BadRequest)
{
    try { return Results.Ok(await acao()); }
    catch (ErroAutenticacao e) { return Results.Problem(e.Message, statusCode: statusErro); }
}

public partial class Program;
