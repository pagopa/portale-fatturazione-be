namespace PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;

/// <summary>
/// Una posizione di fattura EMESSA come arriva dal quarto result set di api/fatture
/// (<c>FattureQueryRicercaBuilder.SelectPosizioniEmesse</c>), prima di essere attaccata alla sua fattura.
/// Il testo non c'è: arriva una volta sola nel dizionario del terzo result set, indicizzato da
/// <see cref="IdTesto"/>.
/// </summary>
public sealed class PosizioneRigaDto
{
    public long IdFattura { get; set; }
    public int NumeroLinea { get; set; }
    public int IdTesto { get; set; }
    public string? CodiceMateriale { get; set; }
    public int? Quantita { get; set; }
    public decimal PrezzoUnitario { get; set; }
    public decimal Imponibile { get; set; }
    public string? PeriodoRiferimento { get; set; }
    public string? PeriodoFatturazione { get; set; }

    /// <summary>Solo per l'ordine dei pari merito su <see cref="NumeroLinea"/>; NULL se il codice non è in anagrafica.</summary>
    public int? Ordinamento { get; set; }

    /// <summary>
    /// Converte nel DTO esposto al FE, prendendo il testo dal dizionario. Un id assente è un'incoerenza dei
    /// dati (dizionario e righe vengono dalla stessa lettura): lancia invece di mostrare un testo vuoto.
    /// </summary>
    public PosizioniDto ToPosizioniDto(IReadOnlyDictionary<int, string> testi) => new()
    {
        NumeroLinea = NumeroLinea,
        Testo = testi.TryGetValue(IdTesto, out var testo)
            ? testo
            : throw new InvalidOperationException(
                $"Posizione {NumeroLinea} della fattura {IdFattura}: testo {IdTesto} assente dal dizionario delle posizioni."),
        CodiceMateriale = CodiceMateriale,
        Quantita = Quantita,
        PrezzoUnitario = ToDouble(PrezzoUnitario),
        Imponibile = ToDouble(Imponibile),
        PeriodoRiferimento = PeriodoRiferimento,
        PeriodoFatturazione = PeriodoFatturazione
    };

    /// <summary>
    /// Prima SQL scriveva il decimal come testo nel JSON (<c>12.35</c>) e System.Text.Json lo leggeva come
    /// double. Per i valori di <c>DECIMAL(10,2)</c> il cast dà lo stesso double: la mantissa sta sotto 2^53 e la
    /// conversione è una sola divisione arrotondata correttamente. Lo verifica un unit test su un campione
    /// ampio (<c>FatturePosizioniTabellariTests</c>).
    /// </summary>
    internal static double ToDouble(decimal value) => (double)value;
}
