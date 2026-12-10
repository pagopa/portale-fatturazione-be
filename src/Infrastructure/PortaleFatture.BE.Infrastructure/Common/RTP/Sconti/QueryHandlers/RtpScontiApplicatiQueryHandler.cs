using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.QueryHandlers;

/// <summary>
/// Legge gli sconti RTP applicati delegando a <see cref="RtpScontiApplicatiQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpScontiApplicatiQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpScontiApplicatiQuery, IEnumerable<RtpScontoApplicatoDto>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge gli sconti RTP applicati.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<RtpScontoApplicatoDto>> Handle(RtpScontiApplicatiQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpScontiApplicatiQueryPersistence(command), ct);
    }
}
