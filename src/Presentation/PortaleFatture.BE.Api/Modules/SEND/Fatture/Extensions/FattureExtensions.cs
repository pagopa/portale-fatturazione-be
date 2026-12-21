using System.Data;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Office2013.PowerPoint.Roaming;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Org.BouncyCastle.Ocsp;
using PortaleFatture.BE.Api.Infrastructure.Documenti;
using PortaleFatture.BE.Api.Modules.Fatture;
using PortaleFatture.BE.Api.Modules.SEND.Fatture.Payload.Request;
using PortaleFatture.BE.Api.Modules.SEND.Fatture.Payload.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Entities.Messaggi;
using PortaleFatture.BE.Core.Entities.SEND.DatiRel;
using PortaleFatture.BE.Core.Entities.SEND.Fatture;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiRel.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiRel.Queries;
using PortaleFatture.BE.Infrastructure.Common.SEND.Documenti.Common;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Commands;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;
using PortaleFatture.BE.Infrastructure.Common.SEND.Messaggi.Commands;
using PortaleFatture.BE.Infrastructure.Gateway.Storage;
namespace PortaleFatture.BE.Api.Modules.SEND.Fatture.Extensions;

/// <summary>
/// Enum per specificare lo scope del documento contabile
/// </summary>
public enum DocContabileScope
{
    Emesso,
    Sospeso
}

/// <summary>
/// Estensioni per la mappatura delle fatture e dei documenti contabili
/// </summary>
public static class FattureExtensions
{
    /// <summary>
    /// Mappa un oggetto FattureDocContabiliDtoList in un DocContabileBaseResponse in base allo scope specificato.
    /// </summary>
    /// <param name="dto"></param>
    /// <param name="scope"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public static DocContabileBaseResponse Map(this FattureDocContabiliDtoList dto, DocContabileScope scope)
    {
        return scope switch
        {
            DocContabileScope.Sospeso => new DocContabileSospesoResponse
            {
                ImportoSospeso = dto.ImportoSospeso,
                Dettagli = dto.Dettagli?.Select(x => x.ToDettaglioResponse(DocContabileScope.Sospeso))
            },
            DocContabileScope.Emesso => new DocContabileEmessoResponse
            {
                Totale = dto.Importo,
                Dettagli = dto.Dettagli?.Select(x => x.ToDettaglioResponse(DocContabileScope.Emesso))
            },
            _ => throw new ArgumentException($"Scope non supportato: {scope}", nameof(scope))
        };
    }

    private static DocContabileDettaglioResponse ToDettaglioResponse(this FatturaDocContabileDto x, DocContabileScope scope = DocContabileScope.Emesso)
    {
        return new DocContabileDettaglioResponse
        {
            Fattura = x.ToFatturaResponse(scope)
        };
    }

    private static DocContabileFatturaResponse ToFatturaResponse(this FatturaDocContabileDto x, DocContabileScope scope)
    {
        return new DocContabileFatturaResponse
        {
            Totale = scope == DocContabileScope.Emesso ? x.TotaleFattura : x.ImportoSospesoParziale,
            Progressivo = x.Progressivo,
            IdFattura = x.IdFattura,
            DataFattura = x.DataFattura,
            Prodotto = x.Prodotto,
            Identificativo = x.Identificativo,
            IstitutioId = x.IstitutioId,
            OnboardingTokenId = x.OnboardingTokenId,
            RagioneSociale = x.RagioneSociale,
            TipoContratto = x.TipoContratto,
            IdContratto = x.IdContratto,
            TipoDocumento = x.TipoDocumento,
            Divisa = x.Divisa,
            MetodoPagamento = x.MetodoPagamento,
            CausaleFattura = x.CausaleFattura,
            SplitPayment = x.SplitPayment,
            Inviata = x.Inviata,
            Sollecito = x.Sollecito,
            Stato = x.Stato,
            DatiGeneraliDocumento =
            [
                new DocContabileDatiGeneraliResponse
                {
                    TipologiaFattura = x.TipologiaFattura,
                    RiferimentoNumeroLinea = x.RiferimentoNumeroLinea,
                    IdDocumento = x.IdDocumento,
                    DataDocumento = x.DataDocumento.ToString("yyyy-MM-dd"),
                    NumItem = x.NumItem,
                    CodiceCommessaConvenzione = x.CodiceCommessaConvenzione,
                    Cup = x.Cup,
                    Cig = x.Cig
                }
            ],
            Posizioni = x.Posizioni?.Select(z => z.ToPosizioneResponse())
        };
    }

    private static DocContabilePosizioneResponse ToPosizioneResponse(this FatturaDocContabilePosizioniDto z)
    {
        return new DocContabilePosizioneResponse
        {
            NumeroLinea = z.NumeroLinea,
            Testo = z.Testo,
            CodiceMateriale = z.CodiceMateriale,
            Quantita = z.Quantita,
            PrezzoUnitario = z.PrezzoUnitario,
            Imponibile = z.Imponibile,
            PeriodoRiferimento = z.PeriodoRiferimento,
            PeriodoFatturazione = z.PeriodoFatturazione
        };
    }

    public static DocContabileEliminateResponse Map(this FattureDocContabiliEliminateDtoList dto)
    {
        return new DocContabileEliminateResponse
        {
            Totale = dto.Importo,
            Dettagli = dto.Dettagli?.Select(x => x.ToEliminataDettaglioResponse())
        };
    }

    private static DocContabileEliminataDettaglioResponse ToEliminataDettaglioResponse(this FatturaDocContabileEliminataDto x)
    {
        return new DocContabileEliminataDettaglioResponse
        {
            Fattura = x.ToEliminataFatturaResponse()
        };
    }

    private static DocContabileEliminataFatturaResponse ToEliminataFatturaResponse(this FatturaDocContabileEliminataDto x)
    {
        return new DocContabileEliminataFatturaResponse
        {
            Totale = x.TotaleFattura,
            Progressivo = x.Progressivo,
            IdFattura = x.IdFattura,
            DataFattura = x.DataFattura,
            Prodotto = x.Prodotto,
            Identificativo = x.Identificativo,
            IstitutioId = x.IstitutioId,
            OnboardingTokenId = x.OnboardingTokenId,
            RagioneSociale = x.RagioneSociale,
            IdContratto = x.IdContratto,
            TipoDocumento = x.TipoDocumento,
            TipoContratto = x.TipoContratto,
            Divisa = x.Divisa,
            MetodoPagamento = x.MetodoPagamento,
            CausaleFattura = x.CausaleFattura,
            SplitPayment = x.SplitPayment,
            Inviata = x.Inviata,
            Sollecito = x.Sollecito,
            Stato = x.Stato,
            DatiGeneraliDocumento =
            [
                new DocContabileDatiGeneraliResponse
                {
                    TipologiaFattura = x.TipologiaFattura,
                    RiferimentoNumeroLinea = x.RiferimentoNumeroLinea,
                    IdDocumento = x.IdDocumento,
                    DataDocumento = x.DataDocumento.ToString("yyyy-MM-dd"),
                    NumItem = x.NumItem,
                    CodiceCommessaConvenzione = x.CodiceCommessaConvenzione,
                    Cup = x.Cup,
                    Cig = x.Cig
                }
            ],
            Posizioni = x.Posizioni?.Select(z => z.ToPosizioneResponse())
        };
    }


    public static FatturePeriodoReponse Map(this FatturePeriodoDto dto)
    {
        return new FatturePeriodoReponse()
        {
            Anno = dto.Anno,
            Mese = dto.Mese,
            DataFattura = dto.DataFattura.HasValue ? DateOnly.FromDateTime(dto.DataFattura.Value) : null,
            TipologiaFattura = dto.TipologiaFattura
        };
    }


    public static FattureDateQueryRicerca Map2(this FatturaRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureDateQueryRicerca(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = req.TipologiaFattura,
            Cancellata = req.Cancellata == null ? false : req.Cancellata.Value
        };
    }

    public static FattureSospeseDateQueryRicerca MapSospese(this FatturaRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureSospeseDateQueryRicerca(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = req.TipologiaFattura,
            Cancellata = req.Cancellata == null ? false : req.Cancellata.Value
        };
    }

    public static FattureCreditoSospesoQuery Map(this FattureCreditoSospesoRicercaEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureCreditoSospesoQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura,
            DateFattura = req.DateFatture
        };
    }

    public static FattureEmesseQuery Map(this FattureEmesseRicercaEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureEmesseQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura,
            DateFattura = req.DateFatture
        };
    }

    public static FattureEliminateQuery Map(this FattureEliminateRicercaEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureEliminateQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura,
            DateFattura = req.DateFatture
        };
    }

    public static FattureEliminateExcelQuery MapToExcel(this FattureEliminateRicercaEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureEliminateExcelQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura,
            DateFattura = req.DateFatture
        };
    }

    public static FattureDocContabileDettaglioQuery Map(this FattureDocContabileEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureDocContabileDettaglioQuery(authInfo)
        {
            IdFattura = req.IdFattura
        };
    }

    public static FattureDocContabileDettaglioEmessoQuery MapEmesso(this FattureDocContabileEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureDocContabileDettaglioEmessoQuery(authInfo)
        {
            IdFattura = req.IdFattura
        };
    }

    public static FattureDocContabileDettaglioAdminEmessoQuery MapEmessoAdmin(this FattureDocContabileEnteAdminRequest req)
    {
        return new FattureDocContabileDettaglioAdminEmessoQuery()
        {
            IdFattura = req.IdFattura,
            IdEnte = req.IdEnte
        };
    }

    /// <summary>
    /// Crea una nuova istanza di FattureDettaglioEmessoPdfQuery utilizzando le informazioni di autenticazione e
    /// l'identificativo della fattura.
    /// </summary>
    /// <param name="req">La richiesta contenente i dati della fattura, incluso l'identificativo da utilizzare per la query. Non può
    /// essere null.</param>
    /// <param name="authInfo">Le informazioni di autenticazione da associare alla query. Non può essere null.</param>
    /// <returns>Un oggetto FattureDettaglioEmessoPdfQuery inizializzato con i dati forniti.</returns>
    public static FattureDettaglioEmessoPdfQuery MapEmessoPdf(this FattureDocContabileEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureDettaglioEmessoPdfQuery(authInfo)
        {
            IdFattura = req.IdFattura
        };
    }

    /// <summary>
    /// Converte una richiesta di un di documento contabile in una query per il dettaglio PDF emesso (Admin)
    /// </summary>
    /// <param name="req">La richiesta del documento contabile da convertire. Non può essere null.</param>
    /// <returns>Un oggetto FattureDettaglioEmessoPdfAdminQuery che rappresenta la query generata dalla richiesta specificata.</returns>
    public static FattureDettaglioEmessoPdfAdminQuery MapEmessoPdfAdmin(this FattureDocContabileEnteAdminRequest req)
    {
        return new FattureDettaglioEmessoPdfAdminQuery()
        {
            IdFattura = req.IdFattura,
            IdEnte = req.IdEnte
        };
    }

    public static DocumentoContabileDettaglioResponse Map(this FattureDocContabiliDettaglioDto dto)
    {
        return new DocumentoContabileDettaglioResponse
        {
            IdTestata = dto.IdFattura.ToString() ?? string.Empty,
            RagioneSociale = dto.RagioneSociale,
            IdDocumento = dto.IdDocumento,
            DataDocumento = dto.DataFattura,
            IdEnte = dto.IdEnte,
            Cup = dto.Cup,
            IdContratto = dto.IdContratto,
            Anno = dto.Anno.ToString(),
            Mese = dto.Mese.ToString(),
            TipologiaFattura = dto.TipologiaFattura,
            TotaleAnalogico = dto.RelTotaleAnalogico,
            TotaleDigitale = dto.RelTotaleDigitale,
            TotaleNotificheAnalogiche = dto.RelTotaleNotificheAnalogiche,
            TotaleNotificheDigitali = dto.RelTotaleNotificheDigitali,
            Totale = dto.RelTotaleNotifiche,
            TotaleFattura = dto.TotaleFatturaImponibile,
            TotaleAnalogicoIva = dto.RelTotaleIvatoAnalogico,
            TotaleDigitaleIva = dto.RelTotaleIvatoDigitale,
            Iva = dto.Iva,
            TotaleIva = dto.RelTotaleIvato,
            Caricata = dto.Caricata.HasValue && dto.Caricata.Value == true ? 1 : 0,
            TipologiaContratto = dto.TipologiaContratto,
            AnticipoDigitale = dto.AnticipoDigitale,
            AnticipoAnalogico = dto.AnticipoAnalogico,
            AccontoDigitale = dto.AccontoDigitale,
            AccontoAnalogico = dto.AccontoAnalogico,
            StornoAnalogico = dto.StornoAnalogico,
            StornoDigitale = dto.StornoDigitale,
            TotaleStorni = dto.TotaleStorni
        };
    }

    public static DocumentoContabileSospeso MapToPdf(this FattureDocContabiliDettaglioDto dto)
    {
        var anticipoAnalogico = dto.AnticipoAnalogico ?? 0;
        var anticipoDigitale = dto.AnticipoDigitale ?? 0;
        var totaleAnticipo = anticipoAnalogico + anticipoDigitale;
        var stornoAnalogico = dto.StornoAnalogico ?? 0;
        var stornoDigitale = dto.StornoDigitale ?? 0;
        var totaleStorno = stornoAnalogico + stornoDigitale;
        var totaleImponibile = dto.RelTotale;

        return new DocumentoContabileSospeso
        {
            RagioneSociale = dto.RagioneSociale,
            IdContratto = dto.IdContratto ?? string.Empty,
            Anno = dto.Anno ?? 0,
            Mese = dto.Mese ?? 0,
            TotaleAnalogico = dto.RelTotaleAnalogico,
            TipologiaFattura = dto.TipologiaFatturaSospesa ?? dto.TipologiaFattura,
            TipologiaContratto = dto.TipologiaContratto,
            AnticipoAnalogico = anticipoAnalogico,
            AnticipoDigitale = anticipoDigitale,
            ImportoSottoSoglia = dto.TotaleFatturaImponibile ?? 0,
            TotaleDigitale = dto.RelTotaleDigitale,
            TotaleNotificheAnalogiche = dto.RelTotaleNotificheAnalogiche,
            TotaleNotificheDigitali = dto.RelTotaleNotificheDigitali,
            TotaleAnticipo = totaleAnticipo,
            StornoAnalogico = stornoAnalogico,
            StornoDigitale = stornoDigitale,
            TotaleStorno = totaleStorno,
            Totale = totaleImponibile,
        };
    }

    public static DocumentoContabileEmesso MapToPdf(this FatturaDocContabileEmessoDettaglioDto dto)
    {
        var stornoAnalogico = dto.StornoAnalogico ?? 0;
        var stornoDigitale = dto.StornoDigitale ?? 0;
        var totaleStorno = stornoAnalogico + stornoDigitale;

        return new DocumentoContabileEmesso
        {
            RagioneSociale = dto.RagioneSociale,
            IdContratto = dto.IdContratto ?? string.Empty,
            Anno = dto.Anno?.ToString() ?? string.Empty,
            Mese = dto.Mese?.ToString() ?? string.Empty,
            Totale = dto.RelTotale,
            TotaleAnalogico = dto.RelTotaleAnalogico,
            TotaleDigitale = dto.RelTotaleDigitale,
            TotaleNotificheDigitali = dto.RelTotaleNotificheDigitali,
            TotaleNotificheAnalogiche = dto.RelTotaleNotificheAnalogiche,
            TotaleAnticipo = (dto.AnticipoDigitale ?? 0) + (dto.AnticipoAnalogico ?? 0),
            AnticipoDigitale = dto.AnticipoDigitale ?? 0,
            AnticipoAnalogico = dto.AnticipoAnalogico ?? 0,
            TotaleStorno = totaleStorno,
            StornoDigitale = stornoDigitale,
            StornoAnalogico = stornoAnalogico,
            TotaleAcconto = (dto.AccontoDigitale ?? 0) + (dto.AccontoAnalogico ?? 0),
            AccontoDigitale = dto.AccontoDigitale ?? 0,
            AccontoAnalogico = dto.AccontoAnalogico ?? 0,
            Imponibile = dto.TotaleFatturaImponibile ?? 0,
            TipologiaFattura = dto.TipologiaFattura,
            TipologiaContratto = dto.TipologiaContratto
        };
    }

    public static DocumentoContabileEmessoRiepilogo MapToPdfRiepilogo(this FatturaDocContabileEmessoDettaglioDto dto)
    {
        string mese;
        string anno;

        if (dto.MeseSospesa.HasValue && dto.AnnoSospesa.HasValue)
        {
            mese = dto.MeseSospesa.Value.ToString();
            anno = dto.AnnoSospesa.Value.ToString();
        }
        else if (DateTime.TryParse(dto.DataFatturaSospesa, out var dataSospesa))
        {
            mese = dataSospesa.Month.ToString();
            anno = dataSospesa.Year.ToString();
        }
        else
        {
            mese = dto.Mese?.ToString() ?? string.Empty;
            anno = dto.Anno?.ToString() ?? string.Empty;
        }

        return new DocumentoContabileEmessoRiepilogo
        {
            Anno = anno,
            Mese = mese,
            Totale = dto.RelTotaleSospeso ?? dto.RelTotale,
            TotaleDigitale = dto.RelTotaleDigitaleSospeso ?? dto.RelTotaleDigitale,
            TotaleAnalogico = dto.RelTotaleAnalogicoSospeso ?? dto.RelTotaleAnalogico,
            TotaleNotificheDigitali = dto.RelTotaleNotificheDigitaliSospeso ?? dto.RelTotaleNotificheDigitali,
            TotaleNotificheAnalogiche = dto.RelTotaleNotificheAnalogicheSospeso ?? dto.RelTotaleNotificheAnalogiche,
            TotaleFatturaSospesaImponibile = dto.TotaleFatturaSospesaImponibile,

            TipologiaContratto = dto.TipologiaContratto,
            TipologiaFattura = dto.TipologiaFattura,
            TipologiaFatturaSospesa = dto.TipologiaFatturaSospesa,
            TotaleAnticipo = (dto.AnticipoDigitale ?? 0) + (dto.AnticipoAnalogico ?? 0),
            AnticipoDigitale = dto.AnticipoDigitale ?? 0,
            AnticipoAnalogico = dto.AnticipoAnalogico ?? 0,
            TotaleStorno = (dto.StornoDigitale ?? 0) + (dto.StornoAnalogico ?? 0),
            StornoDigitale = dto.StornoDigitale ?? 0,
            StornoAnalogico = dto.StornoAnalogico ?? 0,
            TotaleAcconto = (dto.AccontoDigitale ?? 0) + (dto.AccontoAnalogico ?? 0),
            AccontoDigitale = dto.AccontoDigitale ?? 0,
            AccontoAnalogico = dto.AccontoAnalogico ?? 0
        };
    }

    public static DocumentoContabileEmessiMultipli MapToPdfMultiplo(this IEnumerable<FatturaDocContabileEmessoDettaglioDto> dtos)
{
    var first = dtos.FirstOrDefault();
    if (first == null) return new DocumentoContabileEmessiMultipli();

    var result = new DocumentoContabileEmessiMultipli
    {
        RagioneSociale = first.RagioneSociale,
        IdContratto = first.IdContratto,
        TipologiaFattura = first.TipologiaFattura,
        TipologiaContratto = first.TipologiaContratto,
        DettaglioFatture = dtos.Select(d => d.MapToPdfRiepilogo()).ToList()
    };

    result.TotaleAnalogico = dtos.Sum(d => d.RelTotaleAnalogicoSospeso ?? 0);
    result.TotaleDigitale = dtos.Sum(d => d.RelTotaleDigitaleSospeso ?? 0);
    result.TotaleNotificheAnalogiche = dtos.Sum(d => d.RelTotaleNotificheAnalogicheSospeso ?? 0);
    result.TotaleNotificheDigitali = dtos.Sum(d => d.RelTotaleNotificheDigitaliSospeso ?? 0);
    result.AnticipoAnalogico = dtos.Sum(d => d.AnticipoAnalogico ?? 0);
    result.AnticipoDigitale = dtos.Sum(d => d.AnticipoDigitale ?? 0);
    result.TotaleAnticipo = result.AnticipoAnalogico + result.AnticipoDigitale;
    result.StornoAnalogico = dtos.Sum(d => d.StornoAnalogico ?? 0);
    result.StornoDigitale = dtos.Sum(d => d.StornoDigitale ?? 0);
    result.TotaleStorno = result.StornoAnalogico + result.StornoDigitale;
    result.AccontoAnalogico = dtos.Sum(d => d.AccontoAnalogico ?? 0);
    result.AccontoDigitale = dtos.Sum(d => d.AccontoDigitale ?? 0);
    result.TotaleAcconto = result.AccontoAnalogico + result.AccontoDigitale;
    result.Imponibile = dtos.Sum(d => d.TotaleFatturaSospesaImponibile ?? 0);

    var totalAmount = dtos.Sum(d => d.TotaleFatturaSospesaImponibile ?? 0);
    var totalSuspended = dtos.Sum(d => d.RelTotaleSospeso ?? 0);

        // ? TODO : da verificare con il team se è necessario questo controllo, la logica di sospensione è in carico a data non a BE
        if (totalSuspended < 10)
    {
        totalSuspended = 0;
    }

    result.Totale = totalAmount - totalSuspended;

    return result;
}

    public static DocumentoContabileEmessoDettaglioResponse Map(this IEnumerable<FatturaDocContabileEmessoDettaglioDto> dto)
    {
        return new DocumentoContabileEmessoDettaglioResponse
        {
            IdTestata = dto.FirstOrDefault()?.IdFattura.ToString() ?? string.Empty,
            RagioneSociale = dto.FirstOrDefault()?.RagioneSociale,
            IdDocumento = dto.FirstOrDefault()?.IdDocumento,
            DataDocumento = dto.FirstOrDefault()?.DataFattura,
            IdEnte = dto.FirstOrDefault()?.IdEnte,
            Cup = dto.FirstOrDefault()?.Cup,
            IdContratto = dto.FirstOrDefault()?.IdContratto,
            Anno = dto.FirstOrDefault()?.Anno.ToString(),
            Mese = dto.FirstOrDefault()?.Mese.ToString(),
            TipologiaFattura = dto.FirstOrDefault()?.TipologiaFattura,
            TotaleAnalogico = dto.FirstOrDefault()?.RelTotaleAnalogico,
            TotaleDigitale = dto.FirstOrDefault()?.RelTotaleDigitale,
            TotaleNotificheAnalogiche = dto.FirstOrDefault()?.RelTotaleNotificheAnalogiche,
            TotaleNotificheDigitali = dto.FirstOrDefault()?.RelTotaleNotificheDigitali,
            Totale = dto.FirstOrDefault()?.RelTotaleNotifiche,
            TotaleFattura = dto.FirstOrDefault()?.TotaleFatturaImponibile,
            TotaleAnalogicoIva = dto.FirstOrDefault()?.RelTotaleIvatoAnalogico,
            TotaleDigitaleIva = dto.FirstOrDefault()?.RelTotaleIvatoDigitale,
            TotaleIva = dto.FirstOrDefault()?.RelTotaleIvato,
            Iva = dto.FirstOrDefault()?.Iva,
            Caricata = dto.FirstOrDefault()?.Caricata.HasValue == true && dto.FirstOrDefault()?.Caricata!.Value == true ? 1 : 0,
            TipologiaContratto = dto.FirstOrDefault()?.TipologiaContratto,
            FattureSospese = dto.Where(s => !string.IsNullOrEmpty(s.IdFatturaSospesa)).Select(s => new DocumentoContabileSospesoDettaglioResponse
            {
                IdFatturaSospesa = s.IdFatturaSospesa,
                DataFatturaSospesa = s.DataFatturaSospesa,
                Progressivo = s.ProgressivoSospesa,
                TipoDocumento = s.TipoDocumentoSospesa,
                TotaleFatturaImponibile = s.TotaleFatturaSospesaImponibile,
                TotaleFattura = s.TotaleFatturaSospesa,
                MetodoPagamento = s.MetodoPagamentoSospesa,
                CausaleFattura = s.CausaleFatturaSospesa,
                SplitPayment = s.SplitPaymentSospesa,
                Inviata = s.InviataSospesa,
                Sollecito = s.SollecitoSospesa
            }),
            AnticipoDigitale = dto.FirstOrDefault()?.AnticipoDigitale,
            AnticipoAnalogico = dto.FirstOrDefault()?.AnticipoAnalogico,
            AccontoDigitale = dto.FirstOrDefault()?.AccontoDigitale,
            AccontoAnalogico = dto.FirstOrDefault()?.AccontoAnalogico,
            StornoAnalogico = dto.FirstOrDefault()?.StornoAnalogico,
            StornoDigitale = dto.FirstOrDefault()?.StornoDigitale
        };
    }

    public static IEnumerable<DocContabileExcel> MapExport(this DocContabileEliminateResponse model)
    {
        var result = new List<DocContabileExcel>();
        if (model.Dettagli == null) return result;
        foreach (var item in model.Dettagli!)
        {
            result.Add(new DocContabileExcel()
            {
                Causale = item.Fattura!.CausaleFattura,
                DataFattura = item.Fattura!.DataFattura,
                Divisa = item.Fattura!.Divisa,
                IdContratto = item.Fattura!.IdContratto,
                Numero = item.Fattura!.Progressivo,
                IstitutioID = item.Fattura.IstitutioId,
                MetodoPagamento = item.Fattura.MetodoPagamento,
                OnboardingTokenID = item.Fattura.OnboardingTokenId,
                Prodotto = item.Fattura.Prodotto,
                RagioneSociale = item.Fattura.RagioneSociale,
                TipologiaFattura = item.Fattura.DatiGeneraliDocumento!.FirstOrDefault()?.TipologiaFattura,
                TipoContratto = item.Fattura.TipoContratto,
                Totale = item.Fattura.Totale!,
                Identificativo = item.Fattura.Identificativo,
                Sollecito = item.Fattura.Sollecito,
                Split = item.Fattura.SplitPayment,
                TipoDocumento = item.Fattura.TipoDocumento,
                Posizione = "totale:",
            });

            result.Add(new DocContabileExcel());
        }
        return result;
    }

    public static IEnumerable<DocContabileExcel> MapExport(this DocContabileBaseResponse model)
    {
        var result = new List<DocContabileExcel>();
        foreach (var item in model.Dettagli!)
        {
            foreach (var pos in item.Fattura!.Posizioni!)
            {
                result.Add(new DocContabileExcel()
                {
                    Numero = pos.NumeroLinea,
                    Posizione = pos.CodiceMateriale,
                    Totale = (decimal?)pos.Imponibile,
                    PeriodoRiferimento = pos.PeriodoRiferimento
                });
            }
            result.Add(new DocContabileExcel()
            {
                Causale = item.Fattura!.CausaleFattura,
                DataFattura = item.Fattura!.DataFattura,
                Divisa = item.Fattura!.Divisa,
                IdContratto = item.Fattura!.IdContratto,
                Numero = item.Fattura!.Progressivo,
                IstitutioID = item.Fattura.IstitutioId,
                MetodoPagamento = item.Fattura.MetodoPagamento,
                OnboardingTokenID = item.Fattura.OnboardingTokenId,
                Prodotto = item.Fattura.Prodotto,
                RagioneSociale = item.Fattura.RagioneSociale,
                TipologiaFattura = item.Fattura.DatiGeneraliDocumento!.FirstOrDefault()?.TipologiaFattura,
                TipoContratto = item.Fattura.TipoContratto,
                Totale = item.Fattura.Totale!,
                Identificativo = item.Fattura.Identificativo,
                Sollecito = item.Fattura.Sollecito,
                Split = item.Fattura.SplitPayment,
                TipoDocumento = item.Fattura.TipoDocumento,
                Posizione = "totale:",
            });

            result.Add(new DocContabileExcel());
        }
        return result;
    }

    public static FattureQueryRicercaByEnte Map(this FatturaRicercaEnteRequest req, AuthenticationInfo authInfo)
    {
        return new FattureQueryRicercaByEnte(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura
        };
    }

    public static FatturaRiptristinoSAPCommandList Map2(this List<FatturaPipelineSapRequest> request, AuthenticationInfo authInfo, bool invio)
    {
        return new FatturaRiptristinoSAPCommandList(
            request.Select(x => new FatturaRiptristinoSAPCommand(authInfo, x.AnnoRiferimento!.Value, x.MeseRiferimento!.Value, x.TipologiaFattura)
            {
                Invio = invio
            })
        .ToList());
    }

    public static FatturaInvioSap Map(this FatturaPipelineSapRequest request)
    {
        return new FatturaInvioSap()
        {
            AnnoRiferimento = request.AnnoRiferimento!.Value,
            MeseRiferimento = request.MeseRiferimento!.Value,
            TipologiaFattura = request.TipologiaFattura
        };
    }

    public static List<FatturaInvioSap> Map(this List<FatturaPipelineSapRequest> request)
    {
        return request.Select(x => new FatturaInvioSap()
        {
            AnnoRiferimento = x.AnnoRiferimento!.Value,
            MeseRiferimento = x.MeseRiferimento!.Value,
            TipologiaFattura = x.TipologiaFattura
        }).ToList();
    }

    public static Dictionary<string, object> ToDictionary<T>(this T obj)
    {
        var dict = new Dictionary<string, object>();
        if (obj == null)
        {
            throw new ArgumentNullException(nameof(obj));
        }
        var type = typeof(T);
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = property.GetValue(obj);
            dict[property.Name] = value!;
        }
        return dict;
    }

    public static async Task<Dictionary<string, byte[]>> ReportFatture(this FatturaRicercaRequest request, IMediator handler, AuthenticationInfo authInfo)
    {
        Dictionary<string, byte[]> reports = [];

        var tipologie = request.TipologiaFattura;
        if (tipologie.IsNullNotAny())
        {
            tipologie = (await handler.Send(new FattureTipologiaAnniMeseQuery(authInfo)
            {
                Anno = request.Anno!,
                Mese = request.Mese!
            }))?.ToArray();
        }

        if (tipologie.IsNullNotAny())
            return reports;


        // Recupero da Gestione Fatture le fatture per tipologia e creo un report per ogni tipologia nel ciclo sottostane
       var gestioneFattureReport = await handler.Send(new GestioneFattureReportQuery(authInfo) { TipologiaFattura  = tipologie });

        foreach (var tipologia in tipologie!)
        {
            var month = request.Mese.GetMonth();
            var year = request.Anno;

            switch (tipologia)
            {
                case TipologiaFattura.PRIMOSALDO:
                    var fatture = await handler.Send(request.Mapv2(authInfo, tipologia));
                    if (fatture.IsNotEmpty())
                    {
                        var fattureSospese = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                        var relNonFirmate = await handler.Send(new RelNonFatturateQuery(authInfo));
                        relNonFirmate = relNonFirmate!.Where(x => x.TipologiaFattura == tipologia && x.Anno == request.Anno && x.Mese == request.Mese).ToList();

                        var gestioneFattureTipologia = gestioneFattureReport.NonFatturatePerReport(tipologia, request.Anno, request.Mese);

                        // PF-1029: sheet "Quadrature Reg Esecuzione", stessa query del report di quadratura
                        // (api/rel/pagopa/quadratura/ricerca) sul periodo e sugli enti del report.
                        var quadratura = await handler.Send(new RelTestataQueryGetByListaEntiQuadratura(authInfo)
                        {
                            Anno = request.Anno,
                            Mese = request.Mese,
                            TipologiaFattura = tipologia,
                            EntiIds = request.IdEnti
                        });

                        reports.Add($"Lista {tipologia} {year} {month}", fatture!.ReportFattureRel(fattureSospese, relNonFirmate, gestioneFattureTipologia, month, tipologia, quadratura?.Quadratura ?? []));
                        // TODO: "Fatture Posicipate {tipologia}" sheet dedicato => [vwReportFatturePosticipate]
                    }
                    break;
                case TipologiaFattura.SECONDOSALDO:
                    fatture = await handler.Send(request.Mapv2(authInfo, tipologia));
                    if (fatture.IsNotEmpty())
                    {
                        var fattureSospese = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                        var relNonFirmate = await handler.Send(new RelNonFatturateQuery(authInfo));
                        relNonFirmate = relNonFirmate!.Where(x => x.TipologiaFattura == tipologia && x.Anno == request.Anno && x.Mese == request.Mese).ToList();

                        var gestioneFattureTipologia = gestioneFattureReport.NonFatturatePerReport(tipologia, request.Anno, request.Mese);

                        reports.Add($"Lista {tipologia} {year} {month}", fatture!.ReportFattureRel(fattureSospese, relNonFirmate, gestioneFattureTipologia, request.Mese.GetMonth(), tipologia));
                        // TODO: "Fatture Posicipate {tipologia}" sheet dedicato => [vwReportFatturePosticipate]
                    }
                    break;
                case TipologiaFattura.VAR_SEMESTRALE:
                case TipologiaFattura.SEMESTRALE_SOSPESI:
                    fatture = await handler.Send(request.Mapv2(authInfo, tipologia));
                    if (fatture.IsNotEmpty())
                    {
                        var fattureSospese = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                        var relNonFirmate = await handler.Send(new RelNonFatturateQuery(authInfo));
                        relNonFirmate = relNonFirmate!.Where(x => x.TipologiaFattura == tipologia && x.Anno == request.Anno && x.Mese == request.Mese).ToList();

                        var gestioneFattureTipologia = gestioneFattureReport.NonFatturatePerReport(tipologia, request.Anno, request.Mese);

                        reports.Add($"Lista {tipologia} {year} {month}", fatture!.ReportFattureRel(fattureSospese, relNonFirmate, gestioneFattureTipologia, request.Mese.GetMonth(), tipologia));
                        // TODO: "Fatture Posicipate {tipologia}" sheet dedicato => [vwReportFatturePosticipate]
                    }
                    break;
                case TipologiaFattura.ANTICIPO:
                    var commesse = await handler.Send(request.Mapv3(authInfo));
                    if (commesse.IsNotEmpty())
                    {
                        // PF-984: sheet "Non Fatturate {mese}" anche per l'anticipo, come per i saldi
                        var gestioneFattureTipologia = gestioneFattureReport.NonFatturatePerReport(tipologia, request.Anno, request.Mese);
                        reports.Add($"Lista ANTICIPO {year} {month}", commesse!.ReportFattureModuloCommessa(request.Mese.GetMonth(), gestioneFattureTipologia));
                    }
                    break;
                case TipologiaFattura.ACCONTO:
                    var acconto = await handler.Send(request.Mapv4(authInfo));
                    if (acconto.IsNotEmpty())
                    {
                        // PF-984: sheet "Non Fatturate {mese}" anche per l'acconto, come per i saldi
                        var gestioneFattureTipologia = gestioneFattureReport.NonFatturatePerReport(tipologia, request.Anno, request.Mese);
                        reports.Add($"Lista ACCONTO {year} {month}", acconto!.ReportFattureAcconto(request.Mese.GetMonth(), gestioneFattureTipologia));
                    }
                    break;
                default:
                    break;
            }
        }
        return reports;
    }

    public static async Task<Dictionary<string, byte[]>> ReportFattureSospese(this FatturaSospeseRicercaRequest request, IMediator handler, AuthenticationInfo authInfo)
    {
        Dictionary<string, byte[]> reports = [];

        var tipologie = request.TipologiaFattura;
        if (tipologie.IsNullNotAny())
        {
            tipologie = (await handler.Send(new FattureSospeseTipologiaAnniMeseQuery(authInfo)
            {
                Anno = request.Anno!,
                Mese = request.Mese!
            }))?.ToArray();
        }

        if (tipologie.IsNullNotAny())
            return reports;

        foreach (var tipologia in tipologie!)
        {
            var month = request.Mese.GetMonth();
            var year = request.Anno;

            switch (tipologia)
            {
                case TipologiaFattura.PRIMOSALDO:
                    var fatture = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                    var fattureSospeseDettaglio = await handler.Send(request.Map(authInfo));
                    
                    if (fatture.IsNotEmpty() && fattureSospeseDettaglio != null && fattureSospeseDettaglio.Count > 0)
                        reports.Add($"Lista Sospese {tipologia} {year} {month}", fatture!.ReportFattureSospeseRel(fattureSospeseDettaglio!, month, tipologia));
                    break;
                case TipologiaFattura.SECONDOSALDO:
                    fatture = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                    if (fatture.IsNotEmpty())
                        reports.Add($"Lista Sospese {tipologia} {year} {month}", fatture!.ReportFattureSospeseRel(request.Mese.GetMonth(), tipologia));
                    break;
                case TipologiaFattura.VAR_SEMESTRALE:
                    fatture = await handler.Send(request.MapSospesev2(authInfo, tipologia));
                    if (fatture.IsNotEmpty())
                        reports.Add($"Lista Sospese {tipologia} {year} {month}", fatture!.ReportFattureSospeseRel(request.Mese.GetMonth(), tipologia));
                    break;
                case TipologiaFattura.ANTICIPO:
                    var commesse = await handler.Send(request.Mapv3(authInfo));
                    if (commesse.IsNotEmpty())
                        reports.Add($"Lista Sospese ANTICIPO {year} {month}", commesse!.ReportFattureSospeseModuloCommessa(request.Mese.GetMonth()));
                    break;
                case TipologiaFattura.ACCONTO:
                    var acconto = await handler.Send(request.Mapv4(authInfo));
                    if (acconto.IsNotEmpty())
                        reports.Add($"Lista Sospese ACCONTO {year} {month}", acconto!.ReportFattureSospeseAcconto(request.Mese.GetMonth()));
                    break;
                default:
                    break;
            }
        }

        return reports;
    }


    public static async Task<Dictionary<string, byte[]>> ReportNonInviate(this NonFatturateRicercaRequest request, IMediator handler, AuthenticationInfo authInfo)
    {
        Dictionary<string, byte[]> reports = [];

        var anniMesiTipologia = (await handler.Send(new NonFatturateTipologiaQueryRicerca(authInfo)
        {
            TipologiaFattura = request.TipologiaFattura,
            Inviata = request.Inviata
        }))!;

        Dictionary<string, List<List<FattureRelExcelDto>>> dictFatture = new();
        Dictionary<string, List<List<FattureRelSospeseExcelDto>>> dictFattureSospese = new();
        Dictionary<string, List<List<FattureAccontoExcelDto>>> dictAcconto = new(); 
        Dictionary<string, List<List<FattureCommessaExcelDto>>> dictAnticipo = new();

        var relNonFirmate = await handler.Send(new RelNonFatturateQuery(authInfo));

        foreach (var amt in anniMesiTipologia!)
        {
            switch (amt.TipologiaFattura)
            {
                case TipologiaFattura.PRIMOSALDO:
                case TipologiaFattura.SECONDOSALDO:
                case TipologiaFattura.VAR_SEMESTRALE:
                case TipologiaFattura.SEMESTRALE_SOSPESI:
                    var fatture = await handler.Send(new FattureRelExcelQuery(authInfo)
                    {
                        Anno = amt.Anno,
                        Mese = amt.Mese,
                        TipologiaFattura = amt.TipologiaFattura,
                        FatturaInviata = request.Inviata
                    })!;

                    if (fatture == null)
                        continue;

                    // Materializzo subito (single-use safety) preservando gli slot
                    var fattureMat = fatture.Select(f => f?.ToList() ?? new List<FattureRelExcelDto>()).ToList();

                    if (fattureMat.Sum(s => s.Count) == 0)
                        continue;

                    if (!dictFatture.TryGetValue(amt.TipologiaFattura!, out var listaSlot))
                    {
                        // prima volta: copio direttamente la struttura
                        dictFatture[amt.TipologiaFattura!] = fattureMat;
                    }
                    else
                    {
                        // chiave già presente: faccio merge slot per slot
                        for (int i = 0; i < fattureMat.Count; i++)
                        {
                            if (i < listaSlot.Count)
                                listaSlot[i].AddRange(fattureMat[i]);
                            else
                                listaSlot.Add(fattureMat[i]); // nuovo slot non visto prima
                        }
                    }

                    var fattureSospese = await handler.Send(new FattureSospeseRelExcelQuery(authInfo)
                    {
                        Anno = amt.Anno,
                        Mese = amt.Mese,
                        TipologiaFattura = amt.TipologiaFattura,
                        FatturaInviata = request.Inviata
                    });

                    if (fattureSospese == null)
                        break;

                    // Preservo gli slot anche per le sospese
                    var sospeseMat = fattureSospese
                        .Select(f => f?.ToList() ?? new List<FattureRelSospeseExcelDto>())
                        .ToList();

                    if (sospeseMat.Sum(s => s.Count) == 0)
                        break;

                    if (!dictFattureSospese.TryGetValue(amt.TipologiaFattura!, out var listaSlotSospese))
                    {
                        dictFattureSospese[amt.TipologiaFattura!] = sospeseMat;
                    }
                    else
                    {
                        for (int i = 0; i < sospeseMat.Count; i++)
                        {
                            if (i < listaSlotSospese.Count)
                                listaSlotSospese[i].AddRange(sospeseMat[i]);
                            else
                                listaSlotSospese.Add(sospeseMat[i]);
                        }
                    }

                    //foreach (var kvp in dictFatture)
                    //{
                    //    var tipologia = kvp.Key;
                    //    var fattureSlot = kvp.Value; // List<List<FattureRelExcelDto>>

                    //    if (fattureSlot == null || fattureSlot.Count == 0)
                    //        continue;

                    //    // Appiattisco SOLO per ricavare le coppie (Anno, Mese) distinte:
                    //    // la struttura "a slot" resta intatta in dictFatture.
                    //    var perAnnoMese = fattureSlot
                    //        .SelectMany(slot => slot)
                    //        .Where(x => x.Anno.HasValue && x.Mese.HasValue)
                    //        .GroupBy(x => new { Anno = x.Anno!.Value, Mese = x.Mese!.Value })
                    //        .OrderBy(g => g.Key.Anno).ThenBy(g => g.Key.Mese);

                    //    foreach (var gruppo in perAnnoMese)
                    //    {
                    //        var anno = gruppo.Key.Anno;
                    //        var mese = gruppo.Key.Mese;

                    //        var fattureSospese = await handler.Send(new FattureSospeseRelExcelQuery(authInfo)
                    //        {
                    //            Anno = anno,
                    //            Mese = mese,
                    //            TipologiaFattura = tipologia,
                    //            FatturaInviata = request.Inviata
                    //        });

                    //        if (fattureSospese == null)
                    //            break;

                    //        // Preservo gli slot anche per le sospese
                    //        var sospeseMat = fattureSospese
                    //            .Select(f => f?.ToList() ?? new List<FattureRelExcelDto>())
                    //            .ToList();

                    //        if (sospeseMat.Sum(s => s.Count) == 0)
                    //            break;

                    //        if (!dictFattureSospese.TryGetValue(tipologia, out var listaSlotSospese))
                    //        {
                    //            dictFattureSospese[tipologia] = sospeseMat;
                    //        }
                    //        else
                    //        {
                    //            for (int i = 0; i < sospeseMat.Count; i++)
                    //            {
                    //                if (i < listaSlotSospese.Count)
                    //                    listaSlotSospese[i].AddRange(sospeseMat[i]);
                    //                else
                    //                    listaSlotSospese.Add(sospeseMat[i]);
                    //            }
                    //        }
                    //    }
                    //}
                    break;
                case TipologiaFattura.ANTICIPO:
                var fattureAnticipo = await handler.Send(new FattureCommessaExcelQuery(authInfo)
                {
                    Anno = amt.Anno,
                    Mese = amt.Mese,
                    FatturaInviata = request.Inviata
                });

                if (fattureAnticipo == null)
                    continue;

                    var anticipoMat = fattureAnticipo
                        .Select(f => f?.ToList() ?? new List<FattureCommessaExcelDto>())
                        .ToList();

                    if (anticipoMat.Sum(s => s.Count) == 0)
                        continue;

                    if (!dictAnticipo.TryGetValue(amt.TipologiaFattura!, out var listaSlotAnt))
                    {
                        dictAnticipo[amt.TipologiaFattura!] = anticipoMat;
                    }
                    else
                    {
                        for (int i = 0; i < anticipoMat.Count; i++)
                        {
                            if (i < listaSlotAnt.Count)
                                listaSlotAnt[i].AddRange(anticipoMat[i]);
                            else
                                listaSlotAnt.Add(anticipoMat[i]);
                        }
                    }
                    break;
            case TipologiaFattura.ACCONTO:
                var fattureAcconto = await handler.Send(new FattureAccontoExcelQuery(authInfo)
                {
                    Anno = amt.Anno,
                    Mese = amt.Mese,
                    FatturaInviata = request.Inviata
                });

                    if (fattureAcconto == null)
                        continue;

                    var accontoMat = fattureAcconto
                        .Select(f => f?.ToList() ?? new List<FattureAccontoExcelDto>())
                        .ToList();

                    if (accontoMat.Sum(s => s.Count) == 0)
                        continue;

                    if (!dictAcconto.TryGetValue(amt.TipologiaFattura!, out var listaSlotAcc))
                    {
                        dictAcconto[amt.TipologiaFattura!] = accontoMat;
                    }
                    else
                    {
                        for (int i = 0; i < accontoMat.Count; i++)
                        {
                            if (i < listaSlotAcc.Count)
                                listaSlotAcc[i].AddRange(accontoMat[i]);
                            else
                                listaSlotAcc.Add(accontoMat[i]);
                        }
                    }
                break;
                // per anticipo e acconto non esistono le sospese, quindi non ha senso includerli nel report "non fatturate"
            default:
                break;
            }
        }

        var gestioneFattureReport = await handler.Send(new GestioneFattureReportQuery(authInfo));

        foreach (var kvp in dictFatture)
        {
            var tipologia = kvp.Key;
            var fattureSlot = kvp.Value;  // List<List<FattureRelExcelDto>>

            // Conversione a List<IEnumerable<...>> richiesta dalla firma di ReportFattureRel
            var fattureForReport = fattureSlot
                .Select(s => (IEnumerable<FattureRelExcelDto>)s)
                .ToList();

            List<IEnumerable<FattureRelSospeseExcelDto>>? sospeseForReport = null;
            if (dictFattureSospese.TryGetValue(tipologia, out var sospeseSlot))
            {
                sospeseForReport = sospeseSlot
                    .Select(s => (IEnumerable<FattureRelSospeseExcelDto>)s)
                    .ToList();
            }

            var relNonFirmateTipologia = relNonFirmate?
                .Where(x => x.TipologiaFattura == tipologia)
                .ToList();

            var gestioneFattureTipologia = gestioneFattureReport?.Where(x => x.TipologiaFattura == tipologia).MapExport();

            reports.Add(
                $"Lista {tipologia}",
                fattureForReport.ReportFattureRel(sospeseForReport, relNonFirmateTipologia, gestioneFattureTipologia, "", tipologia));
        }

        foreach (var kvp in dictAnticipo)
        {
            var tipologia = kvp.Key;
            var commesseSlot = kvp.Value; // List<List<FattureCommessaExcelDto>>

            var commesseForReport = commesseSlot
                .Select(s => (IEnumerable<FattureCommessaExcelDto>)s)
                .ToList();

            // PF-984: stesso sheet "Non Fatturate" dei saldi
            var gestioneFattureTipologia = gestioneFattureReport?.Where(x => x.TipologiaFattura == tipologia).MapExport();

            reports.Add(
                $"Lista {tipologia}",
                commesseForReport.ReportFattureModuloCommessa("", gestioneFattureTipologia));
        }

        foreach (var kvp in dictAcconto)
        {
            var tipologia = kvp.Key;
            var accontoSlot = kvp.Value; // List<List<FattureAccontoExcelDto>>

            var accontoForReport = accontoSlot
                .Select(s => (IEnumerable<FattureAccontoExcelDto>)s)
                .ToList();

            // PF-984: stesso sheet "Non Fatturate" dei saldi
            var gestioneFattureTipologia = gestioneFattureReport?.Where(x => x.TipologiaFattura == tipologia).MapExport();

            reports.Add(
                $"Lista {tipologia}",
                accontoForReport.ReportFattureSospeseAcconto("", gestioneFattureTipologia));
        }

        return reports;
    }

    public static bool IsNotEmpty<T>(this List<IEnumerable<T>>? model)
    {
        if (model == null)
            return false;
        if (model.Count == 0)
            return false;
        var count = 0;
        foreach (var item in model)
            count += item.Count();

        if (count == 0)
            return false;
        return true;
    }

    /// <summary>
    /// Valore di <c>Stato</c> (cioè <c>gf.Azione</c> di <c>be.vwGestioneFattureReport</c>) di una fattura eliminata
    /// dalla pagina Gestione Fatture. L'altro valore possibile nello sheet è <c>POSTICIPATA</c>.
    /// </summary>
    internal const string AzioneEliminata = "ELIMINATA";

    /// <summary>
    /// PF-753: righe dello sheet "Non Fatturate" per il report di una tipologia e di un periodo. Le posticipate
    /// restano tutte, di qualunque periodo; le eliminate solo quelle del mese di competenza del report
    /// (<c>Anno</c>/<c>Mese</c> della vista sono il periodo di riferimento della fattura in Gestione Fatture).
    /// </summary>
    /// <param name="righe">Righe di <c>be.vwGestioneFattureReport</c>, di tutte le tipologie; <c>null</c> se la query non ha restituito nulla.</param>
    /// <param name="tipologia">Tipologia del report (es. <c>PRIMO SALDO</c>, <c>ANTICIPO</c>).</param>
    /// <param name="anno">Anno del report.</param>
    /// <param name="mese">Mese del report.</param>
    /// <returns>Righe pronte per l'export, oppure <c>null</c> se <paramref name="righe"/> è <c>null</c>.
    /// Una sequenza vuota fa sì che lo sheet non venga prodotto.</returns>
    /// <remarks>
    /// Il confronto sullo stato ignora maiuscole e spazi: il dato è testuale e un valore come <c>" eliminata "</c>
    /// non deve sfuggire al filtro. Uno stato <c>null</c> o diverso da ELIMINATA è trattato come posticipata
    /// (entra sempre), come prima del PF-753. Il report delle non inviate non passa da qui: non ha un mese, e lì
    /// le eliminate entrano tutte (confermato dal prodotto il 20/11/2026).
    /// </remarks>
    internal static IEnumerable<GestioneFattureReportExcelDto>? NonFatturatePerReport(this IEnumerable<GestioneFattureReportDto>? righe, string tipologia, int? anno, int? mese)
        => righe?
            // Solo la tipologia del report: ogni report ha il proprio sheet "Non Fatturate".
            .Where(x => x.TipologiaFattura == tipologia)
            // Posticipate (e stati diversi da ELIMINATA): sempre; eliminate: solo del periodo del report.
            .Where(x => !string.Equals(x.Stato?.Trim(), AzioneEliminata, StringComparison.OrdinalIgnoreCase)
                     || (x.Anno == anno && x.Mese == mese))
            .MapExport();

    // PF-984: sheet "Non Fatturate {mese}" (posticipate + eliminate) per anticipo e acconto. Senza mese,
    // come nel report delle non inviate, il nome resta "Non Fatturate" come per i saldi.
    private static void AddNonFatturate(this DataSet dataSet, IEnumerable<GestioneFattureReportExcelDto>? gestioneFatture, string month, bool conStorni = true)
    {
        if (gestioneFatture is not null && gestioneFatture.Any())
            dataSet.Tables.Add(gestioneFatture.NonFatturateTable($"Non Fatturate {month}".Trim(), conStorni));
    }

    /// <summary>
    /// PF-1029: indice (base 0) della prima colonna sommata nello sheet "Non Fatturate": "Totale Notifiche
    /// Analogiche" (Order 11 di <see cref="GestioneFattureReportExcelDto"/>). Le colonne prima sono testo, il numero
    /// fattura (long, non sommato), Anno e Mese, che non vanno sommati.
    /// </summary>
    internal const int NonFatturateStartToSum = 10;

    /// <summary>Colonne di storno dello sheet "Non Fatturate", tolte nel report ANTICIPO.</summary>
    internal static readonly string[] ColonneStorno =
    [
        nameof(GestioneFattureReportExcelDto.StornoAnticipoAnalogico),
        nameof(GestioneFattureReportExcelDto.StornoAnticipoDigitale),
        nameof(GestioneFattureReportExcelDto.StornoAccontoAnalogico),
        nameof(GestioneFattureReportExcelDto.StornoAccontoDigitale),
    ];

    /// <summary>PF-1029: prima colonna sommata nello sheet "Quadrature Reg Esecuzione": la stessa del download di
    /// quadratura (default 6 di <c>FillOneSheetWithTotalsRel</c>), così i due file hanno gli stessi totali.</summary>
    internal const int QuadratureStartToSum = 6;

    /// <summary>
    /// PF-1029: totali (SUBTOTAL) di una tabella di <see cref="RelNonFatturataDto"/>: imponibile e ivato. Anno e Mese no.
    /// Usata dallo sheet "Reg. Esec. PAC non firmate" dei saldi e dal report "Reg Esecuzioni non fatturate".
    /// </summary>
    public static DataTable AddTotaliRelNonFatturate(this DataTable table)
        => table.AddTotali(nameof(RelNonFatturataDto.Totale), nameof(RelNonFatturataDto.TotaleIva));

    /// <summary>PF-1029: Excel del report "Reg Esecuzioni non fatturate" (<c>api/rel/pagopa/nonfatturate</c>): Legenda e
    /// foglio dati con i totali.</summary>
    public static DataSet ReportRelNonFatturate(this IEnumerable<RelNonFatturataDto> rel)
    {
        var dataSet = new DataSet().AddLegenda(ReportLegende.RelNonFatturate, null);
        dataSet.Tables.Add(rel.FillOneTable(ReportLegende.SheetRelNonFatturate).AddTotaliRelNonFatturate());
        return dataSet;
    }

    /// <summary>
    /// PF-1029: Excel del report Andamento Credito Sospeso: Legenda e foglio dati con i totali (SUBTOTAL) sul solo
    /// "Imponibile Fattura €". "Credito Cumulato €" è un saldo progressivo per ente: sommarlo non ha significato.
    /// Anno, Mese e numero fattura no.
    /// </summary>
    public static DataSet ReportAndamentoCreditoSospeso(this IEnumerable<ReportAndamentoCreditoSospesoExcelDto> righe)
    {
        var dataSet = new DataSet().AddLegenda(ReportLegende.AndamentoCreditoSospeso, null);
        dataSet.Tables.Add(righe.FillOneTable(ReportLegende.SheetAndamentoCreditoSospeso)
            .AddTotali(nameof(ReportAndamentoCreditoSospesoExcelDto.ImponibileFattura)));
        return dataSet;
    }

    /// <summary>
    /// PF-1029: Excel del report Quadrature Regolare Esecuzione (<c>api/rel/pagopa/quadratura/ricerca</c>): Legenda e
    /// foglio dati con i totali, sulle stesse colonne dello sheet di quadratura del report PRIMO SALDO.
    /// </summary>
    public static DataSet ReportQuadratureRel(this IEnumerable<RelQuadraturaDto> quadratura)
    {
        var dataSet = new DataSet().AddLegenda(ReportLegende.QuadratureRel, null);
        dataSet.Tables.Add(quadratura.FillTableWithTotalsRel(QuadratureStartToSum, ReportLegende.SheetQuadratureRel));
        return dataSet;
    }

    /// <summary>
    /// PF-753: tabella dello sheet "Non Fatturate", con le colonne ridimensionate sul contenuto invece che sulla
    /// sola intestazione (ragione sociale, id ente e note restano leggibili senza allargarle a mano). Va usata in
    /// tutti i punti che producono lo sheet, così la resa è la stessa in ogni report.
    /// </summary>
    /// <param name="gestioneFatture">Righe già filtrate (v. <see cref="NonFatturatePerReport"/>).</param>
    /// <param name="nome">Nome del foglio, es. <c>Non Fatturate</c> o <c>Non Fatturate FEBBRAIO</c>.</param>
    /// <remarks>PF-1029: con la riga "Totali:" (formule SUBTOTAL), sommata dalla colonna
    /// <see cref="NonFatturateStartToSum"/> in poi, cioè dai totali notifiche e importi: Anno e Mese restano fuori.</remarks>
    internal static DataTable NonFatturateTable(this IEnumerable<GestioneFattureReportExcelDto> gestioneFatture, string nome, bool conStorni = true)
    {
        var table = gestioneFatture.FillTableWithTotalsRel(NonFatturateStartToSum, nome);
        // Nel report ANTICIPO gli storni non hanno senso (e' l'anticipo a essere stornato): via le colonne.
        // Le colonne si chiamano come le proprieta' del DTO; la riga Totali resta allineata perche' e' per colonna.
        if (!conStorni)
            foreach (var colonna in ColonneStorno)
                table.Columns.Remove(colonna);
        table.ExtendedProperties[ExcelExtensions.AutoFitProperty] = true;
        return table;
    }

    // PF-753: dei sei gruppi restituiti da FattureCommessaExcelQuery restano nel report solo 0 (Com.),
    // 3 (Com. fatt.) e 4 (Com. non fatt.). Gli sheet "Com. stimate", "Com. stimate fatt." e
    // "Com. eliminate fatt." (gruppi 1, 2 e 5) non vengono più prodotti.
    public static byte[] ReportFattureModuloCommessa(this List<IEnumerable<FattureCommessaExcelDto>> commesse, string month, IEnumerable<GestioneFattureReportExcelDto>? gestioneFatture = null)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.Anticipo, month);
        for (var i = 0; i < commesse.Count; i++)
        {
            if (i == 0)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. {month}"));
            else if (i == 3)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. fatt. {month}"));
            else if (i == 4)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. non fatt. {month}"));
        }
        dataSet.AddNonFatturate(gestioneFatture, month, conStorni: false);

        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    // PF-753: come per l'anticipo emesso, la legenda dell'anticipo sospeso prevede solo "Com. Sospese",
    // "Com. fatt. Sospese" e "Com. non fatt. Sosp." (gruppi 0, 3 e 4): stimate ed eliminate non più prodotte.
    public static byte[] ReportFattureSospeseModuloCommessa(this List<IEnumerable<FattureCommessaExcelDto>> commesse, string month)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.AnticipoSospeso, month);
        for (var i = 0; i < commesse.Count; i++)
        {
            if (i == 0)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. Sospese {month}"));
            else if (i == 3)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. fatt. Sospese {month}"));
            else if (i == 4)
                dataSet.Tables.Add(commesse[i]!.FillTableWithTotalsRel(0, $"Com. non fatt. Sosp. {month}"));
        }

        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    public static byte[] ReportFattureAcconto(this List<IEnumerable<FattureAccontoExcelDto>> commesse, string month, IEnumerable<GestioneFattureReportExcelDto>? gestioneFatture = null)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.Acconto, month);
        for (var i = 0; i < commesse.Count; i++)
        {
            var fattureNONzero = commesse[i].Where(x => x.TotaleFattura != 0);
            if (!fattureNONzero.IsNullNotAny())
                dataSet.Tables.Add(fattureNONzero!.FillTableWithTotalsRel(0, $"Acconto {month}"));
            var fatturezero = commesse[i].Where(x => x.TotaleFattura == 0);
            if (!fatturezero.IsNullNotAny())
                dataSet.Tables.Add(fatturezero!.FillTableWithTotalsRel(0, $"Acconto a zero {month}"));
        }
        dataSet.AddNonFatturate(gestioneFatture, month);
        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    public static byte[] ReportFattureSospeseAcconto(this List<IEnumerable<FattureAccontoExcelDto>> commesse, string month, IEnumerable<GestioneFattureReportExcelDto>? gestioneFatture = null)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.AccontoSospeso, month);
        for (var i = 0; i < commesse.Count; i++)
        {
            var fattureNONzero = commesse[i].Where(x => x.TotaleFattura != 0);
            if (!fattureNONzero.IsNullNotAny())
                dataSet.Tables.Add(fattureNONzero!.FillTableWithTotalsRel(0, $"Acconto Sospesi {month}"));
            var fatturezero = commesse[i].Where(x => x.TotaleFattura == 0);
            if (!fatturezero.IsNullNotAny())
                dataSet.Tables.Add(fatturezero!.FillTableWithTotalsRel(0, $"Acconto a zero Sosp. {month}"));
        }
        dataSet.AddNonFatturate(gestioneFatture, month);
        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    /// <param name="quadrature">PF-1029: righe dello sheet "Quadrature Reg Esecuzione". Le passa solo il report
    /// PRIMO SALDO per periodo; <c>null</c> (saldi diversi, report delle non inviate) = legenda e fogli come prima.
    /// Una sequenza vuota sceglie la legenda del primo saldo ma non produce lo sheet.</param>
    public static byte[] ReportFattureRel(this List<IEnumerable<FattureRelExcelDto>> fatture, List<IEnumerable<FattureRelSospeseExcelDto>>? fattureSospese, IEnumerable<RelNonFatturataDto>? relNonFirmate, IEnumerable<GestioneFattureReportExcelDto>? gestioneFatture, string month, string tipologia, IEnumerable<RelQuadraturaDto>? quadrature = null)
    {
        DataSet? dataSet = new DataSet().AddLegenda(quadrature is null ? ReportLegende.FattureEmesse : ReportLegende.FattureEmessePrimoSaldo, month);
        for (var i = 0; i < fatture.Count; i++)
        {
            if (i == 0)
            {
                dataSet.Tables.Add(fatture[i]!.FillTableWithTotalsRel(9, $"Regolari Esecuzioni {month}"));
                var pacNonFirmate = relNonFirmate!
                    .Where(x => x.TipoContratto != null
                             && x.TipoContratto.Contains("PAC", StringComparison.InvariantCultureIgnoreCase));
                             //&& x.Caricata != 1); // esclusione REL PAC non firmate non più necessaria. 2026-10-13
                //if (!pacNonFirmate.IsNullNotAny())
                    dataSet.Tables.Add(pacNonFirmate!.FillOneTable($"Reg. Esec. PAC non firmate").AddTotaliRelNonFatturate());

                // PF-1029: subito dopo le REL, nello stesso ordine della legenda; totali come nel report di quadratura.
                if (quadrature is not null && quadrature.Any())
                    dataSet.Tables.Add(quadrature.FillTableWithTotalsRel(QuadratureStartToSum, ReportLegende.SheetQuadratureRel));
            }
            else if (i == 1)
            {
                var fattureNONzero = fatture[i].Where(x => x.TotaleFatturaImponibile != 0);
                dataSet.Tables.Add(fattureNONzero!.FillTableWithTotalsRel(9, $"Enti Fatt. {month}"));
                var fatturezero = fatture[i].Where(x => x.TotaleFatturaImponibile == 0);
                if (!fatturezero.IsNullNotAny())
                    dataSet.Tables.Add(fatturezero!.FillTableWithTotalsRel(9, $"Enti Fatt. a Zero {month}"));

                var entiFattSospesi = fattureSospese != null && fattureSospese.Count > 1 ? fattureSospese[1] : null;
                if (entiFattSospesi != null)
                {
                    var entiFattSospesiNonZero = entiFattSospesi.Where(x => x.TotaleFatturaImponibile != 0);
                    if (!entiFattSospesiNonZero.IsNullNotAny())
                        dataSet.Tables.Add(entiFattSospesiNonZero!.FillTableWithTotalsRel(9, $"Enti Fatt. {month} Sospesi"));
                }
            }
        }

        // Sheet "Non Fatturate" (posticipate + eliminate): dipende SOLO dai dati, non dal numero di
        // gruppi in 'fatture'. Prima era nel ramo else del loop (indice >= 2), quindi compariva solo
        // con >= 3 gruppi e spariva silenziosamente con meno. Spostato fuori dal loop.
        if (gestioneFatture is not null && gestioneFatture.Any())
            dataSet.Tables.Add(gestioneFatture.NonFatturateTable("Non Fatturate"));

        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    public static byte[] ReportFattureSospeseRel(this List<IEnumerable<FattureRelSospeseExcelDto>> fatture, string month, string tipologia)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.FattureSospese, month);
        for (var i = 0; i < fatture.Count; i++)
        {
            if (i == 0)
                dataSet.Tables.Add(fatture[i]!.FillTableWithTotalsRel(9, $"Reg. Esec. Sospese {month}"));
            else if (i == 1)
            {
                var fattureNONzero = fatture[i].Where(x => x.TotaleFatturaImponibile != 0);
                dataSet.Tables.Add(fattureNONzero!.FillTableWithTotalsRel(9, $"Enti Fatt. Sospese {month}"));
                var fatturezero = fatture[i].Where(x => x.TotaleFatturaImponibile == 0);
                if (!fatturezero.IsNullNotAny())
                    dataSet.Tables.Add(fatturezero!.FillTableWithTotalsRel(9, $"Fatt. a Zero Sosp. {month}"));
            }
            //else
            //    dataSet.Tables.Add(fatture[i]!.FillTableWithTotalsRel(9, $"Note di Credito Sosp. {month}"));
        }

        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    public static byte[] ReportFattureSospeseRel(this List<IEnumerable<FattureRelSospeseExcelDto>> fatture, FattureListaDto fattureSospeseDettaglio, string month, string tipologia)
    {
        DataSet? dataSet = new DataSet().AddLegenda(ReportLegende.FattureSospese, month);
        for (var i = 0; i < fatture.Count; i++)
        {
            if (i == 0)
                dataSet.Tables.Add(fatture[i]!.FillTableWithTotalsRel(9, $"Reg. Esec. Sospese {month}"));
            else if (i == 1)
            {
                var fattureNONzero = fatture[i].Where(x => x.TotaleFatturaImponibile != 0);
                dataSet.Tables.Add(fattureNONzero!.FillTableWithTotalsRel(9, $"Enti Fatt. Sospese {month}"));
                var fatturezero = fatture[i].Where(x => x.TotaleFatturaImponibile == 0);
                if (!fatturezero.IsNullNotAny())
                    dataSet.Tables.Add(fatturezero!.FillTableWithTotalsRel(9, $"Fatt. a Zero Sosp. {month}"));
            }
        }

        // aggiunta sheet: dettaglio fatture sospese
        // PF-1029: niente riga "Totali:" qui, di proposito. MapDettaglioFattSospese chiude ogni fattura con una riga
        // "totale:" che ripete la somma delle sue posizioni: un SUBTOTAL sull'intera colonna conterebbe ogni importo
        // due volte. Deciso il 23/11/2026 di lasciarlo senza totale di colonna (valutate e scartate: SUBTOTAL annidati
        // sulle righe "totale:" e SUMPRODUCT(SUBTOTAL(OFFSET)) che esclude quelle righe).
        dataSet.Tables.Add(fattureSospeseDettaglio.MapDettaglioFattSospese()!.FillOneTable($"Dett Fatt Sosp {month}"));

        using var memory = dataSet!.NormalizzaNomiSheet().ToExcel();
        return memory.ToArray();
    }

    public static (MessaggioCreateCommand, DocumentiStorageKey) Mapv2(this FatturaRicercaRequest req, AuthenticationInfo authInfo, string? contentType, string? contentLanguage)
    {
        var command = new MessaggioCreateCommand(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            Json = req.Serialize(),
            TipologiaDocumento = TipologiaDocumento.Fatturazione,
            ContentType = contentType,
            ContentLanguage = contentLanguage
        };

        var key = new DocumentiStorageKey(authInfo.IdEnte, authInfo.Id, TipologiaDocumento.Fatturazione, command.DataInserimento.Year, command.Hash);
        command.LinkDocumento = key.ToString();
        return (command, key);
    }

    public static FattureQueryRicerca Map(this FatturaRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureQueryRicerca(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = req.TipologiaFattura,
            Cancellata = req.Cancellata == null ? false : req.Cancellata.Value,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }

    public static FattureSospeseQueryRicerca Map(this FatturaSospeseRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureSospeseQueryRicerca(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = req.TipologiaFattura,
            DateFattura = req.DateFatture,
            Cancellata = req.Cancellata == null ? false : req.Cancellata.Value,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }

    public static FattureRiepilogoQueryRicerca Map(this FatturaRiepilogoRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureRiepilogoQueryRicerca(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti
        };
    }

    public static FattureRelExcelQuery Mapv2(this FatturaRicercaRequest req, AuthenticationInfo authInfo, string tipologiaFattura)
    {
        return new FattureRelExcelQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = tipologiaFattura,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }

    public static FattureSospeseRelExcelQuery MapSospesev2(this FatturaRicercaRequest req, AuthenticationInfo authInfo, string tipologiaFattura)
    {
        return new FattureSospeseRelExcelQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            TipologiaFattura = tipologiaFattura,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }

    public static FattureCommessaExcelQuery Mapv3(this FatturaRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureCommessaExcelQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }

    public static FattureAccontoExcelQuery Mapv4(this FatturaRicercaRequest req, AuthenticationInfo authInfo)
    {
        return new FattureAccontoExcelQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            IdEnti = req.IdEnti,
            FkIdTipoContratto = req.IdTipoContratto,
            FatturaInviata = req.Inviata
        };
    }
    public static ReportAndamentoCreditoSospesoQuery Map(this ReportAndamentoCreditoSospesoRequest req, AuthenticationInfo authInfo)
    {
        return new ReportAndamentoCreditoSospesoQuery(authInfo)
        {
            Anno = req.Anno,
            Mese = req.Mese,
            TipologiaFattura = req.TipologiaFattura
        };
    }

    public static IEnumerable<FattureExcel> Map(this FattureListaDto model)
    {
        var result = new List<FattureExcel>();
        foreach (var item in model)
        {
            foreach (var pos in item.fattura!.Posizioni!)
            {
                result.Add(new FattureExcel()
                {
                    Numero = item.fattura!.Numero,
                    Posizione = pos.CodiceMateriale,
                    Totale =  (decimal?)pos.Imponibile,
                    PeriodoRiferimento = pos.PeriodoRiferimento
                });
            }
            result.Add(new FattureExcel()
            {
                Causale = item.fattura!.Causale,
                DataFattura = item.fattura!.DataFattura,
                Divisa = item.fattura!.Divisa,
                IdContratto = item.fattura!.IdContratto,
                Numero = item.fattura!.Numero,
                IstitutioID = item.fattura.IstitutioID,
                MetodoPagamento = item.fattura.MetodoPagamento,
                OnboardingTokenID = item.fattura.OnboardingTokenID,
                Prodotto = item.fattura.Prodotto,
                RagioneSociale = item.fattura.RagioneSociale,
                TipologiaFattura = item.fattura.TipologiaFattura,
                TipoContratto = item.fattura.TipoContratto,
                Totale = item.fattura.Totale,
                Identificativo = item.fattura.Identificativo,
                Sollecito = item.fattura.Sollecito,
                Split = item.fattura.Split,
                TipoDocumento = item.fattura.TipoDocumento,
                Posizione = "totale:",
            });

            result.Add(new FattureExcel());
        }
        return result;
    }

    public static IEnumerable<FattureExcel> MapDettaglioFattSospese(this FattureListaDto model)
    {
        var result = new List<FattureExcel>();
        foreach (var item in model)
        {
            foreach (var pos in item.fattura!.Posizioni!)
            {
                result.Add(new FattureExcel()
                {
                    Numero = item.fattura!.Numero,
                    Posizione = pos.CodiceMateriale,
                    Totale = (decimal?)pos.Imponibile,
                    PeriodoRiferimento = pos.PeriodoRiferimento,

                    Causale = item.fattura!.Causale,
                    DataFattura = item.fattura!.DataFattura,
                    Divisa = item.fattura!.Divisa,
                    IdContratto = item.fattura!.IdContratto,
                    IstitutioID = item.fattura.IstitutioID,
                    MetodoPagamento = item.fattura.MetodoPagamento,
                    OnboardingTokenID = item.fattura.OnboardingTokenID,
                    Prodotto = item.fattura.Prodotto,
                    RagioneSociale = item.fattura.RagioneSociale,
                    TipologiaFattura = item.fattura.TipologiaFattura,
                    TipoContratto = item.fattura.TipoContratto,
                    Identificativo = item.fattura.Identificativo,
                    Sollecito = item.fattura.Sollecito,
                    Split = item.fattura.Split,
                    TipoDocumento = item.fattura.TipoDocumento,

                });
            }
            result.Add(new FattureExcel()
            {
                Causale = item.fattura!.Causale,
                DataFattura = item.fattura!.DataFattura,
                Divisa = item.fattura!.Divisa,
                IdContratto = item.fattura!.IdContratto,
                Numero = item.fattura!.Numero,
                IstitutioID = item.fattura.IstitutioID,
                MetodoPagamento = item.fattura.MetodoPagamento,
                OnboardingTokenID = item.fattura.OnboardingTokenID,
                Prodotto = item.fattura.Prodotto,
                RagioneSociale = item.fattura.RagioneSociale,
                TipologiaFattura = item.fattura.TipologiaFattura,
                TipoContratto = item.fattura.TipoContratto,
                Totale = item.fattura.Totale,
                Identificativo = item.fattura.Identificativo,
                Sollecito = item.fattura.Sollecito,
                Split = item.fattura.Split,
                TipoDocumento = item.fattura.TipoDocumento,
                Posizione = "totale:",
            });

        }
        return result;
    }

    public static byte[] CreateZip(this
    Dictionary<string, byte[]> reports,
    ILogger<FattureModule> logger,
    string extension = ".xlsx")
    {
        byte[] zipBytes;
        using var memoryStreamZip = reports.CreateMemoryStreamZip(logger);
        {
            zipBytes = memoryStreamZip.ToArray();
            memoryStreamZip.Flush();
        }
        return zipBytes;
    }

    public static MemoryStream CreateMemoryStreamZip(this
        Dictionary<string, byte[]> reports,
        ILogger<FattureModule> logger,
        string extension = ".xlsx")
    {

        var memoryStreamZip = new MemoryStream();
        using var zipArchive = new ZipArchive(memoryStreamZip, ZipArchiveMode.Create, leaveOpen: true);
        {
            memoryStreamZip.Position = 0;
            foreach (var report in reports!)
            {
                try
                {
                    zipArchive.AddFile(report.Key + extension, report.Value);
                }
                catch
                {
                    var msg = $"Errore nel legger il file {report.Key}!";
                    logger.LogError(msg);
                }
            }
            zipArchive.Dispose();
        }
        return memoryStreamZip;
    }

    public static IEnumerable<ReportAndamentoCreditoSospesoExcelDto> MapExport(
    this IEnumerable<ReportAndamentoCreditoSospesoDto> dtos)
    {
        return dtos.Select(x => new ReportAndamentoCreditoSospesoExcelDto
        {
            IdEnte = x.IdEnte,
            RagioneSociale = x.RagioneSociale,
            IdContratto = x.IdContratto,
            TipoContratto = x.TipoContratto,
            TipologiaFattura = x.TipologiaFattura,
            NumFatturaSospesa = x.NumFatturaSospesa,
            TipoDocumento = x.TipoDocumento,
            DataFattura = x.DataFattura.ToString("dd/MM/yyyy"),
            Anno = x.Anno,
            Mese = x.Mese,
            ImponibileFattura = x.ImponibileFattura,
            CreditoCumulato = x.CreditoCumulato,
            RelNonFirmata = x.RelNonFirmata,
            TipoREL = x.TipoREL,
            AnnoREL = x.AnnoREL,
            MeseREL = x.MeseREL
        });
    }

    /// <summary>
    /// Segno degli storni nel foglio "Non Fatturate": negativo, come negli altri fogli del report. Un valore gia'
    /// negativo resta negativo (la vista puo' esporli con o senza segno), zero e NULL restano tali.
    /// </summary>
    internal static decimal? StornoInNegativo(decimal? imponibile) => imponibile is null or 0 ? imponibile : -Math.Abs(imponibile.Value);

    public static IEnumerable<GestioneFattureReportExcelDto> MapExport(this IEnumerable<GestioneFattureReportDto> dtos)
    {
        return dtos.Select(x => new GestioneFattureReportExcelDto
        {
            IdEnte = x.IdEnte,
            RagioneSociale = x.RagioneSociale,
            IdContratto = x.IdContratto,
            TipoContratto = x.TipoContratto,
            TipologiaFattura = x.TipologiaFattura,
            NumeroFattura = x.NumeroFattura,
            TipoDocumento = x.TipoDocumento,
            Anno = x.Anno,
            Mese = x.Mese,
            TotaleNotificheAnalogiche = x.TotaleNotificheAnalogiche,
            TotaleNotificheDigitali = x.TotaleNotificheDigitali,
            TotaleNotifiche = x.TotaleNotifiche,
            TotaleImponibileAnalogico = x.TotaleImponibileAnalogico,
            TotaleImponibileDigitale = x.TotaleImponibileDigitale,
            TotaleImponibile = x.TotaleImponibile,
            TotaleIvatoAnalogico = x.TotaleIvatoAnalogico,
            TotaleIvatoDigitale = x.TotaleIvatoDigitale,
            TotaleIvato = x.TotaleIvato,
            Firmata = x.Firmata,
            StornoAnticipoAnalogico = StornoInNegativo(x.StornoAnticipoAnalogico),
            StornoAnticipoDigitale = StornoInNegativo(x.StornoAnticipoDigitale),
            StornoAccontoAnalogico = StornoInNegativo(x.StornoAccontoAnalogico),
            StornoAccontoDigitale = StornoInNegativo(x.StornoAccontoDigitale),
            TotaleFatturaImponibile = x.TotaleFatturaImponibile,
            Stato = x.Stato,
            Note = FlattenNote(x.NoteJson)
        });
    }

    /// <summary>
    /// Separatore fra le occorrenze di nota dentro la cella Excel. Volutamente il solo '\n' e non
    /// CRLF: il parser XML normalizza comunque il CR, e con WrapText attivo Excel rende il LF come
    /// a-capo. Costante e non letterale sparso, cosi' i test possono asserire sullo stesso valore.
    /// </summary>
    public const string SeparatoreNote = "\n";

    private static readonly JsonSerializerOptions _noteJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Appiattisce lo storico note di cfg.GestioneFatture (JSON) in un'unica stringa multi-riga,
    /// una occorrenza per riga nel formato "yyyy-MM-dd HH:mm:ss testo" -- lo stesso di
    /// [be].[vwGestioneFattureDownload], cosi' le due esportazioni si leggono uguali.
    /// </summary>
    /// <remarks>
    /// Tolleranza voluta sulla forma del JSON, perche' i dati reali non sono omogenei:
    ///   - array di note (forma prodotta oggi dalla SP con JSON_MODIFY 'append');
    ///   - oggetto singolo (righe piu' vecchie, e il seed dei test);
    ///   - '[]' / null / stringa vuota -> nessuna nota, cella vuota.
    /// Se il JSON non e' parsabile si restituisce il testo grezzo invece di scartarlo: in un export
    /// perdere l'informazione e' peggio che mostrarla brutta. Non solleva mai: un dato sporco su una
    /// riga non deve far fallire l'intero report.
    /// </remarks>
    public static string? FlattenNote(string? noteJson)
    {
        if (string.IsNullOrWhiteSpace(noteJson))
            return null;

        List<NoteCommand?>? note;
        try
        {
            using var documento = JsonDocument.Parse(noteJson);
            note = documento.RootElement.ValueKind switch
            {
                JsonValueKind.Array => documento.RootElement.Deserialize<List<NoteCommand?>>(_noteJsonOptions),
                JsonValueKind.Object => [documento.RootElement.Deserialize<NoteCommand>(_noteJsonOptions)],
                JsonValueKind.Null => null,
                _ => null
            };
        }
        catch (JsonException)
        {
            return noteJson;
        }

        if (note == null)
            return null;

        var righe = note
            .Where(n => n != null)
            .OrderBy(n => n!.Data)
            .Select(n => $"{n!.Data:yyyy-MM-dd HH:mm:ss} {n.Testo}".TrimEnd())
            .ToList();

        return righe.Count == 0 ? null : string.Join(SeparatoreNote, righe);
    }

}
