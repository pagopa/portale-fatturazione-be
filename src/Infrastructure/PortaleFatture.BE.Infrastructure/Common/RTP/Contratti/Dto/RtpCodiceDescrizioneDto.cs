namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

/// <summary>
/// Voce di un filtro RTP a codici (es. tipologia di contratto): il codice da rimandare nei filtri e la
/// descrizione da mostrare, entrambi letti dalla vista.
/// </summary>
public sealed class RtpCodiceDescrizioneDto
{
    /// <summary>Codice, da rimandare nel filtro.</summary>
    public string? Codice { get; set; }

    /// <summary>Descrizione da mostrare.</summary>
    public string? Descrizione { get; set; }
}
