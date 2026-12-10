using System.Text.Json.Serialization;

namespace PortaleFatture.BE.Api.Modules.RTP.Contratti.Response;

/// <summary>
/// Risposta della griglia dell'anagrafica contratti RTP: la pagina richiesta e il conteggio totale.
/// </summary>
public class RtpContrattiListResponse
{
    /// <summary>Contratti della pagina richiesta.</summary>
    [JsonPropertyOrder(-1)]
    public IEnumerable<RtpContrattoResponse>? Contratti { get; set; }

    /// <summary>Numero totale dei contratti che soddisfano il filtro, indipendente dalla paginazione.</summary>
    [JsonPropertyOrder(-2)]
    public int Count { get; set; }
}

/// <summary>
/// Riga della griglia dell'anagrafica contratti RTP: un contratto in un mese.
/// </summary>
public class RtpContrattoResponse
{
    /// <summary>Identificativo del contratto.</summary>
    public string? ContractId { get; set; }

    /// <summary>Identificativo dell'ente.</summary>
    public string? InstitutionId { get; set; }

    /// <summary>Ragione sociale dell'ente.</summary>
    public string? Name { get; set; }

    /// <summary>Codice fiscale dell'ente.</summary>
    public string? TaxCode { get; set; }

    /// <summary>Codice della tipologia di contratto (PSP_PAGOPA, ALTRI, CR).</summary>
    public string? TipologiaContratto { get; set; }

    /// <summary>Descrizione della tipologia di contratto.</summary>
    public string? TipologiaContrattoDescrizione { get; set; }

    /// <summary>Identificativo del TSP aggregatore; null se l'ente aderisce direttamente.</summary>
    public string? TspId { get; set; }

    /// <summary>Ragione sociale del TSP aggregatore; null se l'ente aderisce direttamente.</summary>
    public string? TspName { get; set; }

    /// <summary>Data di adesione al servizio.</summary>
    public DateTime? DataAdesione { get; set; }

    /// <summary>Anno di riferimento.</summary>
    public int Year { get; set; }

    /// <summary>Mese di riferimento (1-12).</summary>
    public int Month { get; set; }
}
