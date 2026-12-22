using MediatR;
using Microsoft.Data.SqlClient;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Integration test su GestioneFattureReportQuery (MediatR -> persistence -> vista be.vwGestioneFattureReport)
/// contro il DB locale seeded. Verifica il MAPPING della vista sul DTO e i punti a rischio individuati:
///   - Dapper con "IN @TipologiaFattura" e lista null (report senza filtro: il caso usato da ReportFatture);
///   - float -> decimal? su TotaleFatturaImponibile;
///   - la colonna Stato (= gf.Azione, stringa) e il filtro IN (0,3) della vista;
///   - il caso reale "imponibili valorizzati ma IVA NULL".
///
/// I dati NON stanno nel seed condiviso: li semina questa fixture su un ENTE gia' presente
/// (44444444...) in un PERIODO dedicato (anno 2099), e li ripulisce in Set/TearDown. Motivo: la PK
/// composta di cfg.GestioneFatture rende una riga dimenticata un problema per gli altri test.
/// Richiede il container attivo (tests/: docker compose up -d --build).
/// </summary>
[Category("GestioneFatture")]
public class GestioneFattureReportQueryIntegrationTests
{
    // Ente presente nel seed (dati_fatturazione.sql) con Enti + Contratti: la vista fa INNER JOIN su
    // entrambi, quindi serve un ente reale, non un Guid casuale.
    private const string Ente = "44444444-4444-4444-4444-444444444444";
    private const string RagioneSocialeAttesa = "Ente Dati Fatturazione";
    private const int Anno = 2099; // periodo riservato a questi test

    private IMediator _handler;
    private string Conn => LocalTestDb.ConnectionString;

    [SetUp]
    public void Setup()
    {
        // Container locale spento -> test ignorati (warning), non falliti.
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        _handler = ServiceProvider.GetRequiredService<IMediator>(LocalTestDb.ConnectionString);
        Pulisci();
        SeminaScenari();
    }

    [TearDown]
    public void TearDown() => Pulisci();

    private static AuthenticationInfo AdminAuth() => new()
    {
        IdEnte = Guid.NewGuid().ToString(),
        Prodotto = "prod-pn",
        Ruolo = Ruolo.ADMIN,
        IdTipoContratto = 1
    };

    // Manda la query filtrando i risultati sull'ente/periodo di questa fixture (la vista non filtra per
    // ente: e' un report globale, quindi isoliamo lato client per asserire sui nostri dati).
    private async Task<List<GestioneFattureReportDto>> Report(string[]? tipologie = null)
    {
        var res = await _handler.Send(new GestioneFattureReportQuery(AdminAuth()) { TipologiaFattura = tipologie });
        return (res ?? []).Where(r => r.IdEnte == Ente && r.Anno == Anno).ToList();
    }

    private GestioneFattureReportDto? Riga(List<GestioneFattureReportDto> rows, string tipologia, int mese)
        => rows.FirstOrDefault(r => r.TipologiaFattura == tipologia && r.Mese == mese);

    // ---------------------------------------------------------------------------------------------
    // 1) Il caso che ReportFatture usa davvero: nessun filtro tipologia -> TipologiaFattura = null.
    //    Serve a smascherare l'espansione Dapper di "IN @TipologiaFattura" con parametro null.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_SenzaFiltroTipologia_NonEsplode_ERitornaLeRighe()
    {
        var rows = await Report(tipologie: null);
        Assert.That(rows, Is.Not.Empty,
            "Il report senza filtro deve ritornare le righe seminate (POSTICIPATA + ELIMINATA). "
          + "Se qui arriva un'eccezione Dapper, e' l'espansione di 'IN @TipologiaFattura' con lista null: "
          + "in Persistence passare 'TipologiaFattura = tipoFattura ?? Array.Empty<string>()'.");
    }

    // ---------------------------------------------------------------------------------------------
    // 2) MAPPING completo sul caso valorizzato (match Fattura + Rel), con IVA NULL come nei dati reali.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_CasoValorizzato_MappaTutteLeColonne()
    {
        var r = Riga(await Report(), "PRIMO SALDO", 2);
        Assert.That(r, Is.Not.Null, "La riga POSTICIPATA valorizzata deve comparire.");

        Assert.Multiple(() =>
        {
            Assert.That(r!.IdEnte, Is.EqualTo(Ente));
            Assert.That(r.RagioneSociale, Is.EqualTo(RagioneSocialeAttesa));
            Assert.That(r.TipologiaFattura, Is.EqualTo("PRIMO SALDO"));
            Assert.That(r.NumeroFattura, Is.EqualTo(2099000002L), "bigint: mappato su long?");
            Assert.That(r.TipoDocumento, Is.EqualTo("TD01"));
            Assert.That(r.Anno, Is.EqualTo(2099));
            Assert.That(r.Mese, Is.EqualTo(2));
            Assert.That(r.TotaleNotificheAnalogiche, Is.EqualTo(7));
            Assert.That(r.TotaleNotificheDigitali, Is.EqualTo(8));
            Assert.That(r.TotaleNotifiche, Is.EqualTo(15), "somma calcolata nella vista");
            Assert.That(r.TotaleImponibileAnalogico, Is.EqualTo(10.50m));
            Assert.That(r.TotaleImponibileDigitale, Is.EqualTo(20.25m));
            Assert.That(r.TotaleImponibile, Is.EqualTo(30.75m));
            // caso reale: imponibili valorizzati ma IVA a NULL (RelTestata.*Iva null)
            Assert.That(r.TotaleIvatoAnalogico, Is.Null);
            Assert.That(r.TotaleIvatoDigitale, Is.Null);
            Assert.That(r.TotaleIvato, Is.Null);
            Assert.That(r.Firmata, Is.EqualTo("Firmata"), "Caricata=1 -> 'Firmata'");
            // float -> decimal?: tolleranza perche' la sorgente e' float e puo' avere coda binaria
            Assert.That(r.TotaleFatturaImponibile, Is.EqualTo(1234.56m).Within(0.01m),
                "float SQL mappato su decimal?: se qui esplode, CAST(... AS decimal(18,2)) nel builder.");
            Assert.That(r.TipoContratto, Is.Not.Null.And.Not.Empty);
            Assert.That(r.Stato, Is.EqualTo("POSTICIPATA"), "colonna Stato = gf.Azione (stringa)");
        });
    }

    // ---------------------------------------------------------------------------------------------
    // 3) Caso senza fattura ancora generata: tutti i totali NULL (la forma piu' comune nei dati reali).
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_CasoSenzaFattura_TotaliNull_EFirmataNonCaricata()
    {
        var r = Riga(await Report(), "SECONDO SALDO", 1);
        Assert.That(r, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(r!.NumeroFattura, Is.Null);
            Assert.That(r.TipoDocumento, Is.Null);
            Assert.That(r.TotaleNotifiche, Is.Null);
            Assert.That(r.TotaleImponibile, Is.Null);
            Assert.That(r.TotaleFatturaImponibile, Is.Null);
            Assert.That(r.Firmata, Is.EqualTo("Non Caricata"), "nessun match Rel -> ELSE del CASE");
            Assert.That(r.Stato, Is.EqualTo("POSTICIPATA"));
        });
    }

    // ---------------------------------------------------------------------------------------------
    // 4) Colonna Stato + filtro IN (0,3): l'ELIMINATA compare, la CANCELLATA no.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_Eliminata_Compare_ECancellata_No()
    {
        var rows = await Report();
        Assert.That(Riga(rows, "ANTICIPO", 3)?.Stato, Is.EqualTo("ELIMINATA"),
            "Stato=3 -> Azione 'ELIMINATA', ammessa dal filtro IN (0,3).");
        Assert.That(Riga(rows, "ACCONTO", 4), Is.Null,
            "Stato=2 (CANCELLATA) e' escluso dalla vista.");
    }

    // ---------------------------------------------------------------------------------------------
    // 5) Filtro per tipologia: ritorna solo quella richiesta.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_ConFiltroTipologia_RitornaSoloQuella()
    {
        var rows = await Report(tipologie: ["PRIMO SALDO"]);
        Assert.That(rows, Is.Not.Empty);
        Assert.That(rows.Select(r => r.TipologiaFattura), Is.All.EqualTo("PRIMO SALDO"),
            "Con il filtro devono restare solo le righe PRIMO SALDO.");
    }

    // ---------------------------------------------------------------------------------------------
    // 6) Filtro multi-tipologia: nel CSV convivono PRIMO/SECONDO SALDO, ANTICIPO, SEM. SOSPESI.
    //    Il filtro con piu' valori deve tornare l'unione di quelle tipologie e nulla di piu'.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_ConFiltroMultiTipologia_RitornaSoloQuelle()
    {
        var rows = await Report(tipologie: ["PRIMO SALDO", "ANTICIPO"]);
        Assert.That(rows, Is.Not.Empty);
        Assert.That(rows.Select(r => r.TipologiaFattura).Distinct(),
            Is.EquivalentTo(new[] { "PRIMO SALDO", "ANTICIPO" }),
            "Con il filtro a due valori devono comparire solo PRIMO SALDO ed ANTICIPO (non SECONDO SALDO).");
    }

    // ---------------------------------------------------------------------------------------------
    // 7) NumeroFattura oltre Int32: nel CSV i progressivi sono a 10 cifre (es. 2607032716 > 2^31).
    //    Blinda la scelta long?: con int? qui ci sarebbe overflow.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_NumeroFatturaOltreInt32_MappaSenzaOverflow()
    {
        const long progressivoGrande = 2607032716L; // valore reale dal CSV di dev, > int.MaxValue
        InsertGestioneFatture("VAR. SEMESTRALE", 5, stato: 0, azione: "POSTICIPATA");
        InsertFattura("VAR. SEMESTRALE", 5, progressivo: progressivoGrande, totaleFattura: 99.90, tipoDoc: "TD01");

        var r = Riga(await Report(), "VAR. SEMESTRALE", 5);
        Assert.That(r, Is.Not.Null);
        Assert.That(r!.NumeroFattura, Is.EqualTo(progressivoGrande),
            "Progressivo a 10 cifre: mappato integro su long? (int? andrebbe in overflow).");
    }

    // ---------------------------------------------------------------------------------------------
    // 8) Solo Stato 0 e 3 per il nostro periodo: A(0) + B(0) + C(3) = 3; la CANCELLATA(2) esclusa.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_SoloRigheStato0e3_PerIlNostroPeriodo()
    {
        var rows = await Report();
        Assert.That(rows, Has.Count.EqualTo(3),
            "Il filtro IN (0,3) della vista deve escludere la sola CANCELLATA seminata (Stato=2).");
        Assert.That(rows.Select(r => r.Stato), Is.All.AnyOf("POSTICIPATA", "ELIMINATA"));
    }

    // ---------------------------------------------------------------------------------------------
    // 9) CARATTERIZZAZIONE del DISTINCT: se per lo stesso periodo esistono DUE fatture in
    //    FattureTestata (progressivi diversi), la vista fa fan-out sul LEFT JOIN. Il DISTINCT non
    //    ricompatta righe che differiscono per NumeroFattura -> il report le mostra entrambe.
    //    Il test fissa il comportamento attuale: se un giorno cambia (dedup su periodo), va aggiornato.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_DuePerLoStessoPeriodo_LaVistaLeMostraEntrambe()
    {
        // oltre alla fattura del caso B (PRIMO SALDO/2, progressivo 2099000002) ne aggiungo una seconda
        InsertFattura("PRIMO SALDO", 2, progressivo: 2099000099L, totaleFattura: 500.00, tipoDoc: "TD01");

        var righe = (await Report()).Where(r => r.TipologiaFattura == "PRIMO SALDO" && r.Mese == 2).ToList();
        Assert.That(righe, Has.Count.EqualTo(2),
            "Due fatture sullo stesso periodo -> due righe nel report (il DISTINCT non dedup su periodo). "
          + "Comportamento attuale caratterizzato: se il requisito e' 'una riga per periodo', e' un difetto "
          + "della vista da segnalare, non del DTO.");
        Assert.That(righe.Select(r => r.NumeroFattura), Is.EquivalentTo(new long?[] { 2099000002L, 2099000099L }));
    }

    // ---------------------------------------------------------------------------------------------
    // 10) EDGE: filtro con tipologia inesistente -> 0 righe (nessun errore).
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_FiltroTipologiaInesistente_RitornaZero()
    {
        var rows = await Report(tipologie: ["NON ESISTE"]);
        Assert.That(rows, Is.Empty, "Una tipologia inesistente non deve dare match, senza errori.");
    }

    // ---------------------------------------------------------------------------------------------
    // 11) EDGE: array vuoto [] (non null) -> FilterByTipologia=0 -> deve tornare TUTTE, non zero.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_FiltroArrayVuoto_RitornaTutte()
    {
        var rows = await Report(tipologie: Array.Empty<string>());
        Assert.That(rows, Is.Not.Empty,
            "Array vuoto: .Any()==false -> FilterByTipologia=0 -> nessun filtro, tutte le righe. "
          + "Se qui torna 0, il ramo 'IN @TipologiaFattura' viene valutato per errore su lista vuota.");
    }

    // ---------------------------------------------------------------------------------------------
    // 12) EDGE: Firmata='Non Caricata' anche CON match Rel, quando Caricata=0 (non solo senza match).
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_ConRelMaCaricataZero_Firmata_NonCaricata()
    {
        InsertGestioneFatture("VAR. SEMESTRALE", 6, stato: 0, azione: "POSTICIPATA");
        InsertFattura("VAR. SEMESTRALE", 6, progressivo: 2099000006L, totaleFattura: 50.00, tipoDoc: "TD01");
        InsertRel("VAR. SEMESTRALE", 6, notAnalog: 1, notDigit: 1, impAnalog: 1m, impDigit: 1m, caricata: 0);

        var r = Riga(await Report(), "VAR. SEMESTRALE", 6);
        Assert.That(r, Is.Not.Null);
        Assert.That(r!.Firmata, Is.EqualTo("Non Caricata"),
            "Caricata=0 con match Rel -> 'Non Caricata' (il CASE guarda il valore, non l'esistenza del join).");
        Assert.That(r.TotaleImponibile, Is.EqualTo(2m), "il match Rel c'e': gli imponibili sono valorizzati");
    }

    // ---------------------------------------------------------------------------------------------
    // 13) ADVERSARIAL: SQL injection nel filtro tipologia -> valore, non SQL. Tabella intatta.
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_SqlInjectionInTipologia_TrattataComeValore_TabellaIntatta()
    {
        var evil = "PRIMO SALDO'; DROP TABLE cfg.GestioneFatture; --";
        var rows = await Report(tipologie: [evil]);

        Assert.That(rows, Is.Empty, "La stringa malevola non matcha nessuna tipologia: 0 righe, nessuna injection.");
        Assert.That(TabellaEsiste("GestioneFatture"), Is.True, "cfg.GestioneFatture deve essere intatta.");
    }

    // ---------------------------------------------------------------------------------------------
    // 14) ADVERSARIAL: array con NULL dentro -> Dapper lo espande, non deve crashare (al piu' no-match).
    // ---------------------------------------------------------------------------------------------
    [Test]
    public async Task Report_FiltroConNullNellArray_NonCrasha()
    {
        var rows = await Report(tipologie: ["PRIMO SALDO", null!]);
        // 'PRIMO SALDO' deve comunque matchare; il null semplicemente non matcha.
        Assert.That(rows.Select(r => r.TipologiaFattura), Is.All.EqualTo("PRIMO SALDO"));
    }

    private bool TabellaEsiste(string nome)
    {
        using var conn = new SqlConnection(Conn); conn.Open();
        using var cmd = new SqlCommand("SELECT COUNT(*) FROM sys.tables WHERE name=@n", conn);
        cmd.Parameters.AddWithValue("@n", nome);
        return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
    }

    // ---------------------------------------------------------------------------------------------
    /// <summary>
    /// Runbook **T18**: *"lo sheet Non Fatturate deve essere presente in tutte le tipologie di report di
    /// saldo disponibili: PRIMO/SECONDO SALDO, Var. Semestrale e Sem. Sospesi"*.
    ///
    /// Cosa verifica davvero, e cosa no. Lo sheet viene aggiunto da `ReportFattureRel` **quando ci sono
    /// dati** — che non ci siano righe per una tipologia non e' un difetto, e' un report senza staging.
    /// Quindi la domanda utile e': *per ciascuna delle quattro tipologie di saldo, la query che alimenta
    /// lo sheet restituisce le proprie righe?* Se per una sola tipologia tornasse vuota a parita' di
    /// dati, quella e' la regressione che T18 intercetta.
    ///
    /// Il **filtro per tipologia e' corretto**, non un difetto (confermato dal prodotto il 04/09/2026):
    /// lo sheet contiene le sole non fatturate della tipologia di quel report, per restare coerente con
    /// gli sheet delle fatturate. Qui si verifica appunto che ciascuna tipologia veda le proprie.
    /// </summary>
    [Test]
    public async Task Report_OgniTipologiaDiSaldo_VedeLeProprieRighe()
    {
        string[] saldi = ["PRIMO SALDO", "SECONDO SALDO", "VAR. SEMESTRALE", "SEM. SOSPESI"];

        // Mesi 7-10: liberi rispetto a SeminaScenari (che usa 1-4) e ripuliti dal TearDown insieme al
        // resto del periodo 2099 riservato a questa fixture.
        var mese = 7;
        var attesi = new List<(string Tipologia, int Mese)>();
        foreach (var tipologia in saldi)
        {
            InsertGestioneFatture(tipologia, mese, stato: 0, azione: "POSTICIPATA");
            attesi.Add((tipologia, mese));
            mese++;
        }

        // Si raccolgono PRIMA tutti gli esiti e si asserisce dopo: dentro Assert.Multiple non vanno
        // messe lambda async, altrimenti le eccezioni sfuggono al blocco.
        var esiti = new List<(string Tipologia, bool Presente, string[] TipologieTornate)>();
        foreach (var (tipologia, meseAtteso) in attesi)
        {
            var righe = await Report([tipologia]);
            esiti.Add((tipologia,
                       righe.Any(r => r.TipologiaFattura == tipologia && r.Mese == meseAtteso),
                       righe.Select(r => r.TipologiaFattura ?? "(null)").Distinct().ToArray()));
        }

        Assert.Multiple(() =>
        {
            foreach (var (tipologia, presente, _) in esiti)
                Assert.That(presente, Is.True,
                    $"T18: per la tipologia '{tipologia}' lo sheet Non Fatturate resterebbe vuoto.");

            // Contro-prova del filtro: chiedendo UNA tipologia non devono arrivare le altre. Si asserisce
            // sull'INSIEME delle tipologie tornate e non su un conteggio: la fixture semina gia' righe
            // proprie per PRIMO/SECONDO SALDO, quindi un numero esatto sarebbe fragile e falso-rosso.
            foreach (var (tipologia, _, tornate) in esiti)
                Assert.That(tornate, Is.EqualTo(new[] { tipologia }),
                    $"Filtrando per '{tipologia}' sono tornate anche altre tipologie: filtro inerte.");
        });
    }

    // ---------------------------------------------------------------------------------------------
    // Colonna NoteJson: la vista la espone come CAST(gf.[Note] AS nvarchar(max)) (aggiunta l'08/09/2026;
    // il CAST e' obbligatorio, il tipo nativo 'json' non e' comparabile e nel SELECT DISTINCT della
    // vista darebbe errore 421). Qui si prova cio' che un unit test non puo': che il CAST arrivi a
    // Dapper come stringa, che la nota sia quella della riga giusta, e che la colonna in piu' dentro
    // il DISTINCT non faccia sparire ne' duplicare righe.
    // ---------------------------------------------------------------------------------------------

    [Test]
    public async Task Report_NoteJson_ArrivaIlJsonGrezzoDellaRigaCorrelata()
    {
        // mese 5: array di due note, come lo scrive la SP con JSON_MODIFY 'append'.
        const string due = @"[{""Data"":""2099-05-01T10:00:00"",""Testo"":""nota uno"",""Azione"":""POSTICIPA""},"
                         + @"{""Data"":""2099-05-02T11:30:00"",""Testo"":""nota due"",""Azione"":""RIPRISTINA""}]";
        InsertGestioneFatture("VAR. SEMESTRALE", 5, stato: 0, azione: "POSTICIPATA", note: due);

        var r = Riga(await Report(), "VAR. SEMESTRALE", 5);

        Assert.That(r, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(r!.NoteJson, Is.Not.Null.And.Not.Empty,
                "Se qui arriva null, la vista seedata non espone ancora [NoteJson] (rigenera il container) "
              + "oppure il CAST del tipo 'json' non e' mappato su string.");
            Assert.That(r.NoteJson, Does.Contain("nota uno").And.Contain("nota due"));
        });
    }

    [Test]
    public async Task Report_NoteJson_ArrayVuoto_NonSiPerdeLaRiga()
    {
        // '[]' e' il DEFAULT della colonna: e' la forma piu' frequente. La riga deve comunque esserci
        // (e' la regressione gia' vista su vwGestioneFattureDownload, dove un CROSS APPLY su array
        // vuoto faceva sparire la fattura dal download).
        InsertGestioneFatture("SEM. SOSPESI", 6, stato: 0, azione: "POSTICIPATA", note: "[]");

        var r = Riga(await Report(), "SEM. SOSPESI", 6);

        Assert.That(r, Is.Not.Null, "Con Note = '[]' la riga NON deve sparire dal report.");
        Assert.That(r!.NoteJson, Is.EqualTo("[]"));
    }

    [Test]
    public async Task Report_NoteJson_NonDuplicaNeAggiungeRighe()
    {
        // NoteJson entra nel DISTINCT della vista: due righe che prima collassavano non devono
        // separarsi per colpa delle note (e nessuna deve sparire).
        var righe = await Report();
        var chiavi = righe.Select(r => (r.TipologiaFattura, r.Mese, r.Stato)).ToList();

        Assert.That(chiavi, Is.Unique,
            "Una riga di staging deve produrre una sola riga di report: se qui compaiono doppioni, "
          + "e' NoteJson dentro il DISTINCT della vista.");
    }

    // =============================================================================================
    // STORNI (vista v1.1, 21/12/2026): quattro colonne sommate dalla vista per codice materiale, dalla
    // fattura attiva (pfd.FattureRighe) o, se quella non ha righe di storno, dall'eliminata
    // (pfd.FattureRighe_Eliminate). Dal 22/12/2026 la vista porta il segno in negativo: -ABS sulla SOMMA.
    // Mesi 7-12 dell'anno riservato: non usati dagli altri test della fixture.
    // =============================================================================================

    [Test]
    public async Task Storni_FatturaAttiva_SommaPerCodiceMateriale_SempreInNegativo()
    {
        InsertGestioneFatture("PRIMO SALDO", 7, stato: 0, azione: "POSTICIPATA");
        InsertFattura("PRIMO SALDO", 7, progressivo: 2099000007L, totaleFattura: 700.00, tipoDoc: "TD01");
        var id = IdFattura(2099000007L);
        InsertRiga(RigheAttive, id, 1, "STORNO 50% ANT.NA", 100.00);
        InsertRiga(RigheAttive, id, 2, "STORNO ANTICIPO NA", 10.00);
        InsertRiga(RigheAttive, id, 3, "ACC STORN 50% ANT.NA", 1.00);
        InsertRiga(RigheAttive, id, 4, "STORNO 50% ANT.ND", -50.00); // gia' negativo: resta negativo
        InsertRiga(RigheAttive, id, 5, "STORNO 50% ACC.NA", 30.00);
        InsertRiga(RigheAttive, id, 6, "STORNO ACCONTO NA", 3.00);
        InsertRiga(RigheAttive, id, 7, "STORNO ACCONTO ND", 20.00);
        InsertRiga(RigheAttive, id, 8, "MAT-A", 999.00);             // non storno: fuori da ogni colonna

        var r = Riga(await Report(), "PRIMO SALDO", 7);
        Assert.That(r, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(r!.StornoAnticipoAnalogico, Is.EqualTo(-111.00m).Within(0.001m), "tre codici dell'anticipo analogico");
            Assert.That(r.StornoAnticipoDigitale, Is.EqualTo(-50.00m).Within(0.001m), "negativo in tabella, negativo in uscita");
            Assert.That(r.StornoAccontoAnalogico, Is.EqualTo(-33.00m).Within(0.001m));
            Assert.That(r.StornoAccontoDigitale, Is.EqualTo(-20.00m).Within(0.001m));
            Assert.That(r.TotaleFatturaImponibile, Is.EqualTo(700.00m).Within(0.01m), "le altre colonne non si spostano");
        });
    }

    [Test]
    public async Task Storni_FatturaSenzaRigheDiStorno_QuattroNull()
    {
        InsertGestioneFatture("SECONDO SALDO", 8, stato: 0, azione: "POSTICIPATA");
        InsertFattura("SECONDO SALDO", 8, progressivo: 2099000008L, totaleFattura: 80.00, tipoDoc: "TD01");
        InsertRiga(RigheAttive, IdFattura(2099000008L), 1, "MAT-A", 80.00);

        var r = Riga(await Report(), "SECONDO SALDO", 8);
        Assert.That(r, Is.Not.Null);
        Assert.That(new[] { r!.StornoAnticipoAnalogico, r.StornoAnticipoDigitale, r.StornoAccontoAnalogico, r.StornoAccontoDigitale },
            Is.All.Null, "Nessuna riga %STORN%: la CTE non ha la fattura, le colonne restano NULL (cella vuota).");
    }

    // CARATTERIZZAZIONE: l'elenco dei codici e' esatto. Un codice di storno fuori elenco ('STORNO ANT. NA',
    // presente nei dati, o le varianti ' sospeso') fa entrare la fattura nella CTE ma in nessuna colonna:
    // esce 0, non NULL, e lo storno NON compare nel foglio. Se DATA allarga l'elenco, aggiornare qui.
    [Test]
    public async Task Storni_CodiceFuoriElenco_ZeroInTutteLeColonne()
    {
        InsertGestioneFatture("VAR. SEMESTRALE", 9, stato: 0, azione: "POSTICIPATA");
        InsertFattura("VAR. SEMESTRALE", 9, progressivo: 2099000009L, totaleFattura: 90.00, tipoDoc: "TD01");
        var id = IdFattura(2099000009L);
        InsertRiga(RigheAttive, id, 1, "STORNO ANT. NA", -300.00);
        InsertRiga(RigheAttive, id, 2, "STORNO ANTICIPO NA sospeso", -40.00);

        var r = Riga(await Report(), "VAR. SEMESTRALE", 9);
        Assert.That(r, Is.Not.Null);
        Assert.That(new[] { r!.StornoAnticipoAnalogico, r.StornoAnticipoDigitale, r.StornoAccontoAnalogico, r.StornoAccontoDigitale },
            Is.All.EqualTo(0m));
    }

    [Test]
    public async Task Storni_Eliminata_LettiDalleRigheEliminate()
    {
        InsertGestioneFatture("ACCONTO", 10, stato: 3, azione: "ELIMINATA");
        InsertFatturaEliminata(IdEliminata1, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "ACC STORN 50% ANT.NA", 60.00);
        InsertRiga(RigheEliminate, IdEliminata1, 2, "ACC STORN 50% ANT.ND", 40.00);

        var righe = (await Report()).Where(x => x.TipologiaFattura == "ACCONTO" && x.Mese == 10).ToList();
        Assert.That(righe, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(righe[0].StornoAnticipoAnalogico, Is.EqualTo(-60.00m).Within(0.001m));
            Assert.That(righe[0].StornoAnticipoDigitale, Is.EqualTo(-40.00m).Within(0.001m));
            Assert.That(righe[0].StornoAccontoAnalogico, Is.EqualTo(0m));
            Assert.That(righe[0].StornoAccontoDigitale, Is.EqualTo(0m));
            // Limite noto della vista: numero e totale si leggono solo da pfd.FattureTestata.
            Assert.That(righe[0].NumeroFattura, Is.Null);
            Assert.That(righe[0].TotaleFatturaImponibile, Is.Null);
        });
    }

    [Test]
    public async Task Storni_AttivaEdEliminataSulloStessoPeriodo_VinceLAttiva_UnaSolaRiga()
    {
        InsertGestioneFatture("PRIMO SALDO", 11, stato: 0, azione: "POSTICIPATA");
        InsertFattura("PRIMO SALDO", 11, progressivo: 2099000011L, totaleFattura: 110.00, tipoDoc: "TD01");
        InsertRiga(RigheAttive, IdFattura(2099000011L), 1, "STORNO ANTICIPO NA", 11.00);
        InsertFatturaEliminata(IdEliminata1, "PRIMO SALDO", 11);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "STORNO ANTICIPO NA", 999.00);

        var righe = (await Report()).Where(x => x.TipologiaFattura == "PRIMO SALDO" && x.Mese == 11).ToList();
        Assert.That(righe, Has.Count.EqualTo(1));
        Assert.That(righe[0].StornoAnticipoAnalogico, Is.EqualTo(-11.00m).Within(0.001m));
    }

    // ADVERSARIAL / CARATTERIZZAZIONE: "vince l'attiva" e' deciso sulla presenza di righe di storno
    // (st.FkIdFattura), non sull'esistenza della fattura (ft.IdFattura). Una fattura attiva SENZA storni,
    // con una vecchia eliminata sullo stesso periodo CON storni, mostra numero e totale dell'attiva e gli
    // storni dell'eliminata: la riga mescola due documenti. Segnalato a DATA; se la vista cambia, aggiornare.
    [Test]
    public async Task Storni_AttivaSenzaStorni_EliminataConStorni_LaRigaMescolaIDueDocumenti()
    {
        InsertGestioneFatture("SECONDO SALDO", 12, stato: 0, azione: "POSTICIPATA");
        InsertFattura("SECONDO SALDO", 12, progressivo: 2099000012L, totaleFattura: 120.00, tipoDoc: "TD01");
        InsertRiga(RigheAttive, IdFattura(2099000012L), 1, "MAT-A", 120.00);
        InsertFatturaEliminata(IdEliminata1, "SECONDO SALDO", 12);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "STORNO ACCONTO ND", 77.00);

        var r = (await Report()).Single(x => x.TipologiaFattura == "SECONDO SALDO" && x.Mese == 12);
        Assert.Multiple(() =>
        {
            Assert.That(r.NumeroFattura, Is.EqualTo(2099000012L), "numero dell'attiva");
            Assert.That(r.StornoAccontoDigitale, Is.EqualTo(-77.00m).Within(0.001m), "storno dell'eliminata");
        });
    }

    // ADVERSARIAL / CARATTERIZZAZIONE: due eliminate sullo stesso periodo (elimina, ripristina, rielimina)
    // con storni diversi. Prima della v1.1 il DISTINCT le ricompattava (nessuna colonna veniva da fte);
    // ora le colonne di storno le distinguono e lo sheet ha DUE righe per la stessa riga di staging.
    [Test]
    public async Task Storni_DueEliminateConStorniDiversi_IlDistinctNonLeRicompatta()
    {
        InsertGestioneFatture("ACCONTO", 10, stato: 3, azione: "ELIMINATA");
        InsertFatturaEliminata(IdEliminata1, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "ACC STORN 50% ANT.NA", 60.00);
        InsertFatturaEliminata(IdEliminata2, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata2, 1, "ACC STORN 50% ANT.NA", 65.00);

        var righe = (await Report()).Where(x => x.TipologiaFattura == "ACCONTO" && x.Mese == 10).ToList();
        Assert.That(righe.Select(x => x.StornoAnticipoAnalogico), Is.EquivalentTo(new decimal?[] { -60.00m, -65.00m }));
    }

    // Stesse due eliminate ma con storni UGUALI: il DISTINCT le ricompatta ancora, una sola riga.
    [Test]
    public async Task Storni_DueEliminateConStorniUguali_UnaSolaRiga()
    {
        InsertGestioneFatture("ACCONTO", 10, stato: 3, azione: "ELIMINATA");
        InsertFatturaEliminata(IdEliminata1, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "ACC STORN 50% ANT.NA", 60.00);
        InsertFatturaEliminata(IdEliminata2, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata2, 1, "ACC STORN 50% ANT.NA", 60.00);

        var righe = (await Report()).Where(x => x.TipologiaFattura == "ACCONTO" && x.Mese == 10).ToList();
        Assert.That(righe, Has.Count.EqualTo(1));
    }

    // ADVERSARIAL: il valore assoluto e' sulla SOMMA, non sulla singola riga. Righe di segno opposto sullo
    // stesso gruppo di codici si compensano prima: +100 e -30 danno -70, non -130.
    [Test]
    public async Task Storni_RigheDiSegnoOpposto_SiCompensanoPrimaDelValoreAssoluto()
    {
        InsertGestioneFatture("PRIMO SALDO", 7, stato: 0, azione: "POSTICIPATA");
        InsertFattura("PRIMO SALDO", 7, progressivo: 2099000007L, totaleFattura: 700.00, tipoDoc: "TD01");
        var id = IdFattura(2099000007L);
        InsertRiga(RigheAttive, id, 1, "STORNO 50% ANT.NA", 100.00);
        InsertRiga(RigheAttive, id, 2, "STORNO ANTICIPO NA", -30.00);

        var r = Riga(await Report(), "PRIMO SALDO", 7);
        Assert.That(r, Is.Not.Null);
        Assert.That(r!.StornoAnticipoAnalogico, Is.EqualTo(-70.00m).Within(0.001m));
    }

    // ADVERSARIAL: due eliminate con storni di segno opposto (+60 e -60). Con -ABS diventano uguali e il
    // DISTINCT le ricompatta in una riga; prima del 22/12/2026 erano due.
    [Test]
    public async Task Storni_DueEliminateConStorniDiSegnoOpposto_UnaSolaRiga()
    {
        InsertGestioneFatture("ACCONTO", 10, stato: 3, azione: "ELIMINATA");
        InsertFatturaEliminata(IdEliminata1, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata1, 1, "ACC STORN 50% ANT.NA", 60.00);
        InsertFatturaEliminata(IdEliminata2, "ACCONTO", 10);
        InsertRiga(RigheEliminate, IdEliminata2, 1, "ACC STORN 50% ANT.NA", -60.00);

        var righe = (await Report()).Where(x => x.TipologiaFattura == "ACCONTO" && x.Mese == 10).ToList();
        Assert.That(righe, Has.Count.EqualTo(1));
        Assert.That(righe[0].StornoAnticipoAnalogico, Is.EqualTo(-60.00m).Within(0.001m));
    }

    // Le righe di storno di ALTRE fatture non entrano: l'aggancio e' per IdFattura, non per periodo.
    [Test]
    public async Task Storni_RigheDiUnAltraFattura_NonEntrano()
    {
        InsertGestioneFatture("PRIMO SALDO", 7, stato: 0, azione: "POSTICIPATA");
        InsertFattura("PRIMO SALDO", 7, progressivo: 2099000007L, totaleFattura: 700.00, tipoDoc: "TD01");
        InsertFattura("SECONDO SALDO", 7, progressivo: 2099000077L, totaleFattura: 70.00, tipoDoc: "TD01"); // non in staging
        InsertRiga(RigheAttive, IdFattura(2099000077L), 1, "STORNO ANTICIPO NA", 500.00);

        var r = Riga(await Report(), "PRIMO SALDO", 7);
        Assert.That(r, Is.Not.Null);
        Assert.That(r!.StornoAnticipoAnalogico, Is.Null);
    }

    // ---------------------------------------------------------------------------------------------
    // seed / cleanup
    // ---------------------------------------------------------------------------------------------
    private const string RigheAttive = "pfd.FattureRighe";
    private const string RigheEliminate = "pfd.FattureRighe_Eliminate";
    // pfd.FattureTestata_Eliminate non ha IDENTITY: id espliciti, riservati a questa fixture.
    private const long IdEliminata1 = 2099900001L;
    private const long IdEliminata2 = 2099900002L;

    private long IdFattura(long progressivo)
    {
        using var conn = new SqlConnection(Conn); conn.Open();
        using var cmd = new SqlCommand("SELECT IdFattura FROM pfd.FattureTestata WHERE FkIdEnte=@e AND AnnoRiferimento=@a AND Progressivo=@p", conn);
        cmd.Parameters.AddWithValue("@e", Ente); cmd.Parameters.AddWithValue("@a", Anno); cmd.Parameters.AddWithValue("@p", progressivo);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? throw new InvalidOperationException($"Fattura {progressivo} non seminata."));
    }

    // 'tabella' e' una delle due costanti qui sopra, mai un input.
    private void InsertRiga(string tabella, long idFattura, int linea, string codiceMateriale, double imponibile) => ExecStrict($@"
        INSERT INTO {tabella}
            (FkIdFattura, NumeroLinea, Testo, CodiceMateriale, Quantita, PrezzoUnitario, Imponibile, RigaBollo, PeriodoRiferimento)
        VALUES (@id, @l, 'itest-storni', @c, 1, @i, @i, 0, '01/2099')",
        ("@id", idFattura), ("@l", linea), ("@c", codiceMateriale), ("@i", imponibile));

    private void InsertFatturaEliminata(long idFattura, string tipologia, int mese) => ExecStrict(@"
        INSERT INTO pfd.FattureTestata_Eliminate
            (IdFattura, FkProdotto, FkIdTipoDocumento, FkTipologiaFattura, FkIdEnte, DataFattura, IdentificativoFattura,
             TotaleFattura, Divisa, MetodoPagamento, AnnoRiferimento, MeseRiferimento, Progressivo, FatturaInviata)
        VALUES (@id, 'prod-pn', 'TD01', @t, @e, '2099-01-01', CONCAT('IT-', @id), 1, 'EUR', 'MP5', @a, @m, @id, 0)",
        ("@id", idFattura), ("@t", tipologia), ("@e", Ente), ("@a", Anno), ("@m", mese));

    // Come Exec ma senza inghiottire l'errore: una semina di storni fallita deve far fallire il test,
    // non farlo passare per caso su colonne NULL.
    private void ExecStrict(string sql, params (string, object)[] ps)
    {
        using var conn = new SqlConnection(Conn); conn.Open();
        using var cmd = new SqlCommand(sql, conn);
        foreach (var p in ps) cmd.Parameters.AddWithValue(p.Item1, p.Item2);
        cmd.ExecuteNonQuery();
    }

    private void SeminaScenari()
    {
        // A: POSTICIPATA senza fattura -> tutti NULL, Firmata 'Non Caricata'
        InsertGestioneFatture("SECONDO SALDO", 1, stato: 0, azione: "POSTICIPATA");

        // B: POSTICIPATA con FattureTestata + RelTestata (imponibili valorizzati, IVA NULL, Caricata=1)
        InsertGestioneFatture("PRIMO SALDO", 2, stato: 0, azione: "POSTICIPATA");
        InsertFattura("PRIMO SALDO", 2, progressivo: 2099000002L, totaleFattura: 1234.56, tipoDoc: "TD01");
        InsertRel("PRIMO SALDO", 2, notAnalog: 7, notDigit: 8, impAnalog: 10.50m, impDigit: 20.25m, caricata: 1);

        // C: ELIMINATA (Stato=3) -> deve comparire
        InsertGestioneFatture("ANTICIPO", 3, stato: 3, azione: "ELIMINATA");

        // negativo: CANCELLATA (Stato=2) -> NON deve comparire
        InsertGestioneFatture("ACCONTO", 4, stato: 2, azione: "CANCELLATA");
    }

    private const string NoteDefault = @"{""Data"":""2099-01-01T00:00:00"",""Testo"":""seed-report""}";

    private void InsertGestioneFatture(string tipologia, int mese, int stato, string azione, string? note = null) => Exec(@"
        INSERT INTO cfg.GestioneFatture
            (FkIdEnte, FkTipologiaFattura, Anno, Mese, DataInserimento, IdUtenteInserimento, Stato, Azione, Note)
        VALUES (@e, @t, @a, @m, GETDATE(), 'itest-report', @s, @az, @note)",
        ("@e", Ente), ("@t", tipologia), ("@a", Anno), ("@m", mese), ("@s", stato), ("@az", azione),
        ("@note", note ?? NoteDefault));

    private void InsertFattura(string tipologia, int mese, long progressivo, double totaleFattura, string tipoDoc) => Exec(@"
        INSERT INTO pfd.FattureTestata
            (FkProdotto, FkIdTipoDocumento, FkTipologiaFattura, FkIdEnte, DataFattura, IdentificativoFattura,
             TotaleFattura, Divisa, MetodoPagamento, AnnoRiferimento, MeseRiferimento, Progressivo, FatturaInviata)
        VALUES ('prod-pn', @td, @t, @e, '2099-01-01', CONCAT('IT-', @p), @tot, 'EUR', 'MP5', @a, @m, @p, 0)",
        ("@td", tipoDoc), ("@t", tipologia), ("@e", Ente), ("@tot", totaleFattura),
        ("@a", Anno), ("@m", mese), ("@p", progressivo));

    private void InsertRel(string tipologia, int mese, int notAnalog, int notDigit, decimal impAnalog, decimal impDigit, byte caricata) => Exec(@"
        INSERT INTO pfd.RelTestata
            (internal_organization_id, contract_id, TipologiaFattura, [year], [month],
             TotaleNotificheAnalogiche, TotaleNotificheDigitali, TotaleAnalogico, TotaleDigitale,
             Iva, TotaleAnalogicoIva, TotaleDigitaleIva, Caricata, RelFatturata)
        VALUES (@e, CONCAT('ctr-', @a, '-', @m), @t, @a, @m,
                @na, @nd, @ia, @id, 22, NULL, NULL, @c, 0)",
        ("@e", Ente), ("@t", tipologia), ("@a", Anno), ("@m", mese),
        ("@na", notAnalog), ("@nd", notDigit), ("@ia", impAnalog), ("@id", impDigit), ("@c", (int)caricata));

    private void Pulisci()
    {
        Exec("DELETE FROM cfg.GestioneFatture WHERE FkIdEnte=@e AND Anno=@a", ("@e", Ente), ("@a", Anno));
        // Righe prima delle testate: quelle attive si trovano solo passando dalla testata.
        Exec("DELETE FROM pfd.FattureRighe WHERE FkIdFattura IN (SELECT IdFattura FROM pfd.FattureTestata WHERE FkIdEnte=@e AND AnnoRiferimento=@a)", ("@e", Ente), ("@a", Anno));
        Exec("DELETE FROM pfd.FattureRighe_Eliminate WHERE FkIdFattura IN (@i1, @i2)", ("@i1", IdEliminata1), ("@i2", IdEliminata2));
        Exec("DELETE FROM pfd.FattureTestata_Eliminate WHERE FkIdEnte=@e AND AnnoRiferimento=@a", ("@e", Ente), ("@a", Anno));
        Exec("DELETE FROM pfd.FattureTestata WHERE FkIdEnte=@e AND AnnoRiferimento=@a", ("@e", Ente), ("@a", Anno));
        Exec("DELETE FROM pfd.RelTestata WHERE internal_organization_id=@e AND [year]=@a", ("@e", Ente), ("@a", Anno));
    }

    private void Exec(string sql, params (string, object)[] ps)
    {
        try
        {
            using var conn = new SqlConnection(Conn); conn.Open();
            using var cmd = new SqlCommand(sql, conn);
            foreach (var p in ps) cmd.Parameters.AddWithValue(p.Item1, p.Item2);
            cmd.ExecuteNonQuery();
        }
        catch (SqlException) { /* best-effort: setup/cleanup non deve mascherare il fallimento del test */ }
    }
}
