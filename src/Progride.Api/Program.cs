using System.Text;
using System.Threading.RateLimiting;
using Academia.Infrastructure;
using Avaliacao.Infrastructure;
using Catalogo.Infrastructure;
using Identidade.Infrastructure;
using Identidade.Infrastructure.Persistencia;
using Identidade.Infrastructure.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Progride.Api.Endpoints;
using Treino.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddModuloIdentidade(builder.Configuration)
    .AddModuloCatalogo(builder.Configuration)
    .AddModuloAcademia(builder.Configuration)
    .AddModuloAvaliacao(builder.Configuration)
    .AddModuloTreino(builder.Configuration);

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
    var sp = scope.ServiceProvider;
    await sp.GetRequiredService<IdentidadeDbContext>().Database.MigrateAsync();
    var catalogo = sp.GetRequiredService<CatalogoDbContext>();
    await catalogo.Database.MigrateAsync();
    await SemeadorCatalogo.SemearAsync(catalogo);
    await sp.GetRequiredService<AcademiaDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<AvaliacaoDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<TreinoDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));
app.MapIdentidade();
app.MapCatalogo();
app.MapAcademia();
app.MapAvaliacao();
app.MapTreino();

app.Run();

public partial class Program;
