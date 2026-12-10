namespace PortaleFatture.BE.Infrastructure.Common.RTP.Common;

/// <summary>
/// Codici della tipologia di contratto RTP (colonna <c>tipologia_contratto</c> delle viste be.vwRtp*, PF-1040)
/// e nomi degli sheet dei report Excel, uno per tipologia. È l'unico punto di presentazione in C#: le
/// descrizioni mostrate nella griglia arrivano dalla vista, non da qui.
/// </summary>
public static class RtpTipologiaContratto
{
    /// <summary>SPD PSP pagoPA.</summary>
    public const string PspPagoPA = "PSP_PAGOPA";

    /// <summary>SPD Altri.</summary>
    public const string Altri = "ALTRI";

    /// <summary>SPC Consultazione Repository.</summary>
    public const string CR = "CR";

    /// <summary>Le tipologie nell'ordine dei requisiti, che è anche l'ordine degli sheet.</summary>
    public static readonly string[] Tutte = [PspPagoPA, Altri, CR];

    /// <summary>Sheet del report "Anagrafica" (rotta api/rtp/contracts/download), nell'ordine dei requisiti.</summary>
    public static readonly IReadOnlyList<RtpSheet> SheetAnagrafica =
    [
        new(PspPagoPA, "Anagrafica RTP PSP PagoPA"),
        new(Altri, "Anagrafica RTP Altri"),
        new(CR, "Anagrafica RTP CR"),
    ];

    /// <summary>Sheet del report "Canoni RTP" (rotta api/rtp/canoni/download), nell'ordine dei requisiti.</summary>
    public static readonly IReadOnlyList<RtpSheet> SheetCanoni =
    [
        new(PspPagoPA, "Canone RTP PSP PagoPA"),
        new(Altri, "Canone RTP Altri"),
        new(CR, "Canone RTP accesso Repository"),
    ];

    /// <summary>
    /// Posizione di un codice in <see cref="Tutte"/>, per ordinare i filtri come i requisiti; un codice
    /// sconosciuto va in fondo.
    /// </summary>
    /// <param name="codice">Il codice della tipologia.</param>
    /// <returns>L'indice del codice, o <see cref="int.MaxValue"/> se il codice non è noto.</returns>
    public static int Ordine(string? codice)
    {
        var i = Array.IndexOf(Tutte, codice);
        return i < 0 ? int.MaxValue : i;
    }
}

/// <summary>
/// Uno sheet di un report RTP: le righe con <paramref name="Codice"/> finiscono nello sheet <paramref name="Nome"/>.
/// </summary>
/// <param name="Codice">Valore della colonna di ripartizione (tipologia di contratto o di sconto).</param>
/// <param name="Nome">Nome dello sheet, al massimo 31 caratteri (limite di Excel).</param>
public sealed record RtpSheet(string Codice, string Nome);
