using System.Runtime.Versioning;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Progride.Mcp;

/// <summary>Erro que pode ser mostrado na conversa.</summary>
internal sealed class ErroApi(string mensagem) : Exception(mensagem);

/// <summary>Chama a API como o atleta: as regras e a autenticação continuam valendo (ADR-007).</summary>
[SupportedOSPlatform("windows")]
internal sealed class ClienteApi(HttpClient http, Credencial credencial, TimeProvider relogio) : IDisposable
{
    private const string Dispositivo = "Personal com IA (este PC)";
    private const string EntreDeNovo = "O personal não está conectado à conta do Progride. No terminal, rode `Progride.Mcp entrar` e tente de novo.";
    private static readonly TimeSpan Folga = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _renovando = new(1, 1);
    private string? _acesso;
    private DateTimeOffset _expiraEm;

    public async Task EntrarAsync(string email, string senha, CancellationToken ct)
    {
        using var resposta = await http.PostAsJsonAsync("auth/login", new { email, senha, dispositivo = Dispositivo }, ct);
        var corpo = await LerAsync(resposta, ct);
        using (await credencial.BloquearAsync(ct)) Guardar(corpo);
    }

    public async Task SairAsync(CancellationToken ct)
    {
        using var bloqueio = await credencial.BloquearAsync(ct);
        if (credencial.Ler() is { } token)
        {
            using var _ = await http.PostAsJsonAsync("auth/sair", new { refreshToken = token }, ct);
        }
        credencial.Apagar();
    }

    /// <summary>Null quando não há (204 ou 404).</summary>
    public async Task<JsonNode?> ObterAsync(string caminho, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, caminho);
        using var resposta = await EnviarAsync(pedido, ct);
        return resposta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent ? null : await LerAsync(resposta, ct);
    }

    public async Task<JsonNode> EnviarAsync(string caminho, object? corpo, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, caminho) { Content = JsonContent.Create(corpo ?? new { }) };
        using var resposta = await EnviarAsync(pedido, ct);
        return await LerAsync(resposta, ct);
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage pedido, CancellationToken ct)
    {
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AcessoAsync(ct));
        try { return await http.SendAsync(pedido, ct); }
        catch (HttpRequestException) { throw new ErroApi("Não consegui falar com a API do Progride. Confira se ela está ligada."); }
    }

    private async Task<string> AcessoAsync(CancellationToken ct)
    {
        await _renovando.WaitAsync(ct);
        try
        {
            if (_acesso is not null && relogio.GetUtcNow() < _expiraEm - Folga) return _acesso;
            using var bloqueio = await credencial.BloquearAsync(ct);
            var token = credencial.Ler() ?? throw new ErroApi(EntreDeNovo);
            using var resposta = await http.PostAsJsonAsync("auth/renovar", new { refreshToken = token, dispositivo = Dispositivo }, ct);
            if (resposta.StatusCode == HttpStatusCode.Unauthorized) throw new ErroApi(EntreDeNovo);
            Guardar(await LerAsync(resposta, ct));
            return _acesso!;
        }
        catch (HttpRequestException) { throw new ErroApi("Não consegui falar com a API do Progride. Confira se ela está ligada."); }
        finally { _renovando.Release(); }
    }

    private void Guardar(JsonNode autenticacao)
    {
        credencial.Gravar((string)autenticacao["refreshToken"]!);
        _acesso = (string)autenticacao["accessToken"]!;
        _expiraEm = (DateTimeOffset)autenticacao["expiraEm"]!;
    }

    private static async Task<JsonNode> LerAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        if (resposta.IsSuccessStatusCode) return (await resposta.Content.ReadFromJsonAsync<JsonNode>(ct))!;
        // Só a mensagem que a API escreveu para o usuário; nada de corpo cru na conversa.
        string? detalhe = null;
        try { detalhe = (string?)(await resposta.Content.ReadFromJsonAsync<JsonNode>(ct))?["detail"]; }
        catch (Exception e) when (e is System.Text.Json.JsonException or NotSupportedException or InvalidOperationException) { /* resposta sem JSON: usa o código */ }
        throw new ErroApi(detalhe ?? $"A API respondeu {(int)resposta.StatusCode}.");
    }

    public void Dispose() => _renovando.Dispose();
}
