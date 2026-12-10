using System.Data;
using Dapper;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence;

/// <summary>
/// Legge il listino degli sconti RTP da [be].[vwRtpSconti], filtrato per anno e per tipologia.
/// </summary>
/// <param name="command">La query con anno e tipologie.</param>
public sealed class RtpScontiQueryPersistence(RtpScontiQuery command) : DapperBase, IQuery<IEnumerable<RtpScontoDto>>
{
    private readonly RtpScontiQuery _command = command;

    /// <summary>
    /// Restituisce le voci del listino nell'ordine dei requisiti (PSP pagoPA, Altri, TSP).
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>Le voci del listino.</returns>
    public async Task<IEnumerable<RtpScontoDto>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var parameters = new DynamicParameters();
        var conAnno = _command.Year.HasValue;
        if (conAnno)
            parameters.Add("Year", _command.Year, DbType.Int32);

        var conTipologie = !_command.Tipologie.IsNullNotAny();
        if (conTipologie)
            parameters.Add("Tipologie", _command.Tipologie);

        var voci = await ((IDatabase)this).SelectAsync<RtpScontoDto>(
            connection!, RtpScontiSQLBuilder.SelectListino(conAnno, conTipologie), parameters, transaction);

        // OrderBy è stabile: dentro la tipologia resta l'ordine della query (anno, fascia)
        return [.. voci.OrderBy(v => RtpTipologiaSconto.Ordine(v.TipologiaSconto)).ThenBy(v => v.TipologiaSconto)];
    }
}
