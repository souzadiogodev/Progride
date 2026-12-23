using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Identidade.Application;
using Identidade.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Identidade.Infrastructure.Tokens;

public class OpcoesJwt
{
    public const string Secao = "Jwt";
    public string Emissor { get; set; } = "progride";
    public string Audiencia { get; set; } = "progride-app";
    /// <summary>Chave simétrica (mín. 32 bytes). Vem de user-secrets / variável de ambiente.</summary>
    public string Chave { get; set; } = "";
    public int MinutosAcesso { get; set; } = 15;
    public int DiasRefresh { get; set; } = 30;
}

internal class GeradorTokensJwt(IOptions<OpcoesJwt> opcoes, TimeProvider relogio) : IGeradorTokens
{
    private readonly OpcoesJwt _o = opcoes.Value;

    public TimeSpan DuracaoRefresh => TimeSpan.FromDays(_o.DiasRefresh);

    public TokenAcesso GerarAcesso(Usuario usuario, Guid sessaoId)
    {
        var agora = relogio.GetUtcNow();
        var expira = agora.AddMinutes(_o.MinutosAcesso);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(JwtRegisteredClaimNames.Name, usuario.Nome),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Sid, sessaoId.ToString()),
        };
        claims.AddRange(usuario.Papeis.Select(p => new Claim("role", p)));

        var credenciais = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.Chave)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(_o.Emissor, _o.Audiencia, claims,
            notBefore: agora.UtcDateTime, expires: expira.UtcDateTime, signingCredentials: credenciais);
        return new TokenAcesso(new JwtSecurityTokenHandler().WriteToken(jwt), expira);
    }

    public (string Valor, string Hash) GerarRefresh()
    {
        var valor = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return (valor, Hash(valor));
    }

    public string Hash(string valorRefresh) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(valorRefresh)));
}
