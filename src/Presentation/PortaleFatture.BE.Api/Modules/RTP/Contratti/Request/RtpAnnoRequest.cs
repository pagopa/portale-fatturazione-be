namespace PortaleFatture.BE.Api.Modules.RTP.Contratti.Request;

/// <summary>
/// Anno di cui elencare i periodi (es. api/rtp/contracts/months).
/// </summary>
public class RtpAnnoRequest
{
    /// <summary>
    /// Anno; null = l'ultimo anno disponibile.
    /// </summary>
    public int? Year { get; set; }
}
