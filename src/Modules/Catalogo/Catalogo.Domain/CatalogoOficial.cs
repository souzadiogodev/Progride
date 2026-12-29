using System.Security.Cryptography;
using System.Text;

namespace Catalogo.Domain;

/// <summary>
/// Catálogo oficial inicial: exercícios do treino de referência (planilha Mês 4).
/// Cada variação é um exercício próprio, com carga e histórico separados (RN-015).
/// O id vem do código: o nome pode mudar, o código nunca, senão o histórico se perde.
/// Ids determinísticos (derivados do código) para o seed ser idempotente e estável entre ambientes.
/// </summary>
public static class CatalogoOficial
{
    public static Guid IdDe(string codigo) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes("progride:catalogo:" + codigo)));

    public record GrupoDef(string Codigo, string Nome, string Regiao);
    public record EquipDef(string Codigo, string Nome, string Tipo);
    public record ExercicioDef(string Codigo, string Nome, string Equipamento, string Padrao, bool Multi,
        string[] Principais, string[] Secundarios, string TipoMedida = TiposMedida.CargaReps, string? Dicas = null);

    public static readonly GrupoDef[] Grupos =
    [
        new("peitoral", "Peitoral maior", Regioes.Superior),
        new("deltoide_anterior", "Deltoide anterior", Regioes.Superior),
        new("deltoide_lateral", "Deltoide lateral", Regioes.Superior),
        new("deltoide_posterior", "Deltoide posterior", Regioes.Superior),
        new("triceps", "Tríceps", Regioes.Superior),
        new("biceps", "Bíceps", Regioes.Superior),
        new("antebraco", "Braquial e antebraço", Regioes.Superior),
        new("dorsal", "Dorsal (latíssimo)", Regioes.Superior),
        new("trapezio_romboides", "Trapézio e romboides", Regioes.Superior),
        new("lombar", "Lombar (eretores)", Regioes.Core),
        new("abdomen", "Abdômen", Regioes.Core),
        new("quadriceps", "Quadríceps", Regioes.Inferior),
        new("isquiotibiais", "Isquiotibiais", Regioes.Inferior),
        new("gluteos", "Glúteos", Regioes.Inferior),
        new("panturrilha", "Panturrilha", Regioes.Inferior),
    ];

    public static readonly EquipDef[] Equipamentos =
    [
        new("barra", "Barra", "barra"),
        new("halter", "Halteres", "halter"),
        new("polia", "Polia / cabo", "polia"),
        new("maquina", "Máquina", "maquina"),
        new("peso_corporal", "Peso corporal", "peso_corporal"),
    ];

    public static readonly ExercicioDef[] Exercicios =
    [
        // Push
        new("supino_reto_barra", "Supino reto com barra", "barra", "empurrar_horizontal", true, ["peitoral"], ["deltoide_anterior", "triceps"], Dicas: "Não trave o cotovelo."),
        new("supino_maquina", "Supino na máquina", "maquina", "empurrar_horizontal", true, ["peitoral"], ["deltoide_anterior", "triceps"]),
        new("desenvolvimento_halteres", "Desenvolvimento com halteres", "halter", "empurrar_vertical", true, ["deltoide_anterior"], ["deltoide_lateral", "triceps"], Dicas: "Não trave o cotovelo em cima."),
        new("supino_inclinado_halteres", "Supino inclinado com halteres", "halter", "empurrar_horizontal", true, ["peitoral"], ["deltoide_anterior", "triceps"]),
        new("elevacao_lateral", "Elevação lateral", "halter", "isolado", false, ["deltoide_lateral"], []),
        new("triceps_polia_corda", "Tríceps na polia (corda)", "polia", "isolado", false, ["triceps"], [], Dicas: "Cotovelo colado ao corpo."),
        new("triceps_frances", "Tríceps francês", "halter", "isolado", false, ["triceps"], []),
        // Pull
        new("puxada_frontal", "Puxada frontal", "polia", "puxar_vertical", true, ["dorsal"], ["biceps", "trapezio_romboides"], Dicas: "Puxe até o peito."),
        new("remada_curvada_barra", "Remada curvada com barra", "barra", "puxar_horizontal", true, ["dorsal", "trapezio_romboides"], ["biceps", "lombar", "deltoide_posterior"], Dicas: "Lombar neutra."),
        new("remada_baixa_polia", "Remada baixa na polia", "polia", "puxar_horizontal", true, ["dorsal", "trapezio_romboides"], ["biceps"], Dicas: "Puxe com o cotovelo."),
        new("face_pull", "Face pull", "polia", "puxar_horizontal", false, ["deltoide_posterior"], ["trapezio_romboides"], Dicas: "Saúde do ombro."),
        new("rosca_direta", "Rosca direta", "barra", "isolado", false, ["biceps"], ["antebraco"], Dicas: "Sem balançar o tronco."),
        new("rosca_martelo", "Rosca martelo", "halter", "isolado", false, ["antebraco"], ["biceps"]),
        // Pernas
        new("agachamento_livre", "Agachamento livre", "barra", "agachar", true, ["quadriceps", "gluteos"], ["lombar", "isquiotibiais"]),
        new("leg_press", "Leg press", "maquina", "agachar", true, ["quadriceps", "gluteos"], [], Dicas: "Lombar no encosto."),
        new("terra_romeno", "Levantamento terra romeno", "barra", "dobradica_quadril", true, ["isquiotibiais", "gluteos"], ["lombar"]),
        new("cadeira_flexora", "Cadeira flexora", "maquina", "isolado", false, ["isquiotibiais"], [], Dicas: "Segure 1 s na contração."),
        new("panturrilha_em_pe", "Panturrilha em pé", "maquina", "isolado", false, ["panturrilha"], []),
        // Upper
        new("supino_inclinado_barra", "Supino inclinado com barra", "barra", "empurrar_horizontal", true, ["peitoral"], ["deltoide_anterior", "triceps"], Dicas: "Não trave o cotovelo."),
        new("puxada_neutra", "Puxada pegada neutra", "polia", "puxar_vertical", true, ["dorsal"], ["biceps", "trapezio_romboides"]),
        new("desenvolvimento_maquina", "Desenvolvimento na máquina", "maquina", "empurrar_vertical", true, ["deltoide_anterior"], ["deltoide_lateral", "triceps"]),
        new("remada_unilateral_halter", "Remada unilateral com halter", "halter", "puxar_horizontal", true, ["dorsal"], ["biceps", "trapezio_romboides"]),
        new("crossover", "Crossover na polia", "polia", "isolado", false, ["peitoral"], ["deltoide_anterior"], Dicas: "Carga leve, foco na contração."),
        new("crucifixo_halteres", "Crucifixo com halteres", "halter", "isolado", false, ["peitoral"], ["deltoide_anterior"], Dicas: "Cotovelo levemente dobrado, sem mudar o ângulo."),
        new("peck_deck", "Peck deck", "maquina", "isolado", false, ["peitoral"], ["deltoide_anterior"], Dicas: "Carga leve, foco na contração."),
        new("rosca_polia", "Rosca (bíceps) na polia", "polia", "isolado", false, ["biceps"], ["antebraco"]),
        new("triceps_escolha", "Tríceps na polia (barra reta)", "polia", "isolado", false, ["triceps"], []),
        // Lower + Core
        new("agachamento_hack", "Agachamento hack", "maquina", "agachar", true, ["quadriceps", "gluteos"], []),
        new("agachamento_bulgaro", "Agachamento búlgaro", "halter", "agachar", true, ["quadriceps", "gluteos"], [], Dicas: "Uma perna por vez."),
        new("hiperextensao_pull_through", "Pull-through na polia", "polia", "dobradica_quadril", false, ["gluteos", "lombar"], ["isquiotibiais"]),
        new("hiperextensao", "Hiperextensão", "peso_corporal", "dobradica_quadril", false, ["gluteos", "lombar"], ["isquiotibiais"], TiposMedida.Reps, "Suba até alinhar o tronco, sem arquear a lombar."),
        new("cadeira_extensora", "Cadeira extensora", "maquina", "isolado", false, ["quadriceps"], []),
        new("mesa_flexora", "Mesa flexora", "maquina", "isolado", false, ["isquiotibiais"], []),
        new("panturrilha_sentado", "Panturrilha sentado", "maquina", "isolado", false, ["panturrilha"], []),
        new("prancha", "Prancha", "peso_corporal", "core", false, ["abdomen"], [], TiposMedida.Tempo),
        new("elevacao_pernas", "Elevação de pernas", "peso_corporal", "core", false, ["abdomen"], [], TiposMedida.Reps),
        // No catálogo para poder ser marcado como evitado (RN-014)
        new("elevacao_pelvica", "Elevação pélvica (hip thrust)", "barra", "dobradica_quadril", true, ["gluteos"], ["isquiotibiais"]),
    ];

    public static readonly (string Exercicio, string Substituto, string Motivo)[] Substitutos =
    [
        ("supino_reto_barra", "supino_maquina", "Mesmo padrão de movimento, mais estável."),
        ("supino_maquina", "supino_reto_barra", "Variação livre."),
        ("puxada_frontal", "puxada_neutra", "Variação de pegada."),
        ("puxada_neutra", "puxada_frontal", "Variação de pegada."),
        ("cadeira_flexora", "mesa_flexora", "Mesmo músculo."),
        ("mesa_flexora", "cadeira_flexora", "Mesmo músculo."),
        ("desenvolvimento_halteres", "desenvolvimento_maquina", "Mesmo padrão de movimento."),
        ("desenvolvimento_maquina", "desenvolvimento_halteres", "Mesmo padrão de movimento."),
        ("triceps_polia_corda", "triceps_escolha", "Mesmo músculo."),
        ("rosca_direta", "rosca_polia", "Mesmo músculo."),
        ("triceps_escolha", "triceps_polia_corda", "Variação de pegada."),
        ("triceps_escolha", "triceps_frances", "Mesmo músculo."),
        ("crossover", "peck_deck", "Variação na máquina."),
        ("crossover", "crucifixo_halteres", "Variação com halteres."),
        ("peck_deck", "crossover", "Variação na polia."),
        ("peck_deck", "crucifixo_halteres", "Variação com halteres."),
        ("crucifixo_halteres", "crossover", "Variação na polia."),
        ("crucifixo_halteres", "peck_deck", "Variação na máquina."),
        ("agachamento_hack", "agachamento_bulgaro", "Variação com halteres."),
        ("agachamento_bulgaro", "agachamento_hack", "Variação na máquina."),
        ("hiperextensao_pull_through", "hiperextensao", "Variação com o peso do corpo."),
        ("hiperextensao", "hiperextensao_pull_through", "Variação na polia."),
    ];
}
