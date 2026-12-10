using System.Data;
using Dapper;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

/// <summary>
/// Legge i mesi distinti di un anno da [be].[vwRtpContracts]; anno assente = ultimo anno disponibile.
/// </summary>
/// <param name="command">La query con l'anno.</param>
public sealed class RtpContrattiMesiQueryPersistence(RtpContrattiMesiQuery command) : DapperBase, IQuery<IEnumerable<int>>
{
    private readonly RtpContrattiMesiQuery _command = command;

    /// <summary>
    /// Restituisce i mesi dell'anno con almeno un contratto.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>I mesi, in ordine crescente.</returns>
    public async Task<IEnumerable<int>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Year", _command.Year, DbType.Int32);
        return await ((IDatabase)this).SelectAsync<int>(
            connection!,
            RtpContrattiSQLBuilder.PeriodoAnno() + RtpContrattiSQLBuilder.SelectMesi(),
            parameters,
            transaction);
    }
}
