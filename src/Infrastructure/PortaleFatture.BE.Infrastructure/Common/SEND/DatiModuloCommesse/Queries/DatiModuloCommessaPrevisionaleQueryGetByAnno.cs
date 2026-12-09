using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Entities.SEND.DatiModuloCommesse.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.Queries;
public class DatiModuloCommessaPrevisionaleQueryGetByAnno(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<ModuloCommessaPrevisionaleTotaleDto>?>
{
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;
    public int? AnnoValidita { get; set; }
    public int? MeseValidita { get; set; }

    /// <summary>
    /// Se <c>false</c> i mesi tornano senza <c>ValoriRegione</c> e la query dei valori per regione non
    /// viene eseguita. Da spegnere per chi delle regioni non fa nulla (es. <c>obbligatori/verifica</c>,
    /// che guarda solo <c>Source</c> e <c>TotaleNotifiche</c>).
    /// </summary>
    public bool RecuperaRegioni { get; set; } = true;

    /// <summary>
    /// Se <c>true</c> i valori per regione vengono letti solo per i mesi obbligatori; gli altri mesi
    /// tornano comunque, senza <c>ValoriRegione</c>. Per chi scarta i mesi non obbligatori
    /// (es. <c>obbligatori/lista</c>).
    /// </summary>
    public bool RegioniSoloObbligatori { get; set; }
}
