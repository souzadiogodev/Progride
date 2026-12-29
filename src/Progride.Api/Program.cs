using System.Text;
using Academia.Infrastructure;
using Avaliacao.Infrastructure;
using Catalogo.Infrastructure;
using IA.Infrastructure;
using Identidade.Infrastructure;
using Identidade.Infrastructure.Persistencia;
using Identidade.Infrastructure.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Progressao.Infrastructure;
using Progride.Api;
using Progride.Api.Endpoints;
using Treino.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddModuloIdentidade(builder.Configuration)
    .AddModuloCatalogo(builder.Configuration)
    .AddModuloAcademia(builder.Configuration)
    .AddModuloAvaliacao(builder.Configuration)
    .AddModuloTreino(builder.Configuration)
    .AddModuloProgressao(builder.Configuration)
    .AddModuloIA(builder.Configuration);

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
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = "role",
        };
    });
// Endpoint novo nasce protegido: público só com AllowAnonymous explícito.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddLimitesDeUso();
builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = Seguranca.TamanhoMaxCorpo;
});

// ADR-010: o app web/PWA chama a API de outra origem. Só as origens configuradas são aceitas
// (Cors:Origens, ex.: Cors__Origens__0=https://app.dominio). Sem configuração, nenhuma origem é liberada.
var origensCors = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origensCors)
    .AllowAnyHeader()
    .AllowAnyMethod()));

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
    await sp.GetRequiredService<ProgressaoDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<IADbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseSemCache();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/saude", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapIdentidade();
app.MapCatalogo();
app.MapAcademia();
app.MapAvaliacao();
app.MapTreino();
app.MapExecucao();
app.MapProgressao();
app.MapIA();

app.Run();

public partial class Program;
