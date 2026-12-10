namespace PortaleFatture.BE.Api.Modules.RTP.Sconti.Request;

/// <summary>
/// Filtri della pagina "Scontistiche" RTP (api/rtp/sconti e api/rtp/sconti/download). Tutti facoltativi.
/// Griglia (listino): body assente = listino completo; l'anno filtra gli sconti di adesione, il mese non conta.
/// Download (sconti applicati): body assente = ultimo mese disponibile.
/// </summary>
public class RtpScontiRequest
{
    /// <summary>
    /// Anno; null = listino completo nella griglia, ultimo anno disponibile nel download.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12), usato solo dal download; null = ultimo mese disponibile dell'anno.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di sconto (PSP_PAGOPA, ALTRI, TSP); null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
