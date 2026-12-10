namespace PortaleFatture.BE.Infrastructure.Common.RTP.Common;

/// <summary>
/// Codici della tipologia di sconto RTP (colonna <c>tipologia_sconto</c> di [be].[vwRtpSconti] e
/// [be].[vwRtpScontiApplicati], PF-1040) e sheet del report "Sconti RTP". Lo sconto di adesione usa gli
/// stessi codici della tipologia di contratto; il TSP ha un codice suo.
/// </summary>
public static class RtpTipologiaSconto
{
    /// <summary>Sconto di adesione SPD PSP pagoPA.</summary>
    public const string PspPagoPA = RtpTipologiaContratto.PspPagoPA;

    /// <summary>Sconto di adesione SPD Altri.</summary>
    public const string Altri = RtpTipologiaContratto.Altri;

    /// <summary>Sconto del TSP aggregatore, per numero di SP aggregati.</summary>
    public const string TSP = "TSP";

    /// <summary>Le tipologie nell'ordine dei requisiti, che è anche l'ordine degli sheet.</summary>
    public static readonly string[] Tutte = [PspPagoPA, Altri, TSP];

    /// <summary>Sheet del report "Sconti RTP" (rotta api/rtp/sconti/download), nell'ordine dei requisiti.</summary>
    public static readonly IReadOnlyList<RtpSheet> SheetSconti =
    [
        new(PspPagoPA, "Sconti PSP PagoPA"),
        new(Altri, "Sconti Altri"),
        new(TSP, "Sconti TSP"),
    ];

    /// <summary>
    /// Posizione di un codice in <see cref="Tutte"/>; un codice sconosciuto va in fondo.
    /// </summary>
    /// <param name="codice">Il codice della tipologia di sconto.</param>
    /// <returns>L'indice del codice, o <see cref="int.MaxValue"/> se il codice non è noto.</returns>
    public static int Ordine(string? codice)
    {
        var i = Array.IndexOf(Tutte, codice);
        return i < 0 ? int.MaxValue : i;
    }
}
