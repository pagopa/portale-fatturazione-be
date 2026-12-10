namespace PortaleFatture.BE.Api.Modules.RTP.Contratti.Response;

/// <summary>
/// Voce di un filtro RTP a codici: il codice da rimandare nei filtri e la descrizione da mostrare.
/// </summary>
public class RtpCodiceDescrizioneResponse
{
    /// <summary>Codice, da rimandare nel filtro.</summary>
    public string? Codice { get; set; }

    /// <summary>Descrizione da mostrare.</summary>
    public string? Descrizione { get; set; }
}
