using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;

/// <summary>
/// Sconto RTP applicato in un mese, letto da [be].[vwRtpScontiApplicati] (PF-1040): lo sconto di adesione
/// di un contratto, o lo sconto di un TSP sul totale degli SP aggregati. Gli attributi
/// <see cref="HeaderPagoPAAttribute"/> definiscono colonne e ordine del report "Sconti RTP"
/// (api/rtp/sconti/download); <see cref="TipologiaSconto"/> decide lo sheet e non è esportato. Imponibile,
/// percentuale e importo li calcola DATA.
/// </summary>
public sealed class RtpScontoApplicatoDto
{
    /// <summary>Codice della tipologia di sconto (<c>PSP_PAGOPA</c>, <c>ALTRI</c>, <c>TSP</c>).</summary>
    public string? TipologiaSconto { get; set; }

    /// <summary>Identificativo del contratto; null sulle righe TSP.</summary>
    [HeaderPagoPA(caption: "Contratto", Order = 1)]
    public string? ContractId { get; set; }

    /// <summary>Identificativo dell'ente; null sulle righe TSP.</summary>
    [HeaderPagoPA(caption: "Id Ente", Order = 2)]
    public string? InstitutionId { get; set; }

    /// <summary>Identificativo del TSP: l'aggregatore del contratto, o il TSP stesso sulle righe TSP.</summary>
    [HeaderPagoPA(caption: "Id TSP", Order = 3)]
    public string? TspId { get; set; }

    /// <summary>Ragione sociale dell'ente, o del TSP sulle righe TSP.</summary>
    [HeaderPagoPA(caption: "Ragione Sociale", Order = 4)]
    public string? Name { get; set; }

    /// <summary>Anno di riferimento.</summary>
    [HeaderPagoPA(caption: "Anno", Order = 5)]
    public int Year { get; set; }

    /// <summary>Mese di riferimento (1-12).</summary>
    [HeaderPagoPA(caption: "Mese", Order = 6)]
    public int Month { get; set; }

    /// <summary>Numero di SP aggregati dal TSP; null sulle righe di adesione.</summary>
    [HeaderPagoPA(caption: "SP Aggregati", Order = 7)]
    public int? SpAggregati { get; set; }

    /// <summary>Importo su cui si applica lo sconto.</summary>
    [HeaderPagoPA(caption: "Imponibile", Order = 8, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? Imponibile { get; set; }

    /// <summary>Percentuale di sconto.</summary>
    [HeaderPagoPA(caption: "Percentuale", Order = 9, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? Percentuale { get; set; }

    /// <summary>Importo dello sconto, come calcolato da DATA.</summary>
    [HeaderPagoPA(caption: "Importo Sconto", Order = 10, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? ImportoSconto { get; set; }
}
