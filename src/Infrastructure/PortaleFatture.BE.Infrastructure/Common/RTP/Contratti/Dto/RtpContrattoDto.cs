using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

/// <summary>
/// Contratto RTP in un mese, letto da [be].[vwRtpContracts] (una riga per contratto e mese, PF-1040).
/// Gli attributi <see cref="HeaderPagoPAAttribute"/> definiscono colonne e ordine del report "Anagrafica"
/// (api/rtp/contracts/download); <see cref="TipologiaContratto"/> decide lo sheet e non è esportato.
/// </summary>
public sealed class RtpContrattoDto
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

    /// <summary>Data di adesione al servizio.</summary>
    [HeaderPagoPA(caption: "Data Adesione", Order = 8)]
    public DateTime? DataAdesione { get; set; }

    /// <summary>Anno di riferimento della riga.</summary>
    [HeaderPagoPA(caption: "Anno", Order = 9)]
    public int Year { get; set; }

    /// <summary>Mese di riferimento della riga (1-12).</summary>
    [HeaderPagoPA(caption: "Mese", Order = 10)]
    public int Month { get; set; }
}
