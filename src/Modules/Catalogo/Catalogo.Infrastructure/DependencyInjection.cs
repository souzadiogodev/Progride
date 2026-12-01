using Catalogo.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Catalogo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddModuloCatalogo(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<CatalogoDbContext>(o => o
            .UseNpgsql(config.GetConnectionString("Progride"), n => n.MigrationsHistoryTable("__ef_migrations", CatalogoDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IConsultaCatalogo, ConsultaCatalogo>();
        return services;
    }
}
