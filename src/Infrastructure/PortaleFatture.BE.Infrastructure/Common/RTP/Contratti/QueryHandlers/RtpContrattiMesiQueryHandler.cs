using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.QueryHandlers;

/// <summary>
/// Legge i mesi di un anno dell'anagrafica RTP delegando a <see cref="RtpContrattiMesiQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpContrattiMesiQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpContrattiMesiQuery, IEnumerable<int>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge i mesi di un anno dell'anagrafica RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<int>> Handle(RtpContrattiMesiQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpContrattiMesiQueryPersistence(command), ct);
    }
}
