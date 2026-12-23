using Identidade.Domain;

namespace Identidade.Application;

/// <summary>Dados pessoais do onboarding (T02) e do perfil (T12). Todos opcionais.</summary>
public record DadosPessoaisDto(string? Sexo, DateOnly? DataNascimento, int? AlturaCm, string? Experiencia, int? DiasPorSemana, string? Objetivo);

public class ServicoPerfil(IRepositorioIdentidade repositorio, TimeProvider relogio)
{
    public async Task<UsuarioResumo?> ResumoAsync(Guid usuarioId, CancellationToken ct)
    {
        var u = await repositorio.ObterPorIdAsync(usuarioId, ct);
        return u is null ? null : UsuarioResumo.De(u, await ConsentiuSaudeAsync(usuarioId, ct));
    }

    public async Task<DadosPessoaisDto?> DadosAsync(Guid usuarioId, CancellationToken ct) =>
        await repositorio.ObterPorIdAsync(usuarioId, ct) is { } u ? Mapear(u) : null;

    /// <exception cref="ArgumentException">Dado fora do permitido.</exception>
    public async Task<DadosPessoaisDto?> AlterarDadosAsync(Guid usuarioId, DadosPessoaisDto d, CancellationToken ct)
    {
        var u = await repositorio.ObterPorIdAsync(usuarioId, ct);
        if (u is null) return null;
        u.DefinirDadosPessoais(d.Sexo, d.DataNascimento, d.AlturaCm, d.Experiencia, d.DiasPorSemana, d.Objetivo,
            DateOnly.FromDateTime(relogio.GetLocalNow().DateTime));
        await repositorio.SalvarAsync(ct);
        return Mapear(u);
    }

    public async Task ConcluirOnboardingAsync(Guid usuarioId, CancellationToken ct)
    {
        if (await repositorio.ObterPorIdAsync(usuarioId, ct) is not { } u) return;
        u.ConcluirOnboarding(relogio.GetUtcNow());
        await repositorio.SalvarAsync(ct);
    }

    /// <summary>RN-003: dado de saúde só com consentimento específico e em vigor.</summary>
    public async Task<bool> ConsentiuSaudeAsync(Guid usuarioId, CancellationToken ct) =>
        await repositorio.ConsentimentosVigentesAsync(usuarioId, TiposConsentimento.DadosSaude, ct) is { Count: > 0 };

    public async Task ConsentirSaudeAsync(Guid usuarioId, CancellationToken ct)
    {
        if (await ConsentiuSaudeAsync(usuarioId, ct)) return;
        repositorio.Adicionar(new Consentimento(usuarioId, TiposConsentimento.DadosSaude, ServicoAutenticacao.VersaoTermos, relogio.GetUtcNow()));
        await repositorio.SalvarAsync(ct);
    }

    /// <summary>Para de coletar; o que já foi registrado continua até o usuário apagar ou excluir a conta (RN-005).</summary>
    public async Task RevogarSaudeAsync(Guid usuarioId, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        foreach (var c in await repositorio.ConsentimentosVigentesAsync(usuarioId, TiposConsentimento.DadosSaude, ct)) c.Revogar(agora);
        await repositorio.SalvarAsync(ct);
    }

    private static DadosPessoaisDto Mapear(Usuario u) =>
        new(u.Sexo, u.DataNascimento, u.AlturaCm, u.Experiencia, u.DiasPorSemana, u.Objetivo);
}
