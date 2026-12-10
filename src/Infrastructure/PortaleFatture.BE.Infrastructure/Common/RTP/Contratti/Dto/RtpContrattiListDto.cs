namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

/// <summary>
/// Contratti RTP della pagina richiesta, con il conteggio totale di quelli che soddisfano il filtro.
/// </summary>
public sealed class RtpContrattiListDto
{
    /// <summary>Contratti della pagina (tutti, se la ricerca non è paginata).</summary>
    public IEnumerable<RtpContrattoDto>? Contratti { get; set; }

    /// <summary>Numero totale dei contratti che soddisfano il filtro, indipendente dalla paginazione.</summary>
    public int Count { get; set; }
}
