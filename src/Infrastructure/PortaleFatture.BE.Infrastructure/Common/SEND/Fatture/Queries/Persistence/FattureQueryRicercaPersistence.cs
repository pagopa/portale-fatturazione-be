using System.Data;
using PortaleFatture.BE.Core.Entities.SEND.SelfCare.Dto;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence.Builder;
using PortaleFatture.BE.Infrastructure.Common.SEND.Tipologie.Queries.Persistence.Builder;

namespace PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence;

public class FattureQueryRicercaPersistence(FattureQueryRicerca command) : DapperBase, IQuery<FattureListaDto?>
{
    private readonly FattureQueryRicerca _command = command;
    private static readonly string _sqlSelectEnti = EnteSQLBuilder.SelectAll();
    public async Task<FattureListaDto?> Execute(IDbConnection? connection, string schema, IDbTransaction? transaction, CancellationToken cancellationToken = default)
    {
        var computedFatture = new List<FatturaDto>();

        var anno = _command.Anno;
        var mese = _command.Mese;
        var tipoFattura = _command.TipologiaFattura;

        // Scelta ramo (EMESSE vs NON FATTURATE) + risoluzione del filtro tipologia sulla colonna giusta:
        // logica pura estratta nel builder (unit-testabile). Vedi FattureQueryRicercaBuilderTests.
        var sqlFatture = FattureQueryRicercaBuilder.SelectFattureRicerca(_command.Cancellata, !tipoFattura.IsNullNotAny());
        var sqlEnti = _sqlSelectEnti.Add(schema);

        // EMESSE: le posizioni arrivano come result set tabellari (dizionario dei testi e righe), non piu' come JSON annidato
        // dentro listaFatture (26/11/2026: erano l'81% del JSON e la lettura andava in timeout).
        var emesse = !_command.Cancellata;
        var sql = emesse
            ? string.Join(";", sqlEnti, sqlFatture, FattureQueryRicercaBuilder.SelectPosizioniEmesse(!tipoFattura.IsNullNotAny()))
            : string.Join(";", sqlEnti, sqlFatture);
        
        var query = new
        {
            AnnoRiferimento = anno,
            MeseRiferimento = mese,
            TipologiaFattura = tipoFattura,
            FkIdTipoContratto = _command.FkIdTipoContratto,
            FatturaInviata = _command.FatturaInviata
        };

        using var values = await ((IDatabase)this).QueryMultipleAsync<FattureListaDto>(
            connection!,
            sql,
            query,
            transaction,
            commandTimeout: CommandTimeoutSecondi);

        var enti = await values.ReadAsync<EnteContrattoDto>();
        var fatture = await values.ReadFirstAsync<FattureListaDto>();
        // EMESSE: dizionario dei testi (terzo result set) e righe che lo referenziano (quarto).
        var testi = emesse
            ? (await values.ReadAsync<(int IdTesto, string Testo)>()).ToDictionary(t => t.IdTesto, t => t.Testo)
            : null;
        var posizioni = emesse
            ? (await values.ReadAsync<PosizioneRigaDto>()).ToLookup(r => r.IdFattura)
            : null;

        if (!_command.IdEnti!.IsNullNotAny())
            enti = enti.Where(x => _command.IdEnti!.Contains(x.IdEnte)).ToList();

        foreach (var f in fatture)
        {
            // Match ente case-insensitive: SQL Server confronta i GUID case-insensitive, quindi la vista
            // (be.vwDocumentiEmessiNonFatturati) puo' restituire un IstitutioID con casing diverso da
            // pfd.Enti (es. FkIdEnte maiuscolo in cfg.GestioneFatture). Un '==' case-sensitive scartava la
            // riga -> lista vuota -> 404. Vedi FattureRicercaApiIntegrationTests.NonFatturate_CasingEnteDiverso.
            var ente = enti.FirstOrDefault(x => string.Equals(x.IdEnte, f.fattura!.IstitutioID, StringComparison.OrdinalIgnoreCase));
            if (ente != null)
            {
                computedFatture.Add(f);
                f.fattura!.RagioneSociale = ente.RagioneSociale;
                f.fattura!.TipoContratto = ente.TipoContratto;
                f.fattura!.IdContratto = ente.IdContratto;

                //ordina posizioni
                f.fattura.Posizioni = posizioni is null
                    ? f.fattura!.Posizioni?.OrderBy(p => p.NumeroLinea).ToList()
                    : Posizioni(posizioni[f.fattura!.IdFattura], testi!);
            }
        }
        var fattData = new FattureListaDto(); 

        fattData.AddRange(computedFatture);
        return fattData;
    }

    /// <summary>
    /// Timeout del comando per questa sola query. Il timeout di SqlClient vale per tutta la lettura del
    /// risultato, non solo per l'esecuzione: con il default di 30 s un mese pesante andava in errore.
    /// </summary>
    private const int CommandTimeoutSecondi = 120;

    /// <summary>
    /// Ordine identico a quello di prima: la subquery ordinava per <c>CodiciMateriali.Ordinamento</c> e la
    /// persistence riordinava per <c>NumeroLinea</c> con un sort stabile, quindi a parità di linea vinceva
    /// l'anagrafica (NULL per primo). Nessuna riga resta <c>null</c>, come FOR JSON su un insieme vuoto.
    /// Il testo viene dal dizionario: le righe con lo stesso testo condividono la stessa stringa.
    /// </summary>
    public static List<PosizioniDto>? Posizioni(IEnumerable<PosizioneRigaDto> righe, IReadOnlyDictionary<int, string> testi)
    {
        var ordinate = righe
            .OrderBy(r => r.NumeroLinea)
            .ThenBy(r => r.Ordinamento)
            .Select(r => r.ToPosizioniDto(testi))
            .ToList();
        return ordinate.Count == 0 ? null : ordinate;
    }
}