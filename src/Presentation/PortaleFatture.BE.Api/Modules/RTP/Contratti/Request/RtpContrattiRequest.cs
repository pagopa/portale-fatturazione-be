namespace PortaleFatture.BE.Api.Modules.RTP.Contratti.Request;

/// <summary>
/// Filtri della griglia e del download dell'anagrafica contratti RTP (api/rtp/contracts e
/// api/rtp/contracts/download). Tutti facoltativi: body assente = ultimo mese disponibile, senza altri filtri.
/// </summary>
public class RtpContrattiRequest
{
    /// <summary>
    /// Anno; null = l'ultimo anno disponibile.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12); null = l'ultimo mese disponibile dell'anno.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di contratto (valori di api/rtp/contracts/tipologie); null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }

    /// <summary>
    /// Contratti da cercare; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? ContractIds { get; set; }
}
