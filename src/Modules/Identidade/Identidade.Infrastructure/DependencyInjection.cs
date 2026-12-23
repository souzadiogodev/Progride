using Identidade.Application;
using Identidade.Domain;
using Identidade.Infrastructure.Persistencia;
using Identidade.Infrastructure.Tokens;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Identidade.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddModuloIdentidade(this IServiceCollection services, IConfiguration config)
    {
        var conexao = config.GetConnectionString("Progride")
            ?? throw new InvalidOperationException("ConnectionStrings:Progride não configurada.");

        services.AddDbContext<IdentidadeDbContext>(o => o
            .UseNpgsql(conexao, n => n.MigrationsHistoryTable("__ef_migrations", IdentidadeDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddOptions<OpcoesJwt>().Bind(config.GetSection(OpcoesJwt.Secao))
            .Validate(o => o.Chave.Length >= 32, "Jwt:Chave precisa ter pelo menos 32 caracteres.")
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IRepositorioIdentidade, RepositorioIdentidade>();
        services.AddSingleton<IGeradorTokens, GeradorTokensJwt>();
        services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
        services.AddScoped<ServicoAutenticacao>();
        services.AddScoped<ServicoPerfil>();
        return services;
    }
}
