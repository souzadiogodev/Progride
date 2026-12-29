namespace Progride.Mcp;

/// <summary>Roteiro.md embutido: tom, limites e o que olhar primeiro.</summary>
internal static class Roteiro
{
    public static string Texto { get; } = Ler();

    private static string Ler()
    {
        using var leitor = new StreamReader(typeof(Roteiro).Assembly.GetManifestResourceStream("Roteiro.md")!);
        return leitor.ReadToEnd();
    }
}
