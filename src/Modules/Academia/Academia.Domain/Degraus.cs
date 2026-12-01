namespace Academia.Domain;

/// <summary>
/// Conjunto de cargas válidas de um tipo de equipamento (RN-010 / RN-011).
/// Ou é uma sequência regular (carga mínima + k × incremento), ou uma lista de valores específicos
/// (máquinas com pinos irregulares).
/// </summary>
public sealed class Degraus
{
    private readonly decimal _incremento;
    private readonly decimal _minimo;
    private readonly decimal? _maximo;
    private readonly decimal[]? _valores;

    public Degraus(decimal incremento, decimal minimo = 0, decimal? maximo = null, IEnumerable<decimal>? valoresEspecificos = null)
    {
        var valores = valoresEspecificos?.Distinct().Order().ToArray();
        if (valores is { Length: > 0 })
        {
            _valores = valores;
        }
        else
        {
            if (incremento <= 0) throw new ArgumentOutOfRangeException(nameof(incremento), "Incremento deve ser positivo.");
            if (maximo is not null && maximo < minimo) throw new ArgumentException("Carga máxima menor que a mínima.");
            _incremento = incremento;
            _minimo = minimo;
            _maximo = maximo;
        }
    }

    public static Degraus De(IncrementoEquipamento i) =>
        new(i.IncrementoKg, i.CargaMinKg, i.CargaMaxKg, i.ValoresEspecificos);

    /// <summary>RN-011: carga válida mais próxima; em empate (ou dúvida), arredonda para baixo.</summary>
    public decimal Arredondar(decimal carga)
    {
        if (_valores is not null)
        {
            var melhor = _valores[0];
            foreach (var v in _valores)
                if (Math.Abs(v - carga) < Math.Abs(melhor - carga)) melhor = v; // em empate mantém o menor
            return melhor;
        }

        var passos = (carga - _minimo) / _incremento;
        var abaixo = Math.Floor(passos);
        var escolhido = passos - abaixo > 0.5m ? abaixo + 1 : abaixo;
        return Limitar(_minimo + escolhido * _incremento);
    }

    /// <summary>Próximo peso válido estritamente acima da carga (RN-035B, RN-043). Sem degrau acima, devolve o máximo.</summary>
    public decimal Acima(decimal carga)
    {
        if (_valores is not null)
            return _valores.FirstOrDefault(v => v > carga, _valores[^1]);

        var passos = Math.Floor((carga - _minimo) / _incremento) + 1;
        return Limitar(_minimo + Math.Max(passos, 0) * _incremento);
    }

    /// <summary>Peso válido estritamente abaixo da carga (RN-035B, RN-046). Sem degrau abaixo, devolve o mínimo.</summary>
    public decimal Abaixo(decimal carga)
    {
        if (_valores is not null)
            return _valores.LastOrDefault(v => v < carga, _valores[0]);

        var passos = Math.Ceiling((carga - _minimo) / _incremento) - 1;
        return Limitar(_minimo + Math.Max(passos, 0) * _incremento);
    }

    public bool Valida(decimal carga) => Arredondar(carga) == carga;

    private decimal Limitar(decimal carga)
    {
        if (carga < _minimo) return _minimo;
        if (_maximo is not null && carga > _maximo)
            return _minimo + Math.Floor((_maximo.Value - _minimo) / _incremento) * _incremento;
        return carga;
    }
}
