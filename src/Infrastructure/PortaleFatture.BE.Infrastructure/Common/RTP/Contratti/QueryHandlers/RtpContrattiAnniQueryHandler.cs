using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.QueryHandlers;

/// <summary>
/// Legge gli anni dell'anagrafica RTP delegando a <see cref="RtpContrattiAnniQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpContrattiAnniQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpContrattiAnniQuery, IEnumerable<int>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge gli anni dell'anagrafica RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<int>> Handle(RtpContrattiAnniQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpContrattiAnniQueryPersistence(command), ct);
    }
}
