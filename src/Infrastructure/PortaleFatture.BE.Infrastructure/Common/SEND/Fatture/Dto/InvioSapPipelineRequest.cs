using System.Text.Json.Serialization;

namespace PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;

/// <summary>
/// Body di <c>createRun</c> per la generazione JSON (be-invio-sap.md §8.7). I nomi sono quelli dei parametri
/// della pipeline, maiuscole comprese: <c>BatchId</c> e <c>MessageId</c> (una chiave diversa Synapse la ignora
/// e il parametro arriva vuoto: è successo il 17/11/2026). <c>parametri</c> (tipologia e mese nel formato legacy) resta finche'
/// DATA non conferma di non usarlo (punto D-c).
/// <c>DataFattura</c> (v2.11, deciso il 01/12/2026): la data fattura del re-invio, <c>AAAA-MM-GG</c>, accanto a
/// <c>BatchId</c> e <c>MessageId</c>. Nel primo invio (Genera) non c'e' e la chiave non viene scritta: la pipeline deve
/// quindi dichiarare il parametro con un default vuoto (D-r).
/// </summary>
public sealed class InvioSapPipelineRequest
{
    public const string FormatoDataFattura = "yyyy-MM-dd";

    [JsonPropertyName("BatchId")]
    public int BatchId { get; init; }

    [JsonPropertyName("MessageId")]
    public long IdMessaggio { get; init; }

    [JsonPropertyName("DataFattura")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DataFattura { get; init; }

    [JsonPropertyName("parametri")]
    public List<PipelineParameter>? Parametri { get; init; }

    public static InvioSapPipelineRequest Crea(int batchId, long idMessaggio, string tipologia, int anno, int mese, DateOnly? dataFattura = null) => new()
    {
        BatchId = batchId,
        IdMessaggio = idMessaggio,
        DataFattura = dataFattura?.ToString(FormatoDataFattura, System.Globalization.CultureInfo.InvariantCulture),
        Parametri = [new PipelineParameter { TipoFattura = tipologia, MesiDaFatturare = [$"{anno}{mese:00}"] }]
    };
}

/// <summary>Esito di <c>createRun</c>: il <c>runId</c> e' utile solo nei log.</summary>
public sealed record SynapseRunResult(bool Success, int? StatusCode, string? RunId);
