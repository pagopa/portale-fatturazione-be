using System.Data;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

/// <summary>
/// Legge gli anni distinti da [be].[vwRtpContracts], dal più recente.
/// </summary>
/// <param name="command">La query (senza filtri).</param>
public sealed class RtpContrattiAnniQueryPersistence(RtpContrattiAnniQuery command) : DapperBase, IQuery<IEnumerable<int>>
{
    private readonly RtpContrattiAnniQuery _command = command;

    /// <summary>
    /// Restituisce gli anni con almeno un contratto.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>Gli anni, in ordine decrescente.</returns>
    public async Task<IEnumerable<int>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
        => await ((IDatabase)this).SelectAsync<int>(connection!, RtpContrattiSQLBuilder.SelectAnni(), new { }, transaction);
}
