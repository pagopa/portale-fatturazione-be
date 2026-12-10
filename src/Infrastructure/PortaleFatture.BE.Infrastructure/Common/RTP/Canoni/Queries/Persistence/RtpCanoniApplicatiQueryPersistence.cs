using System.Data;
using Dapper;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence;

/// <summary>
/// Legge i canoni RTP applicati ai contratti in un mese da [be].[vwRtpCanoniApplicati].
/// </summary>
/// <param name="command">La query con periodo e tipologie.</param>
public sealed class RtpCanoniApplicatiQueryPersistence(RtpCanoniApplicatiQuery command) : DapperBase, IQuery<IEnumerable<RtpCanoneApplicatoDto>>
{
    private readonly RtpCanoniApplicatiQuery _command = command;

    /// <summary>
    /// Risolve il periodo (anno e mese facoltativi) e legge i canoni applicati, per ragione sociale.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>I canoni applicati del mese.</returns>
    public async Task<IEnumerable<RtpCanoneApplicatoDto>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Year", _command.Year, DbType.Int32);
        parameters.Add("Month", _command.Month, DbType.Int32);

        var conTipologie = !_command.Tipologie.IsNullNotAny();
        if (conTipologie)
            parameters.Add("Tipologie", _command.Tipologie);

        return await ((IDatabase)this).SelectAsync<RtpCanoneApplicatoDto>(
            connection!, RtpCanoniSQLBuilder.SelectApplicati(conTipologie), parameters, transaction);
    }
}
