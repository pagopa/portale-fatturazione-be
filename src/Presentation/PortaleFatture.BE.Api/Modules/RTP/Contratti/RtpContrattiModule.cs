using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using PortaleFatture.BE.Api.Infrastructure;
using PortaleFatture.BE.Api.Modules.RTP.Contratti.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Contratti.Request;
using PortaleFatture.BE.Api.Modules.RTP.Contratti.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Identity;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;
using static Microsoft.AspNetCore.Http.TypedResults;

namespace PortaleFatture.BE.Api.Modules.RTP.Contratti;

/// <summary>
/// Anagrafica contratti RTP (PF-1040): rotte api/rtp/contracts*, solo con il flag RTP acceso e solo per il
/// profilo prod-pagopa-rtp (PagoPARtpPolicy, D9). Lista vuota = 404.
/// </summary>
[FeatureFlag(FeatureFlags.RTP)]
public partial class RtpContrattiModule : Module, IRegistrableModule
{
    /// <summary>
    /// Anni con contratti RTP (filtro "Anno"), dal più recente.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Gli anni, o 404 se non ce ne sono.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<List<int>>, NotFound>> GetRtpContrattiAnni(
    HttpContext context,
    [FromServices] IMediator handler)
    {
        var anni = await handler.Send(new RtpContrattiAnniQuery(context.GetAuthInfo()));
        return anni.IsNullNotAny() ? NotFound() : Ok(anni.ToList());
    }

    /// <summary>
    /// Mesi di un anno con contratti RTP (filtro "Mese"); body assente o anno null = ultimo anno.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">L'anno, facoltativo.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>I mesi in ordine crescente, o 404 se non ce ne sono.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<List<int>>, NotFound>> PostRtpContrattiMesi(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpAnnoRequest? request,
    [FromServices] IMediator handler)
    {
        var mesi = await handler.Send((request ?? new RtpAnnoRequest()).MapMesi(context.GetAuthInfo()));
        return mesi.IsNullNotAny() ? NotFound() : Ok(mesi.ToList());
    }

    /// <summary>
    /// Tipologie di contratto presenti (filtro "Tipologia contratto"), con codice e descrizione della vista.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Le tipologie nell'ordine dei requisiti, o 404 se non ce ne sono.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<List<RtpCodiceDescrizioneResponse>>, NotFound>> GetRtpContrattiTipologie(
    HttpContext context,
    [FromServices] IMediator handler)
    {
        var tipologie = await handler.Send(new RtpContrattiTipologieQuery(context.GetAuthInfo()));
        return tipologie.IsNullNotAny() ? NotFound() : Ok(tipologie.Map().ToList());
    }

    /// <summary>
    /// Griglia dell'anagrafica contratti di un mese, paginata; body assente = ultimo mese, nessun filtro.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Periodo e filtri, facoltativi.</param>
    /// <param name="page">Il numero della pagina (da 1).</param>
    /// <param name="pageSize">Il numero di righe per pagina.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>La pagina con il conteggio totale, o 404 se nessun contratto soddisfa il filtro.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<Results<Ok<RtpContrattiListResponse>, NotFound>> PostRtpContratti(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpContrattiRequest? request,
    [FromQuery] int page,
    [FromQuery] int pageSize,
    [FromServices] IMediator handler)
    {
        var contratti = await handler.Send((request ?? new RtpContrattiRequest()).Map(context.GetAuthInfo(), page, pageSize));
        return contratti.Count == 0 ? NotFound() : Ok(contratti.Map());
    }

    /// <summary>
    /// Report "Anagrafica" in Excel: stesse righe della griglia, senza paginazione, uno sheet per tipologia.
    /// </summary>
    /// <param name="context">Il contesto HTTP della richiesta.</param>
    /// <param name="request">Periodo e filtri, facoltativi.</param>
    /// <param name="handler">Il mediatore.</param>
    /// <returns>Il file xlsx, o 404 se nessun contratto soddisfa il filtro.</returns>
    [Authorize(Roles = $"{Ruolo.OPERATOR}, {Ruolo.ADMIN}", Policy = Module.PagoPARtpPolicy)]
    [EnableCors(CORSLabel)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    private async Task<IResult> PostRtpContrattiDownload(
    HttpContext context,
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RtpContrattiRequest? request,
    [FromServices] IMediator handler)
    {
        var contratti = await handler.Send((request ?? new RtpContrattiRequest()).Map(context.GetAuthInfo()));
        if (contratti.Count == 0)
            return NotFound();
        return Results.Stream(contratti.ToExcelAnagrafica(), "application/vnd.ms-excel", $"{Guid.NewGuid()}.xlsx");
    }
}
