using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;

/// <summary>
/// Canone RTP applicato a un contratto in un mese, letto da [be].[vwRtpCanoniApplicati] (PF-1040). Gli
/// attributi <see cref="HeaderPagoPAAttribute"/> definiscono colonne e ordine del report "Canoni RTP"
/// (api/rtp/canoni/download); <see cref="TipologiaContratto"/> decide lo sheet e non è esportato. Fascia,
/// canone, fee e totale li calcola DATA: qui si leggono e basta.
/// </summary>
public sealed class RtpCanoneApplicatoDto
{
    /// <summary>Identificativo del contratto.</summary>
    [HeaderPagoPA(caption: "Contratto", Order = 1)]
    public string? ContractId { get; set; }

    /// <summary>Identificativo dell'ente.</summary>
    [HeaderPagoPA(caption: "Id Ente", Order = 2)]
    public string? InstitutionId { get; set; }

    /// <summary>Ragione sociale dell'ente.</summary>
    [HeaderPagoPA(caption: "Ragione Sociale", Order = 3)]
    public string? Name { get; set; }

    /// <summary>Codice fiscale dell'ente.</summary>
    [HeaderPagoPA(caption: "Codice Fiscale", Order = 4)]
    public string? TaxCode { get; set; }

    /// <summary>Codice della tipologia di contratto (<c>PSP_PAGOPA</c>, <c>ALTRI</c>, <c>CR</c>).</summary>
    public string? TipologiaContratto { get; set; }

    /// <summary>Descrizione della tipologia, letta dalla vista.</summary>
    [HeaderPagoPA(caption: "Tipologia Contratto", Order = 5)]
    public string? TipologiaContrattoDescrizione { get; set; }

    /// <summary>Identificativo del TSP aggregatore; null se l'ente aderisce direttamente.</summary>
    [HeaderPagoPA(caption: "Id TSP", Order = 6)]
    public string? TspId { get; set; }

    /// <summary>Ragione sociale del TSP aggregatore; null se l'ente aderisce direttamente.</summary>
    [HeaderPagoPA(caption: "TSP", Order = 7)]
    public string? TspName { get; set; }

    /// <summary>Anno di riferimento.</summary>
    [HeaderPagoPA(caption: "Anno", Order = 8)]
    public int Year { get; set; }

    /// <summary>Mese di riferimento (1-12).</summary>
    [HeaderPagoPA(caption: "Mese", Order = 9)]
    public int Month { get; set; }

    /// <summary>Transazioni pagoPA dell'anno precedente, che decidono la fascia (solo PSP pagoPA).</summary>
    [HeaderPagoPA(caption: "Trx pagoPA Anno Precedente", Order = 10)]
    public long? TrxAnnoPrecedente { get; set; }

    /// <summary>Fascia o voce di listino applicata.</summary>
    [HeaderPagoPA(caption: "Fascia", Order = 11)]
    public string? Fascia { get; set; }

    /// <summary>Canone mensile applicato.</summary>
    [HeaderPagoPA(caption: "Canone", Order = 12, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? Canone { get; set; }

    /// <summary>RTP gestite nel mese (solo Altri).</summary>
    [HeaderPagoPA(caption: "Numero RTP", Order = 13)]
    public long? NumRtp { get; set; }

    /// <summary>RTP oltre la soglia della fee.</summary>
    [HeaderPagoPA(caption: "RTP Oltre Soglia", Order = 14)]
    public long? NumRtpOltreSoglia { get; set; }

    /// <summary>Fee per le RTP oltre soglia.</summary>
    [HeaderPagoPA(caption: "Fee", Order = 15, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? Fee { get; set; }

    /// <summary>Totale del mese (canone più fee), come calcolato da DATA.</summary>
    [HeaderPagoPA(caption: "Totale", Order = 16, Style = XCellStyle.StandardNumberDecimal)]
    public decimal? Totale { get; set; }
}
