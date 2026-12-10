namespace PortaleFatture.BE.Api.Modules.RTP.Canoni.Response;

/// <summary>
/// Voce del listino dei canoni RTP nella griglia della pagina "Canoni".
/// </summary>
public class RtpCanoneResponse
{
    /// <summary>Codice della tipologia di contratto (PSP_PAGOPA, ALTRI, CR).</summary>
    public string? TipologiaContratto { get; set; }

    /// <summary>Componente del canone: FASCIA, FISSO o FEE.</summary>
    public string? Componente { get; set; }

    /// <summary>Descrizione della voce.</summary>
    public string? Descrizione { get; set; }

    /// <summary>Estremo inferiore della fascia; null se la voce non ha fasce.</summary>
    public long? TrxDa { get; set; }

    /// <summary>Estremo superiore della fascia; null se la voce non ha fasce o la fascia è aperta.</summary>
    public long? TrxA { get; set; }

    /// <summary>Importo della voce, nell'unità indicata da Unita.</summary>
    public decimal? Importo { get; set; }

    /// <summary>Unità dell'importo: MESE o RTP.</summary>
    public string? Unita { get; set; }

    /// <summary>Inizio di validità.</summary>
    public DateTime? DataInizioValidita { get; set; }

    /// <summary>Fine di validità; null = ancora valida.</summary>
    public DateTime? DataFineValidita { get; set; }
}
