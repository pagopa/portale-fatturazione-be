using System.Data;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

/// <summary>
/// Legge le tipologie di contratto distinte da [be].[vwRtpContracts], con la descrizione della vista.
/// </summary>
/// <param name="command">La query (senza filtri).</param>
public sealed class RtpContrattiTipologieQueryPersistence(RtpContrattiTipologieQuery command) : DapperBase, IQuery<IEnumerable<RtpCodiceDescrizioneDto>>
{
    private readonly RtpContrattiTipologieQuery _command = command;

    /// <summary>
    /// Restituisce le tipologie presenti, nell'ordine dei requisiti (PSP pagoPA, Altri, CR); un codice
    /// sconosciuto va in fondo.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>Le tipologie con codice e descrizione.</returns>
    public async Task<IEnumerable<RtpCodiceDescrizioneDto>> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var tipologie = await ((IDatabase)this).SelectAsync<RtpCodiceDescrizioneDto>(
            connection!, RtpContrattiSQLBuilder.SelectTipologie(), new { }, transaction);
        return [.. tipologie.OrderBy(t => RtpTipologiaContratto.Ordine(t.Codice)).ThenBy(t => t.Codice)];
    }
}
