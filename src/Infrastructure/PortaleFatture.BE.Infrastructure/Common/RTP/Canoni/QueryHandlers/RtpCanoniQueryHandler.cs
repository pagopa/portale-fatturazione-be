using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.QueryHandlers;

/// <summary>
/// Legge il listino dei canoni RTP delegando a <see cref="RtpCanoniQueryPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpCanoniQueryHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpCanoniQuery, IEnumerable<RtpCanoneDto>>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Legge il listino dei canoni RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<IEnumerable<RtpCanoneDto>> Handle(RtpCanoniQuery command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpCanoniQueryPersistence(command), ct);
    }
}
