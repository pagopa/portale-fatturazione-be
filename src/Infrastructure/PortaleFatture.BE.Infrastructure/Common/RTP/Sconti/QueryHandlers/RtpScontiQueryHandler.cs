using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.QueryHandlers;

/// <summary>
/// Legge il listino degli sconti RTP delegando a <see cref="RtpScontiQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpScontiQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpScontiQuery, IEnumerable<RtpScontoDto>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge il listino degli sconti RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<RtpScontoDto>> Handle(RtpScontiQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpScontiQueryPersistence(command), ct);
    }
}
