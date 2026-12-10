using System.Data;
using Dapper;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence;

/// <summary>
/// Legge gli sconti RTP applicati in un mese da [be].[vwRtpScontiApplicati].
/// </summary>
/// <param name="command">La query con periodo e tipologie.</param>
public sealed class RtpScontiApplicatiQueryPersistence(RtpScontiApplicatiQuery command) : DapperBase, IQuery<IEnumerable<RtpScontoApplicatoDto>>
{
    private readonly RtpScontiApplicatiQuery _command = command;

    /// <summary>
    /// Risolve il periodo (anno e mese facoltativi) e legge gli sconti applicati, per ragione sociale.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>Gli sconti applicati del mese.</returns>
    public async Task<IEnumerable<RtpScontoApplicatoDto>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Year", _command.Year, DbType.Int32);
        parameters.Add("Month", _command.Month, DbType.Int32);

        var conTipologie = !_command.Tipologie.IsNullNotAny();
        if (conTipologie)
            parameters.Add("Tipologie", _command.Tipologie);

        return await ((IDatabase)this).SelectAsync<RtpScontoApplicatoDto>(
            connection!, RtpScontiSQLBuilder.SelectApplicati(conTipologie), parameters, transaction);
    }
}
