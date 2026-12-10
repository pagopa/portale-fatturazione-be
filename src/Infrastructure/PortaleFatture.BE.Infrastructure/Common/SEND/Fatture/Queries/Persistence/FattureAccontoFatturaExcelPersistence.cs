using System.Data;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence;

public class FattureAccontoFatturaExcelPersistence(FattureAccontoExcelQuery command) : DapperBase, IQuery<IEnumerable<FattureAccontoExcelDto>?>
{
    private readonly FattureAccontoExcelQuery _command = command;
    private static readonly string _sql = FattureAccontoFatturaExcelBuilder.SelectAcconto();
    public async Task<IEnumerable<FattureAccontoExcelDto>?> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var anno = _command.Anno;
        var mese = _command.Mese;
        var where = " where f.Anno= @anno and f.mese=@mese ";

        // FIX bug #960:
        // 1) usare l'alias corretto della vista (vFattureAcconto f), non un inesistente "t"
        // 2) usare += per concatenare, non = (altrimenti si perde la WHERE iniziale)
        if (!_command.IdEnti!.IsNullNotAny())
            where += " AND f.IdEnte in @IdEnti ";

        if (_command.FkIdTipoContratto.HasValue)
            where += " AND c.FkIdTipoContratto = @FkIdTipoContratto ";

        var sql = _sql + where;

        var query = new
        {
            Anno = anno,
            Mese = mese,
            _command.IdEnti,
            _command.FkIdTipoContratto,
            _command.FatturaInviata
        };

        var fatture = (await ((IDatabase)this).SelectAsync<FattureAccontoExcelDto>(
        connection!,
        sql,
        query,
        transaction)).ToList();

        // La vista pfd.vFattureAcconto espone l'imponibile degli storni dell'anticipo come sta in
        // pfd.FattureRighe, cioe' positivo. Nel report lo storno va in negativo, come nei report dei saldi.
        foreach (var fattura in fatture)
        {
            fattura.ImponibileStornoAnalogico = InNegativo(fattura.ImponibileStornoAnalogico);
            fattura.ImponibileStornoDigitale = InNegativo(fattura.ImponibileStornoDigitale);
        }

        return fatture;
    }

    /// <summary>
    /// Segno dello storno nel report. Non e' un semplice cambio di segno: un valore gia' negativo resta
    /// negativo, cosi' il report non si inverte se un giorno la vista esponesse lo storno col segno.
    /// </summary>
    private static decimal InNegativo(decimal imponibile) => imponibile == 0 ? 0 : -Math.Abs(imponibile);
}