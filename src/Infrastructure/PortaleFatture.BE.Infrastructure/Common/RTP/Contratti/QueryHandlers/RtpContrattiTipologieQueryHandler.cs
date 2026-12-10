using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.QueryHandlers;

/// <summary>
/// Legge le tipologie di contratto RTP delegando a <see cref="RtpContrattiTipologieQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpContrattiTipologieQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpContrattiTipologieQuery, IEnumerable<RtpCodiceDescrizioneDto>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge le tipologie di contratto RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<RtpCodiceDescrizioneDto>> Handle(RtpContrattiTipologieQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpContrattiTipologieQueryPersistence(command), ct);
    }
}
