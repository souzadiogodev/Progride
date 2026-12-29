using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Progride.Mcp;

/// <summary>
/// Refresh token guardado neste PC, cifrado pelo Windows para o usuário atual (DPAPI). A senha nunca é guardada.
/// O token muda a cada renovação, então a leitura e a gravação seguintes ficam sob o mesmo bloqueio.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class Credencial(string pasta)
{
    private const int TentativasBloqueio = 50;
    private static readonly TimeSpan EsperaBloqueio = TimeSpan.FromMilliseconds(100);
    private string Arquivo => Path.Combine(pasta, "sessao.bin");

    /// <summary>PROGRIDE_MCP_PASTA separa contas (e os testes) no mesmo PC.</summary>
    public static Credencial DoUsuario() => new(Environment.GetEnvironmentVariable("PROGRIDE_MCP_PASTA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Progride.Mcp"));

    /// <summary>Um processo por vez: o Claude pode abrir mais de um servidor ao mesmo tempo.</summary>
    public async Task<FileStream> BloquearAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(pasta);
        for (var tentativa = 1; ; tentativa++)
        {
            try { return new FileStream(Path.Combine(pasta, "sessao.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (tentativa < TentativasBloqueio) { await Task.Delay(EsperaBloqueio, ct); }
        }
    }

    public string? Ler()
    {
        if (!File.Exists(Arquivo)) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Arquivo), null, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return null; } // de outro usuário do Windows ou corrompido: pede para entrar de novo
    }

    public void Gravar(string refreshToken)
    {
        Directory.CreateDirectory(pasta);
        // Troca de uma vez: um arquivo pela metade perderia a sessão.
        var novo = Arquivo + ".novo";
        File.WriteAllBytes(novo, ProtectedData.Protect(Encoding.UTF8.GetBytes(refreshToken), null, DataProtectionScope.CurrentUser));
        File.Move(novo, Arquivo, overwrite: true);
    }

    public void Apagar() => File.Delete(Arquivo);
}
