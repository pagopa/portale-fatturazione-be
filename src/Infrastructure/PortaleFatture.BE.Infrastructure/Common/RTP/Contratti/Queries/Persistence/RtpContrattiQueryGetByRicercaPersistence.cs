using System.Data;
using Dapper;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence;

/// <summary>
/// Esegue la ricerca dei contratti RTP su [be].[vwRtpContracts]: righe della pagina e conteggio totale in
/// un'unica chiamata (QueryMultiple), con lo stesso periodo e lo stesso filtro.
/// </summary>
/// <param name="command">La query con periodo, filtri e paginazione.</param>
public sealed class RtpContrattiQueryGetByRicercaPersistence(RtpContrattiQueryGetByRicerca command) : DapperBase, IQuery<RtpContrattiListDto>
{
    private readonly RtpContrattiQueryGetByRicerca _command = command;

    /// <summary>
    /// Risolve il periodo (anno e mese facoltativi), compone il filtro e legge la pagina ordinata per
    /// ragione sociale e il conteggio totale.
    /// </summary>
    /// <param name="connection">La connessione al database.</param>
    /// <param name="schema">Lo schema del contesto (non usato: la vista è nello schema be).</param>
    /// <param name="transaction">La transazione corrente, se presente.</param>
    /// <param name="cancellationToken">Il token di annullamento.</param>
    /// <returns>I contratti della pagina e il conteggio totale.</returns>
    public async Task<RtpContrattiListDto> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var parameters = new DynamicParameters();
        parameters.Add("Year", _command.Year, DbType.Int32);
        parameters.Add("Month", _command.Month, DbType.Int32);

        // la paginazione si applica solo se arrivano entrambi i parametri
        var offset = string.Empty;
        if (_command.Page.HasValue && _command.Size.HasValue)
        {
            offset = RtpContrattiSQLBuilder.OffSet();
            parameters.Add("Page", _command.Page, DbType.Int32);
            parameters.Add("Size", _command.Size, DbType.Int32);
        }

        var conTipologie = !_command.Tipologie.IsNullNotAny();
        if (conTipologie)
            parameters.Add("Tipologie", _command.Tipologie);

        var conContratti = !_command.ContractIds.IsNullNotAny();
        if (conContratti)
            parameters.Add("ContractIds", _command.ContractIds);

        var where = RtpContrattiSQLBuilder.Where(conTipologie, conContratti);
        var sql = RtpContrattiSQLBuilder.Periodo()
            + RtpContrattiSQLBuilder.SelectAll() + where + RtpContrattiSQLBuilder.OrderBy() + offset + ";"
            + RtpContrattiSQLBuilder.SelectAllCount() + where;

        using var values = await ((IDatabase)this).QueryMultipleAsync<RtpContrattoDto>(
            connection!,
            sql,
            parameters,
            transaction,
            CommandType.Text,
            null,
            CommandFlags.NoCache);

        return new RtpContrattiListDto
        {
            Contratti = await values.ReadAsync<RtpContrattoDto>(),
            Count = await values.ReadFirstAsync<int>()
        };
    }
}
