using System.Data;
using Dapper;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence.Builder;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence;

/// <summary>
/// Legge il listino dei canoni RTP da [be].[vwRtpCanoni], filtrato per validità sul periodo e per tipologia.
/// </summary>
/// <param name="command">La query con periodo e tipologie.</param>
public sealed class RtpCanoniQueryPersistence(RtpCanoniQuery command) : DapperBase, IQuery<IEnumerable<RtpCanoneDto>>
{
    private readonly RtpCanoniQuery _command = command;

    /// <summary>
    /// Restituisce le voci del listino nell'ordine dei requisiti (PSP pagoPA, Altri, CR); un anno o un mese
    /// fuori dominio danno un listino vuoto senza interrogare il database.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>Le voci del listino.</returns>
    public async Task<IEnumerable<RtpCanoneDto>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        if (!RtpPeriodo.TryIntervallo(_command.Year, _command.Month, out var intervallo))
            return [];

        var parameters = new DynamicParameters();
        if (intervallo.HasValue)
        {
            parameters.Add("Inizio", intervallo.Value.Inizio, DbType.Date);
            parameters.Add("Fine", intervallo.Value.Fine, DbType.Date);
        }

        var conTipologie = !_command.Tipologie.IsNullNotAny();
        if (conTipologie)
            parameters.Add("Tipologie", _command.Tipologie);

        var voci = await ((IDatabase)this).SelectAsync<RtpCanoneDto>(
            connection!, RtpCanoniSQLBuilder.SelectListino(intervallo.HasValue, conTipologie), parameters, transaction);

        // OrderBy è stabile: dentro la tipologia resta l'ordine della query (fasce, poi fisso e fee)
        return [.. voci.OrderBy(v => RtpTipologiaContratto.Ordine(v.TipologiaContratto)).ThenBy(v => v.TipologiaContratto)];
    }
}
