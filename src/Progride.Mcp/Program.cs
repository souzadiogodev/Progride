using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Progride.Mcp;

// Servidor MCP local (stdio) do personal com IA. `entrar` e `sair` são usados uma vez, no terminal.

if (!OperatingSystem.IsWindows())
{
    await Console.Error.WriteLineAsync("Por enquanto o personal só roda no Windows, que é quem protege a sessão guardada.");
    return 1;
}

using var http = new HttpClient { BaseAddress = EnderecoApi(), Timeout = TimeSpan.FromSeconds(30) };
using var api = new ClienteApi(http, Credencial.DoUsuario(), TimeProvider.System);

if (args.Length > 0) Console.OutputEncoding = Encoding.UTF8; // acentos no terminal
switch (args.FirstOrDefault())
{
    case "entrar": return await EntrarAsync(api);
    case "sair":
        await api.SairAsync(default);
        Console.WriteLine("Sessão do personal encerrada neste PC.");
        return 0;
}

var builder = Host.CreateApplicationBuilder(args);
// O stdout é o canal do protocolo: log só no stderr, e sem o endereço de cada chamada.
builder.Logging.ClearProviders().AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace).SetMinimumLevel(LogLevel.Warning);
builder.Services.AddSingleton(api);
builder.Services.AddMcpServer(o => o.ServerInstructions = "Personal de musculação do Progride. Comece por iniciar_acompanhamento e siga o roteiro que ele devolve.")
    .WithStdioServerTransport()
    .WithTools<Ferramentas>();
await builder.Build().RunAsync();
return 0;

static Uri EnderecoApi()
{
    var endereco = new Uri((Environment.GetEnvironmentVariable("PROGRIDE_API_URL") ?? "http://127.0.0.1:8080").TrimEnd('/') + "/");
    // Senha e token só trafegam cifrados ou dentro deste PC.
    return endereco.Scheme == Uri.UriSchemeHttps || endereco.IsLoopback ? endereco : throw new InvalidOperationException("PROGRIDE_API_URL precisa ser https.");
}

static async Task<int> EntrarAsync(ClienteApi api)
{
    Console.Write("E-mail do Progride: ");
    var email = Console.ReadLine() ?? "";
    Console.Write("Senha: ");
    try
    {
        await api.EntrarAsync(email.Trim(), LerSenha(), default);
        Console.WriteLine("Pronto. O personal já pode usar a sua conta neste PC.");
        return 0;
    }
    catch (Exception e) when (e is ErroApi or HttpRequestException)
    {
        Console.Error.WriteLine(e is ErroApi ? e.Message : "Não consegui falar com a API do Progride. Confira se ela está ligada.");
        return 1;
    }
}

/// Sem mostrar na tela. Com a entrada redirecionada (testes), lê a linha.
static string LerSenha()
{
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
    var senha = new StringBuilder();
    while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } tecla)
    {
        if (tecla.Key == ConsoleKey.Backspace) { if (senha.Length > 0) senha.Length--; }
        else if (!char.IsControl(tecla.KeyChar)) senha.Append(tecla.KeyChar);
    }
    Console.WriteLine();
    return senha.ToString();
}
