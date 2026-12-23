using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Identidade.Domain;

namespace Progride.Api;

/// <summary>Limites de uso e cabeçalhos da API, que fica exposta na internet pelo túnel.</summary>
public static class Seguranca
{
    /// <summary>Login e cadastro: tentativas por minuto e por origem.</summary>
    public const string PoliticaAuth = "auth";
    /// <summary>Renovação e saída: chamadas sem login, mas que o app faz sozinho.</summary>
    public const string PoliticaSessao = "sessao";

    public const long TamanhoMaxCorpo = 2 * 1024 * 1024; // igual ao client_max_body_size do nginx
    private const int AuthPorMinuto = 5;
    private const int SessaoPorMinuto = 30;
    private const int GeralPorMinuto = 300;
    private static readonly TimeSpan Janela = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddLimitesDeUso(this IServiceCollection services)
    {
        services.AddSingleton<LimitadorPorConta>();
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => PorOrigem(ctx, GeralPorMinuto));
            o.AddPolicy(PoliticaAuth, ctx => PorOrigem(ctx, AuthPorMinuto));
            o.AddPolicy(PoliticaSessao, ctx => PorOrigem(ctx, SessaoPorMinuto));
        });
    }

    /// <summary>Dado pessoal e de saúde não pode ficar em cache de navegador nem de intermediário.</summary>
    public static IApplicationBuilder UseSemCache(this IApplicationBuilder app) => app.Use((ctx, proximo) =>
    {
        ctx.Response.Headers.CacheControl = "no-store";
        return proximo(ctx);
    });

    private static RateLimitPartition<string> PorOrigem(HttpContext ctx, int limite) =>
        RateLimitPartition.GetFixedWindowLimiter(Origem(ctx), _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = Janela });

    /// <summary>
    /// IP do cliente. CF-Connecting-IP é sobrescrito pelo Cloudflare, e a API só é alcançada pelo túnel ou deste PC.
    /// IPv6 conta por rede /64: um único assinante tem trilhões de endereços e escaparia do limite trocando de IP.
    /// </summary>
    public static string Origem(HttpContext ctx)
    {
        if (!IPAddress.TryParse(ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault(), out var ip)) ip = ctx.Connection.RemoteIpAddress;
        if (ip is null) return "?";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(ip.GetAddressBytes(), 0, 8) : ip.ToString();
    }
}

/// <summary>
/// Limite de tentativas de login por conta, somado ao limite por IP: segura quem testa senhas de uma conta
/// a partir de muitos endereços. Quem já está logado não é afetado (a renovação não passa por aqui).
/// </summary>
public sealed class LimitadorPorConta : IDisposable
{
    public const int Tentativas = 20;
    private static readonly TimeSpan Janela = TimeSpan.FromMinutes(15);

    private readonly PartitionedRateLimiter<string> _limitador = PartitionedRateLimiter.Create<string, string>(email =>
        RateLimitPartition.GetFixedWindowLimiter(email, _ => new FixedWindowRateLimiterOptions { PermitLimit = Tentativas, Window = Janela }));

    public bool Permite(string? email)
    {
        var chave = Usuario.NormalizarEmail(email ?? "");
        if (chave.Length > Usuario.EmailMax) return false;
        using var licenca = _limitador.AttemptAcquire(chave);
        return licenca.IsAcquired;
    }

    public void Dispose() => _limitador.Dispose();
}
