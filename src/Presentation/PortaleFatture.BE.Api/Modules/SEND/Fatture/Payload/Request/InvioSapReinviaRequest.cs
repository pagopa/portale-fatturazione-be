namespace PortaleFatture.BE.Api.Modules.SEND.Fatture.Payload.Request;

/// <summary>
/// Body di <c>PUT api/fatture/invio-sap/reinvia</c>: re-invio di fatture gia' inviate di un solo rigo (anno, mese,
/// tipologia). Ogni fattura porta la propria nota e il proprio documento di storno, tutti obbligatori.
/// Al massimo 1000 fatture per chiamata, come nel Genera.
/// <c>DataFattura</c> (v2.11) e' una sola per la chiamata, obbligatoria, e conta solo il giorno (<c>"AAAA-MM-GG"</c>;
/// un'eventuale ora viene ignorata): viene scritta nella nota JSON di ogni fattura. E' una stringa di proposito: una
/// data inesistente o in un altro formato arriva alla validazione e diventa un 400 con un messaggio chiaro, invece di
/// far fallire il binding.
/// </summary>
public class InvioSapReinviaRequest
{
    public int? Anno { get; set; }
    public int? Mese { get; set; }
    public string? TipologiaFattura { get; set; }
    public string? DataFattura { get; set; }
    public List<InvioSapReinviaFatturaRequest?>? Fatture { get; set; }
}

/// <summary>Una fattura da re-inviare. <c>IdFattura</c> e' <c>long</c> come <c>pfd.FattureTestata.IdFattura</c>.</summary>
public class InvioSapReinviaFatturaRequest
{
    public long? IdFattura { get; set; }
    public string? Nota { get; set; }
    public string? NumeroDocumentoStorno { get; set; }
}
