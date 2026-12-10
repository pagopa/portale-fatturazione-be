using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.QueryHandlers;

/// <summary>
/// Legge i canoni RTP applicati delegando a <see cref="RtpCanoniApplicatiQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpCanoniApplicatiQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpCanoniApplicatiQuery, IEnumerable<RtpCanoneApplicatoDto>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge i canoni RTP applicati.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<RtpCanoneApplicatoDto>> Handle(RtpCanoniApplicatiQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpCanoniApplicatiQueryPersistence(command), ct);
    }
}
