using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PortaleFatture.BE.Api.Infrastructure;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Request;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Identity;
using static Microsoft.AspNetCore.Http.TypedResults;

namespace PortaleFatture.BE.Api.Modules.RTP.Sconti;

/// <summary>
/// Pagina "Scontistiche" RTP (PF-1040): rotte api/rtp/sconti*, solo con il flag RTP acceso e solo per il
/// profilo prod-pagopa-rtp (PagoPARtpPolicy, D9). Griglia = listino, report = sconti applicati. Lista vuota = 404.
/// </summary>
[FeatureFlag(FeatureFlags.RTP)]
public partial class RtpScontiModule : Module, IRegistrableModule
{
    /// <summary>
    /// Listino degli sconti; body assente = listino completo.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Anno e tipologie, facoltativi.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Le voci del listino, o 404 se non ce ne sono.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<List<RtpScontoResponse>>, NotFound>> PostRtpSconti(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpScontiRequest? request,
    [FromServices] IMediator handler)
    {
        var sconti = await handler.Send((request ?? new RtpScontiRequest()).Map(context.GetAuthInfo()));
        return sconti.IsNullNotAny() ? NotFound() : Ok(sconti.Map().ToList());
    }

    /// <summary>
    /// Report "Sconti RTP" in Excel: sconti applicati in un mese, uno sheet per tipologia di sconto;
    /// body assente = ultimo mese disponibile.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Periodo e tipologie, facoltativi.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Il file xlsx, o 404 se nessuno sconto soddisfa il filtro.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<IResult> PostRtpScontiDownload(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpScontiRequest? request,
    [FromServices] IMediator handler)
    {
        var sconti = (await handler.Send((request ?? new RtpScontiRequest()).MapApplicati(context.GetAuthInfo()))).ToList();
        if (sconti.Count == 0)
            return NotFound();
        return Results.Stream(sconti.ToExcelSconti(), "application/vnd.ms-excel", $"{Guid.NewGuid()}.xlsx");
    }
}
