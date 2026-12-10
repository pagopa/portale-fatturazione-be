using Dapper;
using Microsoft.Data.SqlClient;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Report dell'ACCONTO (`api/fatture/report`, `api/fatture/sospese/report`, `api/fatture/pagopa/non-inviate/report`):
/// le colonne "Storno Anticipo Analogico (50%)" e "Storno Anticipo Digitale (50%)" devono essere negative.
///
/// La vista `pfd.vFattureAcconto` espone l'imponibile delle righe di storno come sta in `pfd.FattureRighe`,
/// cioe' positivo, e il backend lo scriveva nell'Excel senza toccarlo: nei report dei saldi lo storno era
/// negativo, in quello dell'acconto no (segnalazione del 10/12/2026). Il segno lo mette ora
/// `FattureAccontoFatturaExcelPersistence`, dopo la lettura.
///
/// Periodo dedicato 2093/7, ente1 del seed (PAC, TOKEN-E1), tutto in una transazione annullata nel TearDown.
/// La riga `pfd.NotificheCount` serve perche' la query mette il periodo di NotificheCount nell'ON della
/// INNER JOIN su Contratti: senza, la fattura non esce (v. FattureReportNonFatturateHttpTests).
/// </summary>
[NonParallelizable]
[Category("Fatture")]
public class FattureAccontoStornoSegnoIntegrationTests
{
    private const int Anno = 2093;
    private const int Mese = 7;
    private const string Ente = "11111111-1111-1111-1111-111111111111";   // "Ente Test 1", PAC, TOKEN-E1
    private const string Contratto = "TOKEN-E1";

    private SqlConnection _connection = null!;
    private SqlTransaction _transaction = null!;

    [SetUp]
    public async Task Setup()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        TestDb.SkipSeOggettoAssente(LocalTestDb.ConnectionString, "pfd.vFattureAcconto");
        _connection = new SqlConnection(LocalTestDb.ConnectionString);
        await _connection.OpenAsync();
        _transaction = _connection.BeginTransaction();
        await _connection.ExecuteAsync("""
            INSERT INTO pfd.NotificheCount (internal_organization_id, contract_id, [year], [month],
                TotaleAnalogico, TotaleDigitale, TotaleNotificheAnalogiche, TotaleNotificheDigitali, Totale)
            VALUES (@ente, @contratto, @anno, @mese, 0, 0, 0, 0, 0)
            """, new { ente = Ente, contratto = Contratto, anno = Anno, mese = Mese }, _transaction);
    }

    [TearDown]
    public void Cleanup()
    {
        try
        {
            _transaction?.Rollback();
        }
        finally
        {
            _transaction?.Dispose();
            _connection?.Dispose();
        }
    }

    /// <summary>
    /// Il caso della segnalazione: storni salvati positivi, nel report devono uscire negativi. Con il segno
    /// giusto la riga quadra: acconto analogico + digitale + i due storni = totale della fattura.
    /// </summary>
    [Test]
    public async Task StorniPositiviNelDb_NelReportSonoNegativi_ELaRigaQuadra()
    {
        var id = await Acconto(totale: 1100m);
        await Riga(id, 1, "ACCONTO NOT.ANL.", 1000);
        await Riga(id, 2, "ACCONTO NOT.DIG.", 500);
        await Riga(id, 3, "STORNO 50% ANT.NA", 300);
        await Riga(id, 4, "STORNO 50% ANT.ND", 100);

        var righe = await Leggi();

        Assert.That(righe, Is.Not.Empty, "La fattura di acconto deve comparire nel report.");
        Assert.Multiple(() =>
        {
            foreach (var r in righe)
            {
                Assert.That(r.ImponibileStornoAnalogico, Is.EqualTo(-300m), "Storno Anticipo Analogico (50%)");
                Assert.That(r.ImponibileStornoDigitale, Is.EqualTo(-100m), "Storno Anticipo Digitale (50%)");
                Assert.That(r.ImponibileAccontoAnalogico, Is.EqualTo(1000m), "L'acconto analogico non cambia segno.");
                Assert.That(r.ImponibileAccontoDigitale, Is.EqualTo(500m), "L'acconto digitale non cambia segno.");
                Assert.That(r.ImponibileAccontoAnalogico + r.ImponibileAccontoDigitale
                            + r.ImponibileStornoAnalogico + r.ImponibileStornoDigitale,
                    Is.EqualTo(r.TotaleFattura), "Con gli storni negativi la riga quadra con il totale.");
            }
        });
    }

    /// <summary>La vista riconosce anche i codici "ACC STORN 50% ANT.NA/ND": stessa regola.</summary>
    [Test]
    public async Task CodiceAccStorn_StessoSegno()
    {
        var id = await Acconto(totale: 600m);
        await Riga(id, 1, "ACCONTO NOT.ANL.", 1000);
        await Riga(id, 2, "ACC STORN 50% ANT.NA", 250);
        await Riga(id, 3, "ACC STORN 50% ANT.ND", 150);

        var righe = await Leggi();

        Assert.That(righe, Is.Not.Empty);
        Assert.That(righe.Select(r => (r.ImponibileStornoAnalogico, r.ImponibileStornoDigitale)),
            Is.All.EqualTo((-250m, -150m)));
    }

    /// <summary>Acconto senza anticipo da stornare: le due colonne restano a zero.</summary>
    [Test]
    public async Task SenzaStorni_ColonneAZero()
    {
        var id = await Acconto(totale: 1500m);
        await Riga(id, 1, "ACCONTO NOT.ANL.", 1000);
        await Riga(id, 2, "ACCONTO NOT.DIG.", 500);

        var righe = await Leggi();

        Assert.That(righe, Is.Not.Empty);
        Assert.That(righe.Select(r => (r.ImponibileStornoAnalogico, r.ImponibileStornoDigitale)),
            Is.All.EqualTo((0m, 0m)));
    }

    /// <summary>
    /// Adversarial: se lo storno arrivasse gia' negativo (vista o dato cambiati), deve restare negativo.
    /// Un semplice cambio di segno lo riporterebbe positivo.
    /// </summary>
    [Test]
    public async Task StornoGiaNegativo_RestaNegativo()
    {
        var id = await Acconto(totale: 600m);
        await Riga(id, 1, "ACCONTO NOT.ANL.", 1000);
        await Riga(id, 2, "STORNO 50% ANT.NA", -300);
        await Riga(id, 3, "STORNO 50% ANT.ND", -100);

        var righe = await Leggi();

        Assert.That(righe, Is.Not.Empty);
        Assert.That(righe.Select(r => (r.ImponibileStornoAnalogico, r.ImponibileStornoDigitale)),
            Is.All.EqualTo((-300m, -100m)));
    }

    // --- helper ----------------------------------------------------------------------------------

    private async Task<List<FattureAccontoExcelDto>> Leggi() =>
        (await new FattureAccontoFatturaExcelPersistence(new FattureAccontoExcelQuery(new AuthenticationInfo())
        {
            Anno = Anno,
            Mese = Mese,
            IdEnti = [Ente]
        }).Execute(_connection, "pfd", _transaction))!.ToList();

    private Task<long> Acconto(decimal totale) =>
        _connection.QuerySingleAsync<long>("""
            INSERT INTO pfd.FattureTestata
                (FkProdotto, FkIdTipoDocumento, FkTipologiaFattura, FkIdEnte, DataFattura, IdentificativoFattura,
                 TotaleFattura, Divisa, MetodoPagamento, AnnoRiferimento, MeseRiferimento, CodiceContratto,
                 Progressivo, FatturaInviata)
            OUTPUT INSERTED.IdFattura
            VALUES ('prod-pn', 'TD01', 'ACCONTO', @ente, '2093-07-20', 'ACC-STORNO', @totale, 'EUR', 'B30',
                    @anno, @mese, @contratto, 2093, 0)
            """, new { ente = Ente, contratto = Contratto, anno = Anno, mese = Mese, totale }, _transaction);

    private Task Riga(long idFattura, int linea, string codiceMateriale, decimal imponibile) =>
        _connection.ExecuteAsync("""
            INSERT INTO pfd.FattureRighe
                (FkIdFattura, NumeroLinea, Testo, CodiceMateriale, Quantita, PrezzoUnitario, Imponibile, RigaBollo)
            VALUES (@idFattura, @linea, @codiceMateriale, @codiceMateriale, 1, @imponibile, @imponibile, 0)
            """, new { idFattura, linea, codiceMateriale, imponibile }, _transaction);
}
