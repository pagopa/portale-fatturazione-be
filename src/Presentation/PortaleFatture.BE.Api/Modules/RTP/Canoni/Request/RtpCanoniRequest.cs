namespace PortaleFatture.BE.Api.Modules.RTP.Canoni.Request;

/// <summary>
/// Filtri della pagina "Canoni" RTP (api/rtp/canoni e api/rtp/canoni/download). Tutti facoltativi.
/// Griglia (listino): body assente = listino completo; anno e mese tengono le voci valide nel periodo.
/// Download (canone applicato): body assente = ultimo mese disponibile.
/// </summary>
public class RtpCanoniRequest
{
    /// <summary>
    /// Anno; null = listino completo nella griglia, ultimo anno disponibile nel download.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12); null = tutto l'anno nella griglia, ultimo mese disponibile dell'anno nel download.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di contratto (valori di api/rtp/contracts/tipologie); null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
