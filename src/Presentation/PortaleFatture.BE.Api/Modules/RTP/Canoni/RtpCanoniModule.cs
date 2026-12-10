using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PortaleFatture.BE.Api.Infrastructure;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Request;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Identity;
using static Microsoft.AspNetCore.Http.TypedResults;

namespace PortaleFatture.BE.Api.Modules.RTP.Canoni;

/// <summary>
/// Pagina "Canoni" RTP (PF-1040): rotte api/rtp/canoni*, solo con il flag RTP acceso e solo per il profilo
/// prod-pagopa-rtp (PagoPARtpPolicy, D9). Griglia = listino, report = canone applicato (Q2). Lista vuota = 404.
/// </summary>
[FeatureFlag(FeatureFlags.RTP)]
public partial class RtpCanoniModule : Module, IRegistrableModule
{
    /// <summary>
    /// Listino dei canoni; body assente = listino completo.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Periodo di validità e tipologie, facoltativi.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Le voci del listino, o 404 se non ce ne sono.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<List<RtpCanoneResponse>>, NotFound>> PostRtpCanoni(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpCanoniRequest? request,
    [FromServices] IMediator handler)
    {
        var canoni = await handler.Send((request ?? new RtpCanoniRequest()).Map(context.GetAuthInfo()));
        return canoni.IsNullNotAny() ? NotFound() : Ok(canoni.Map().ToList());
    }

    /// <summary>
    /// Report "Canoni RTP" in Excel: canone applicato ai contratti in un mese, uno sheet per tipologia;
    /// body assente = ultimo mese disponibile.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Periodo e tipologie, facoltativi.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Il file xlsx, o 404 se nessun canone soddisfa il filtro.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<IResult> PostRtpCanoniDownload(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpCanoniRequest? request,
    [FromServices] IMediator handler)
    {
        var canoni = (await handler.Send((request ?? new RtpCanoniRequest()).MapApplicati(context.GetAuthInfo()))).ToList();
        if (canoni.Count == 0)
            return NotFound();
        return Results.Stream(canoni.ToExcelCanoni(), "application/vnd.ms-excel", $"{Guid.NewGuid()}.xlsx");
    }
}
