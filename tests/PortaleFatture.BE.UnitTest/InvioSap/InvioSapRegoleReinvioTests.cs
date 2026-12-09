using System.Text.Json;
using PortaleFatture.BE.Api.Modules.SEND.Fatture.Extensions;
using PortaleFatture.BE.Api.Modules.SEND.Fatture.Payload.Request;
using PortaleFatture.BE.Core.Entities.SEND.Fatture.InvioSap;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Commands.Persistence;

namespace PortaleFatture.BE.UnitTest.InvioSap;

/// <summary>
/// Regole pure del re-invio (<c>PUT api/fatture/invio-sap/reinvia</c>): un solo rigo per chiamata, e su ogni fattura
/// <c>idFattura</c>, <c>nota</c> e <c>numeroDocumentoStorno</c> obbligatori. Piu' il contratto in ingresso (binding,
/// mapping) e il JSON che la scrittura passa a <c>OPENJSON</c>.
/// </summary>
[Category("InvioSap")]
public class InvioSapRegoleReinvioTests
{
    private const string Tipologia = "PRIMO SALDO";
    private const int Anno = 2093;
    private const int Mese = 1;
    private const string Utente = "admin@test";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private const string DataFattura = "2093-02-15";

    private static InvioSapFatturaDaReinviare Fattura(long? id, string? nota = "Re-invio", string? storno = "NC-1") =>
        new() { IdFattura = id, Nota = nota, NumeroDocumentoStorno = storno };

    private static InvioSapRichiestaReinvio Richiesta(params InvioSapFatturaDaReinviare?[] fatture) => ConData(DataFattura, fatture);

    private static InvioSapRichiestaReinvio ConData(string? dataFattura, params InvioSapFatturaDaReinviare?[] fatture) => new()
    {
        Anno = Anno, Mese = Mese, TipologiaFattura = Tipologia, DataFattura = dataFattura, Fatture = fatture
    };

    private static IReadOnlyList<string> Valida(InvioSapRichiestaReinvio r, string? utente = Utente) =>
        InvioSapRegoleReinvio.ValidaFormale(r, utente);

    // =============================================================================================
    // Validazione formale
    // =============================================================================================

    [Test]
    public void RichiestaCompleta_ShouldNonAvereErrori()
    {
        var errori = Valida(Richiesta(Fattura(9502, "Nota A", "NC-A"), Fattura(9503, "Nota B", "NC-B")));
        Assert.That(errori, Is.Empty);
    }

    [Test]
    public void RigoMancante_ShouldDareUnErrorePerCampo()
    {
        var errori = Valida(new InvioSapRichiestaReinvio { DataFattura = DataFattura, Fatture = [Fattura(1)] });
        Assert.That(errori, Is.EquivalentTo(new[] { InvioSapRegole.ErroreAnno, InvioSapRegole.ErroreMese, InvioSapRegole.ErroreTipologia }));
    }

    [TestCase(1999)]
    [TestCase(10000)]
    public void AnnoFuoriIntervallo_ShouldEssereErrore(int anno)
    {
        var r = new InvioSapRichiestaReinvio { DataFattura = DataFattura, Anno = anno, Mese = Mese, TipologiaFattura = Tipologia, Fatture = [Fattura(1)] };
        Assert.That(Valida(r), Does.Contain(InvioSapRegole.ErroreAnno));
    }

    [TestCase(0)]
    [TestCase(13)]
    public void MeseFuoriIntervallo_ShouldEssereErrore(int mese)
    {
        var r = new InvioSapRichiestaReinvio { DataFattura = DataFattura, Anno = Anno, Mese = mese, TipologiaFattura = Tipologia, Fatture = [Fattura(1)] };
        Assert.That(Valida(r), Does.Contain(InvioSapRegole.ErroreMese));
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void TipologiaVuota_ShouldEssereErrore(string? tipologia)
    {
        var r = new InvioSapRichiestaReinvio { DataFattura = DataFattura, Anno = Anno, Mese = Mese, TipologiaFattura = tipologia, Fatture = [Fattura(1)] };
        Assert.That(Valida(r), Does.Contain(InvioSapRegole.ErroreTipologia));
    }

    [TestCase(null)]
    [TestCase("")]
    public void UtenteAssente_ShouldEssereErrore(string? utente)
    {
        Assert.That(Valida(Richiesta(Fattura(1)), utente), Does.Contain(InvioSapRegole.ErroreUtente));
    }

    [Test]
    public void UtenteTroppoLungo_ShouldEssereErrore()
    {
        Assert.That(Valida(Richiesta(Fattura(1)), new string('u', InvioSapRegole.MaxIdUtente + 1)), Does.Contain(InvioSapRegole.ErroreUtente));
    }

    [Test]
    public void FattureAssentiOVuote_ShouldEssereSelezioneVuota()
    {
        var assenti = new InvioSapRichiestaReinvio { DataFattura = DataFattura, Anno = Anno, Mese = Mese, TipologiaFattura = Tipologia };
        Assert.Multiple(() =>
        {
            Assert.That(Valida(assenti), Is.EqualTo(new[] { InvioSapRegole.ErroreSelezioneVuota }));
            Assert.That(Valida(Richiesta()), Is.EqualTo(new[] { InvioSapRegole.ErroreSelezioneVuota }));
        });
    }

    [Test]
    public void MilleFatture_ShouldPassare_MilleUno_No()
    {
        var mille = Enumerable.Range(1, InvioSapRegole.MaxFatture).Select(i => Fattura(i)).ToArray();
        var milleUno = Enumerable.Range(1, InvioSapRegole.MaxFatture + 1).Select(i => Fattura(i)).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(Valida(Richiesta(mille)), Is.Empty);
            Assert.That(Valida(Richiesta(milleUno)), Does.Contain(InvioSapRegole.ErroreSelezioneTroppoGrande));
        });
    }

    [Test]
    public void ElementoNull_ShouldEssereFatturaNonValida()
    {
        Assert.That(Valida(Richiesta(Fattura(1), null)), Does.Contain(InvioSapRegoleReinvio.ErroreFatturaNonValida));
    }

    [TestCase(null)]
    [TestCase(0L)]
    [TestCase(-5L)]
    public void IdNonValido_ShouldEssereErrore(long? id)
    {
        Assert.That(Valida(Richiesta(Fattura(id))), Does.Contain(InvioSapRegole.ErroreIdNonValido));
    }

    [Test]
    public void IdRipetuto_ShouldEssereErrore()
    {
        Assert.That(Valida(Richiesta(Fattura(9502, "a", "NC-1"), Fattura(9502, "b", "NC-2"))), Does.Contain(InvioSapRegole.ErroreSelezioneDuplicata));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \t ")]
    public void NotaMancante_ShouldIndicareLeFattureCoinvolte(string? nota)
    {
        var errori = Valida(Richiesta(Fattura(9502), Fattura(9503, nota), Fattura(9504, nota)));
        Assert.That(errori, Is.EqualTo(new[] { $"{InvioSapRegoleReinvio.ErroreNotaMancante} (fatture: 9503, 9504)" }));
    }

    [Test]
    public void NotaDi2000Caratteri_ShouldPassare_2001_No()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Valida(Richiesta(Fattura(1, new string('n', InvioSapRegole.MaxNota)))), Is.Empty);
            Assert.That(Valida(Richiesta(Fattura(1, new string('n', InvioSapRegole.MaxNota + 1)))),
                Is.EqualTo(new[] { $"{InvioSapRegoleReinvio.ErroreNotaLunga} (fatture: 1)" }));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void StornoMancante_ShouldIndicareLeFattureCoinvolte(string? storno)
    {
        var errori = Valida(Richiesta(Fattura(9502, storno: storno), Fattura(9503)));
        Assert.That(errori, Is.EqualTo(new[] { $"{InvioSapRegoleReinvio.ErroreStornoMancante} (fatture: 9502)" }));
    }

    [Test]
    public void StornoDi255Caratteri_ShouldPassare_256_No()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Valida(Richiesta(Fattura(1, storno: new string('s', InvioSapRegole.MaxStorno)))), Is.Empty);
            Assert.That(Valida(Richiesta(Fattura(1, storno: new string('s', InvioSapRegole.MaxStorno + 1)))),
                Is.EqualTo(new[] { $"{InvioSapRegoleReinvio.ErroreStornoLungo} (fatture: 1)" }));
        });
    }

    [Test]
    public void StessoStornoSuPiuFatture_ShouldEssereAmmesso()
    {
        // Nessuna regola sull'unicita' del documento di storno: decisione aperta, oggi ammesso.
        Assert.That(Valida(Richiesta(Fattura(9502, storno: "NC-1"), Fattura(9503, storno: "NC-1"))), Is.Empty);
    }

    [Test]
    public void NotaEStornoMancantiSenzaId_ShouldDareIlMessaggioSenzaElenco()
    {
        var errori = Valida(Richiesta(Fattura(null, null, null)));
        Assert.That(errori, Is.EquivalentTo(new[]
        {
            InvioSapRegole.ErroreIdNonValido, InvioSapRegoleReinvio.ErroreNotaMancante, InvioSapRegoleReinvio.ErroreStornoMancante
        }));
    }

    [Test]
    public void PiuErrori_ShouldEssereRiportatiTuttiInsieme()
    {
        var r = new InvioSapRichiestaReinvio { DataFattura = DataFattura, Anno = Anno, Mese = 0, TipologiaFattura = Tipologia, Fatture = [Fattura(7, null, null)] };
        Assert.That(Valida(r), Has.Count.EqualTo(3), "mese, nota e storno in un solo 400");
    }

    // =============================================================================================
    // Riuso delle regole del Genera sulla selezione
    // =============================================================================================

    [Test]
    public void ComeGenerazione_ShouldEssereUnReInvioDelleStesseFatture()
    {
        var g = Richiesta(Fattura(9502), Fattura(9503)).ComeGenerazione();
        Assert.Multiple(() =>
        {
            Assert.That(InvioSapRegole.Modalita(g), Is.EqualTo(InvioSapModalita.ReInvio));
            Assert.That(g.IdFatture, Is.EqualTo(new long[] { 9502, 9503 }));
            Assert.That(g.AllSelected, Is.Null, "Il re-invio non ha il seleziona tutto.");
        });
    }

    [Test]
    public void ComeGenerazione_FatturaNonInviata_ShouldEssere400DelGenera()
    {
        var g = Richiesta(Fattura(9502), Fattura(9505)).ComeGenerazione();
        var correnti = new[]
        {
            new InvioSapFatturaCorrente(9502, Anno, Mese, Tipologia, true),
            new InvioSapFatturaCorrente(9505, Anno, Mese, Tipologia, false)
        };
        var esito = InvioSapRegole.ValidaSelezione(g, correnti);
        Assert.Multiple(() =>
        {
            Assert.That(esito!.Tipo, Is.EqualTo(InvioSapGeneraEsitoTipo.NonValida));
            Assert.That(esito.Errori, Is.EqualTo(new[] { InvioSapRegole.ErroreNonInviate }));
            Assert.That(esito.IdFattureCoinvolte, Is.EqualTo(new long[] { 9505 }));
        });
    }

    [Test]
    public void ComeGenerazione_FatturaInesistente_ShouldEssere404()
    {
        var esito = InvioSapRegole.ValidaSelezione(Richiesta(Fattura(1)).ComeGenerazione(), []);
        Assert.That(esito!.Tipo, Is.EqualTo(InvioSapGeneraEsitoTipo.NonTrovate));
    }

    // =============================================================================================
    // Contratto in ingresso e mapping
    // =============================================================================================

    [Test]
    public void Body_ShouldDeserializzareEMappare()
    {
        var json = """
        { "anno": 2026, "mese": 9, "tipologiaFattura": "PRIMO SALDO", "dataFattura": "2026-10-31",
          "fatture": [ { "idFattura": 7770001234567, "nota": "nota", "numeroDocumentoStorno": "NC-2026-0012" } ] }
        """;
        var req = JsonSerializer.Deserialize<InvioSapReinviaRequest>(json, Web)!;
        var cmd = req.Map(new PortaleFatture.BE.Core.Auth.AuthenticationInfo());

        Assert.Multiple(() =>
        {
            Assert.That(cmd.Anno, Is.EqualTo(2026));
            Assert.That(cmd.Mese, Is.EqualTo(9));
            Assert.That(cmd.TipologiaFattura, Is.EqualTo("PRIMO SALDO"));
            Assert.That(cmd.Fatture![0]!.IdFattura, Is.EqualTo(7770001234567L), "BIGINT: oltre Int32 arriva integro.");
            Assert.That(cmd.Fatture[0]!.Nota, Is.EqualTo("nota"));
            Assert.That(cmd.Fatture[0]!.NumeroDocumentoStorno, Is.EqualTo("NC-2026-0012"));
            Assert.That(cmd.DataFattura, Is.EqualTo("2026-10-31"));
            Assert.That(cmd.ToRichiesta().DataFattura, Is.EqualTo("2026-10-31"));
        });
    }

    [Test]
    public void BodyNullOElementoNull_ShouldMappareSenzaEccezioni()
    {
        var auth = new PortaleFatture.BE.Core.Auth.AuthenticationInfo();
        var daNull = ((InvioSapReinviaRequest?)null).Map(auth);
        var conNull = JsonSerializer.Deserialize<InvioSapReinviaRequest>("""{ "fatture": [ null ] }""", Web)!.Map(auth);
        Assert.Multiple(() =>
        {
            Assert.That(daNull.Fatture, Is.Null);
            Assert.That(conNull.Fatture, Has.Count.EqualTo(1));
            Assert.That(conNull.Fatture![0], Is.Null);
            Assert.That(InvioSapRegoleReinvio.ValidaFormale(conNull.ToRichiesta(), Utente), Does.Contain(InvioSapRegoleReinvio.ErroreFatturaNonValida));
        });
    }

    [Test]
    public void CampiDelGeneraNelBody_ShouldEssereIgnorati()
    {
        // statoInvio, idFatture, allSelected non fanno parte del contratto: non devono cambiare la selezione.
        var json = """
        { "anno": 2026, "mese": 9, "tipologiaFattura": "PRIMO SALDO", "statoInvio": "DA_INVIARE",
          "allSelected": true, "idFatture": [1, 2, 3],
          "fatture": [ { "idFattura": 9, "nota": "n", "numeroDocumentoStorno": "s" } ] }
        """;
        var cmd = JsonSerializer.Deserialize<InvioSapReinviaRequest>(json, Web)!.Map(new PortaleFatture.BE.Core.Auth.AuthenticationInfo());
        Assert.That(cmd.ToRichiesta().ComeGenerazione().IdFatture, Is.EqualTo(new long[] { 9 }));
    }

    // =============================================================================================
    // JSON passato a OPENJSON
    // =============================================================================================

    [Test]
    public void Serializza_ShouldProdurreUnArrayConINomiLettiDaOpenJson()
    {
        var nota = new InvioSapNota(new DateTime(2026, 11, 17, 10, 0, 0, DateTimeKind.Utc), "Testo \"con apici\"\na capo 🚀", "GeneraJsonFatture").ToJson();
        var json = InvioSapDettaglioReinvioCommandPersistence.Serializza([new InvioSapRigaReinvio(9502, "NC-'1'-ü", nota)]);

        using var doc = JsonDocument.Parse(json);
        var riga = doc.RootElement[0];
        Assert.Multiple(() =>
        {
            Assert.That(doc.RootElement.GetArrayLength(), Is.EqualTo(1));
            Assert.That(riga.GetProperty("idFattura").GetInt64(), Is.EqualTo(9502));
            Assert.That(riga.GetProperty("numeroDocumentoStorno").GetString(), Is.EqualTo("NC-'1'-ü"));
            Assert.That(riga.GetProperty("nota").GetString(), Is.EqualTo(nota), "La nota viaggia come stringa: la colonna riceve il JSON di DATA intatto.");
            Assert.That(InvioSapNota.ParseNoteInvio($"[{{\"Nota\":{nota}}}]").Single().Testo, Is.EqualTo("Testo \"con apici\"\na capo 🚀"));
        });
    }

    // =============================================================================================
    // Data fattura (v2.11): campo del body, una per chiamata, obbligatoria, solo giorno, scritta nella nota JSON
    // =============================================================================================

    [TestCase(null, TestName = "DataFatturaMancante_ShouldEssereErrore(null)")]
    [TestCase("", TestName = "DataFatturaMancante_ShouldEssereErrore(vuota)")]
    [TestCase("   ", TestName = "DataFatturaMancante_ShouldEssereErrore(spazi)")]
    public void DataFatturaMancante_ShouldEssereErrore(string? dataFattura)
    {
        Assert.That(Valida(ConData(dataFattura, Fattura(9502), Fattura(9503))),
            Is.EqualTo(new[] { InvioSapRegoleReinvio.ErroreDataFatturaMancante }), "Mancante, non 'non valida'.");
    }

    [Test]
    public void DataFatturaMancanteConFattureVuote_ShouldDareEntrambiGliErrori()
    {
        Assert.That(Valida(ConData(null)),
            Is.EquivalentTo(new[] { InvioSapRegoleReinvio.ErroreDataFatturaMancante, InvioSapRegole.ErroreSelezioneVuota }));
    }

    [TestCase("1900-01-01", TestName = "DataFatturaNelPassatoONelFuturo_ShouldEssereAmmessa(passato)")]
    [TestCase("2999-12-31", TestName = "DataFatturaNelPassatoONelFuturo_ShouldEssereAmmessa(futuro)")]
    public void DataFatturaNelPassatoONelFuturo_ShouldEssereAmmessa(string dataFattura)
    {
        // Nessun vincolo sul valore (decisione del 30/11/2026): conta solo che sia una data esistente.
        Assert.That(Valida(ConData(dataFattura, Fattura(1))), Is.Empty);
    }

    [TestCase("2026-10-31", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(solo data)")]
    [TestCase(" 2026-10-31 ", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(spazi esterni)")]
    [TestCase("2026-10-31T00:00:00", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(mezzanotte)")]
    [TestCase("2026-10-31T23:59:59.999", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(fine giornata)")]
    [TestCase("2026-10-31T23:30:00Z", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(UTC tardi)")]
    [TestCase("2026-10-31T00:30:00+02:00", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(offset)")]
    [TestCase("2026-10-31T10:00", TestName = "LeggiDataFattura_ShouldTenereSoloIlGiorno(senza secondi)")]
    public void LeggiDataFattura_ShouldTenereSoloIlGiorno(string valore)
    {
        // Il giorno scritto, senza conversioni di fuso: 23:30Z non diventa il giorno dopo.
        Assert.That(InvioSapRegoleReinvio.LeggiDataFattura(valore), Is.EqualTo(new DateOnly(2026, 10, 31)));
    }

    [TestCase("2024-02-29", 2024, 2, 29, TestName = "LeggiDataFattura_ShouldAccettareLeDateEsistenti(29 febbraio bisestile)")]
    [TestCase("2026-12-31", 2026, 12, 31, TestName = "LeggiDataFattura_ShouldAccettareLeDateEsistenti(31 dicembre)")]
    [TestCase("0001-01-01", 1, 1, 1, TestName = "LeggiDataFattura_ShouldAccettareLeDateEsistenti(minimo)")]
    public void LeggiDataFattura_ShouldAccettareLeDateEsistenti(string valore, int anno, int mese, int giorno)
    {
        Assert.That(InvioSapRegoleReinvio.LeggiDataFattura(valore), Is.EqualTo(new DateOnly(anno, mese, giorno)));
    }

    [TestCase("2026-02-30", TestName = "LeggiDataFattura_ShouldRifiutare(30 febbraio)")]
    [TestCase("2026-02-29", TestName = "LeggiDataFattura_ShouldRifiutare(29 febbraio non bisestile)")]
    [TestCase("2026-04-31", TestName = "LeggiDataFattura_ShouldRifiutare(31 aprile)")]
    [TestCase("2026-13-01", TestName = "LeggiDataFattura_ShouldRifiutare(mese 13)")]
    [TestCase("2026-00-10", TestName = "LeggiDataFattura_ShouldRifiutare(mese 0)")]
    [TestCase("2026-10-00", TestName = "LeggiDataFattura_ShouldRifiutare(giorno 0)")]
    [TestCase("31/10/2026", TestName = "LeggiDataFattura_ShouldRifiutare(formato italiano)")]
    [TestCase("10/31/2026", TestName = "LeggiDataFattura_ShouldRifiutare(formato americano)")]
    [TestCase("2026-1-5", TestName = "LeggiDataFattura_ShouldRifiutare(senza zeri)")]
    [TestCase("2026/10/31", TestName = "LeggiDataFattura_ShouldRifiutare(barre)")]
    [TestCase("20261031", TestName = "LeggiDataFattura_ShouldRifiutare(compatta)")]
    [TestCase("2026-10-31 10:00:00", TestName = "LeggiDataFattura_ShouldRifiutare(ora con spazio)")]
    [TestCase("2026-10-31T25:00:00", TestName = "LeggiDataFattura_ShouldRifiutare(ora inesistente)")]
    [TestCase("2026-10-31Tabc", TestName = "LeggiDataFattura_ShouldRifiutare(ora testo)")]
    [TestCase("2026-10-31xyz", TestName = "LeggiDataFattura_ShouldRifiutare(coda testo)")]
    [TestCase("oggi", TestName = "LeggiDataFattura_ShouldRifiutare(testo)")]
    [TestCase("", TestName = "LeggiDataFattura_ShouldRifiutare(vuota)")]
    [TestCase(null, TestName = "LeggiDataFattura_ShouldRifiutare(null)")]
    public void LeggiDataFattura_ShouldRifiutare(string? valore)
    {
        Assert.That(InvioSapRegoleReinvio.LeggiDataFattura(valore), Is.Null);
    }

    [TestCase("2026-02-30", TestName = "DataFatturaNonValida_ShouldDare400(giorno inesistente)")]
    [TestCase("31/10/2026", TestName = "DataFatturaNonValida_ShouldDare400(formato italiano)")]
    [TestCase("oggi", TestName = "DataFatturaNonValida_ShouldDare400(testo)")]
    public void DataFatturaNonValida_ShouldDare400(string valore)
    {
        Assert.That(Valida(ConData(valore, Fattura(9502), Fattura(9503))),
            Is.EqualTo(new[] { InvioSapRegoleReinvio.ErroreDataFatturaNonValida }));
    }

    [Test]
    public void BodyDataFattura_ShouldArrivareComeTestoAllaValidazione()
    {
        var json = """{ "dataFattura": "2026-02-30", "fatture": [ { "idFattura": 1, "nota": "n", "numeroDocumentoStorno": "s" } ] }""";
        var cmd = JsonSerializer.Deserialize<InvioSapReinviaRequest>(json, Web)!.Map(new PortaleFatture.BE.Core.Auth.AuthenticationInfo());
        Assert.Multiple(() =>
        {
            Assert.That(cmd.DataFattura, Is.EqualTo("2026-02-30"), "Il binding non fallisce su una data inesistente.");
            Assert.That(InvioSapRegoleReinvio.ValidaFormale(cmd.ToRichiesta(), Utente), Does.Contain(InvioSapRegoleReinvio.ErroreDataFatturaNonValida));
        });
    }

    [TestCase("""{ "fatture": [ { "idFattura": 1, "nota": "n", "numeroDocumentoStorno": "s" } ] }""", TestName = "BodyDataFatturaAssente_ShouldMappareNull(assente)")]
    [TestCase("""{ "dataFattura": null, "fatture": [ { "idFattura": 1, "nota": "n", "numeroDocumentoStorno": "s" } ] }""", TestName = "BodyDataFatturaAssente_ShouldMappareNull(null)")]
    [TestCase("""{ "fatture": [ { "idFattura": 1, "nota": "n", "numeroDocumentoStorno": "s", "dataFattura": "2026-10-31" } ] }""", TestName = "BodyDataFatturaAssente_ShouldMappareNull(dentro la fattura: ignorata)")]
    public void BodyDataFatturaAssente_ShouldMappareNull(string json)
    {
        var cmd = JsonSerializer.Deserialize<InvioSapReinviaRequest>(json, Web)!.Map(new PortaleFatture.BE.Core.Auth.AuthenticationInfo());
        Assert.Multiple(() =>
        {
            Assert.That(cmd.DataFattura, Is.Null);
            Assert.That(InvioSapRegoleReinvio.ValidaFormale(cmd.ToRichiesta(), Utente), Does.Contain(InvioSapRegoleReinvio.ErroreDataFatturaMancante));
        });
    }

    [TestCase("20261031", TestName = "BodyDataFatturaNonStringa_ShouldFallireIlBinding(numero)")]
    [TestCase("true", TestName = "BodyDataFatturaNonStringa_ShouldFallireIlBinding(booleano)")]
    [TestCase("{ }", TestName = "BodyDataFatturaNonStringa_ShouldFallireIlBinding(oggetto)")]
    public void BodyDataFatturaNonStringa_ShouldFallireIlBinding(string valore)
    {
        // Resta il comportamento comune a tutta l'API (F12): solo un valore che non e' una stringa JSON.
        var json = $$"""{ "dataFattura": {{valore}}, "fatture": [ { "idFattura": 1 } ] }""";
        Assert.That(() => JsonSerializer.Deserialize<InvioSapReinviaRequest>(json, Web), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void NotaConDataFattura_ShouldScrivereIlCampoInFormatoAnnoMeseGiorno()
    {
        var json = new InvioSapNota(new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc), "t", "GeneraJsonFatture", new DateOnly(2026, 11, 5)).ToJson();
        using var doc = JsonDocument.Parse(json);
        Assert.Multiple(() =>
        {
            Assert.That(doc.RootElement.EnumerateObject().Select(p => p.Name), Is.EqualTo(new[] { "Data", "Testo", "Azione", "DataFattura" }));
            Assert.That(doc.RootElement.GetProperty("DataFattura").GetString(), Is.EqualTo("2026-11-05"));
        });
    }

    [Test]
    public void NotaSenzaDataFattura_ShouldRestareNelFormatoDiData()
    {
        // Il primo invio (Genera) non ha data fattura: la nota non deve cambiare forma.
        var json = new InvioSapNota(new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc), "t", "GeneraJsonFatture").ToJson();
        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.EnumerateObject().Select(p => p.Name), Is.EqualTo(new[] { "Data", "Testo", "Azione" }));
    }

    [Test]
    public void NotaConDataFattura_ShouldEssereRilettaDalleViste()
    {
        var nota = new InvioSapNota(new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc), "t", "GeneraJsonFatture", new DateOnly(2026, 11, 5)).ToJson();
        var letta = InvioSapNota.ParseNoteInvio($"[{{\"Nota\":{nota}}}]").Single();
        Assert.That(letta.DataFattura, Is.EqualTo(new DateOnly(2026, 11, 5)));
    }

    [TestCase("\"2026-11-05\"", "2026-11-05", TestName = "ParseDataFattura_ShouldTollerareIFormati(solo data)")]
    [TestCase("\"2026-11-05T00:00:00\"", "2026-11-05", TestName = "ParseDataFattura_ShouldTollerareIFormati(con ora ISO)")]
    [TestCase("\"2026-11-05 13:45:00.147\"", "2026-11-05", TestName = "ParseDataFattura_ShouldTollerareIFormati(con ora e spazio)")]
    [TestCase("\"05/11/2026\"", null, TestName = "ParseDataFattura_ShouldTollerareIFormati(formato italiano)")]
    [TestCase("\"\"", null, TestName = "ParseDataFattura_ShouldTollerareIFormati(vuota)")]
    [TestCase("null", null, TestName = "ParseDataFattura_ShouldTollerareIFormati(null)")]
    [TestCase("20261105", null, TestName = "ParseDataFattura_ShouldTollerareIFormati(numero)")]
    public void ParseDataFattura_ShouldTollerareIFormati(string valore, string? atteso)
    {
        var json = $$$"""[{"Nota":{"Data":"2026-11-30T09:00:00.0000000","Testo":"t","Azione":"a","DataFattura":{{{valore}}}}}]""";
        var nota = InvioSapNota.ParseNoteInvio(json).Single();
        Assert.Multiple(() =>
        {
            Assert.That(nota.DataFattura, Is.EqualTo(atteso is null ? (DateOnly?)null : DateOnly.Parse(atteso, System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(nota.Testo, Is.EqualTo("t"), "Una data fattura illeggibile non fa perdere il resto della nota.");
        });
    }

    [Test]
    public void ExcelReinviate_ShouldMostrareLaDataFatturaNelleNote()
    {
        var conData = new InvioSapNota(new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc), "re-invio", "GeneraJsonFatture", new DateOnly(2026, 11, 5)).ToJson();
        var senza = new InvioSapNota(new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc), "primo", "GeneraJsonFatture").ToJson();
        var riga = new PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto.InvioSapReinviataDto { AnnoRiferimento = 2026, MeseRiferimento = 10, Note =$"[{{\"Nota\":{senza}}},{{\"Nota\":{conData}}}]" };
        var righe = PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto.InvioSapReinviataExcelDto.Da(riga).Note!.Split(Environment.NewLine);
        Assert.Multiple(() =>
        {
            Assert.That(righe[0], Does.EndWith("primo"));
            Assert.That(righe[1], Does.EndWith("re-invio (data fattura 05/11/2026)"));
        });
    }
}
