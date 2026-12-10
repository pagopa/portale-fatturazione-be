using MediatR;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.QueryHandlers;

/// <summary>
/// Esegue la ricerca dei contratti RTP delegando a <see cref="RtpContrattiQueryGetByRicercaPersistence"/>.
/// </summary>
/// <param name="factory">La factory del contesto database.</param>
public sealed class RtpContrattiQueryGetByRicercaHandler(IFattureDbContextFactory factory)
    : IRequestHandler<RtpContrattiQueryGetByRicerca, RtpContrattiListDto>
{
    private readonly IFattureDbContextFactory _factory = factory;

    /// <summary>
    /// Esegue la ricerca dei contratti RTP.
    /// </summary>
    /// <param name="command">La query.</param>
    /// <param name="ct">Il token di annullamento.</param>
    /// <returns>Il risultato letto dalla vista.</returns>
    public async Task<RtpContrattiListDto> Handle(RtpContrattiQueryGetByRicerca command, CancellationToken ct)
    {
        using var uow = await _factory.Create(cancellationToken: ct);
        return await uow.Query(new RtpContrattiQueryGetByRicercaPersistence(command), ct);
    }
}
