namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;

/// <summary>
/// Voce del listino dei canoni RTP, letta da [be].[vwRtpCanoni] (PF-1040): una fascia, un canone fisso o
/// una fee, per tipologia di contratto. Gli importi arrivano dalla vista, non si ricalcolano.
/// </summary>
public sealed class RtpCanoneDto
{
    /// <summary>Codice della tipologia di contratto (<c>PSP_PAGOPA</c>, <c>ALTRI</c>, <c>CR</c>).</summary>
    public string? TipologiaContratto { get; set; }

    /// <summary>Componente del canone: <c>FASCIA</c>, <c>FISSO</c> o <c>FEE</c>.</summary>
    public string? Componente { get; set; }

    /// <summary>Descrizione della voce.</summary>
    public string? Descrizione { get; set; }

    /// <summary>Estremo inferiore della fascia (transazioni o RTP); null se la voce non ha fasce.</summary>
    public long? TrxDa { get; set; }

    /// <summary>Estremo superiore della fascia; null se la voce non ha fasce o la fascia è aperta.</summary>
    public long? TrxA { get; set; }

    /// <summary>Importo della voce, nell'unità indicata da <see cref="Unita"/>.</summary>
    public decimal? Importo { get; set; }

    /// <summary>Unità dell'importo: <c>MESE</c> (canone mensile) o <c>RTP</c> (fee per RTP).</summary>
    public string? Unita { get; set; }

    /// <summary>Inizio di validità della voce.</summary>
    public DateTime? DataInizioValidita { get; set; }

    /// <summary>Fine di validità della voce; null = ancora valida.</summary>
    public DateTime? DataFineValidita { get; set; }
}
