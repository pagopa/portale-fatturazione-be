namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;

/// <summary>
/// Voce del listino degli sconti RTP, letta da [be].[vwRtpSconti] (PF-1040): uno sconto di adesione
/// (PSP pagoPA, Altri) o una fascia dello sconto TSP. Le percentuali arrivano dalla vista.
/// </summary>
public sealed class RtpScontoDto
{
    /// <summary>Codice della tipologia di sconto (<c>PSP_PAGOPA</c>, <c>ALTRI</c>, <c>TSP</c>).</summary>
    public string? TipologiaSconto { get; set; }

    /// <summary>Descrizione della voce.</summary>
    public string? Descrizione { get; set; }

    /// <summary>Anno a cui si applica lo sconto di adesione; null per le fasce TSP.</summary>
    public int? Anno { get; set; }

    /// <summary>Numero minimo di SP aggregati della fascia TSP; null per gli sconti di adesione.</summary>
    public int? SpAggregatiDa { get; set; }

    /// <summary>Numero massimo di SP aggregati della fascia TSP; null se la fascia è aperta.</summary>
    public int? SpAggregatiA { get; set; }

    /// <summary>Percentuale di sconto.</summary>
    public decimal? Percentuale { get; set; }

    /// <summary>Note della voce.</summary>
    public string? Note { get; set; }
}
