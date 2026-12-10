namespace PortaleFatture.BE.Api.Modules.RTP.Sconti.Response;

/// <summary>
/// Voce del listino degli sconti RTP nella griglia della pagina "Scontistiche".
/// </summary>
public class RtpScontoResponse
{
    /// <summary>Codice della tipologia di sconto (PSP_PAGOPA, ALTRI, TSP).</summary>
    public string? TipologiaSconto { get; set; }

    /// <summary>Descrizione della voce.</summary>
    public string? Descrizione { get; set; }

    /// <summary>Anno dello sconto di adesione; null per le fasce TSP.</summary>
    public int? Anno { get; set; }

    /// <summary>Numero minimo di SP aggregati della fascia TSP.</summary>
    public int? SpAggregatiDa { get; set; }

    /// <summary>Numero massimo di SP aggregati della fascia TSP; null se aperta.</summary>
    public int? SpAggregatiA { get; set; }

    /// <summary>Percentuale di sconto.</summary>
    public decimal? Percentuale { get; set; }

    /// <summary>Note della voce.</summary>
    public string? Note { get; set; }
}
