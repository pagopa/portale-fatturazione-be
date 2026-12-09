/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Canone RTP applicato a ciascun contratto per mese (fascia, fisso, fee).
                         *** MOCK PF-1040 *** volumi fittizi scritti nella vista; gli importi sono ricavati
                         dal listino mock (vwRtpCanoni) solo per avere dati coerenti. Nella versione reale
                         il calcolo è di DATA e la vista legge il risultato.
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, report "Canoni RTP" (3 sheet per tipologia)
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpCanoniApplicati]
AS
WITH volumi AS (
    SELECT * FROM (VALUES
        -- contract_id, trx pagoPA anno precedente, RTP gestite nel mese
          ('RTP-PSP-01', 35000000, NULL)
        , ('RTP-PSP-02', 12000000, NULL)
        , ('RTP-PSP-03',   800000, NULL)
        , ('RTP-PSP-04',   300000, NULL)
        , ('RTP-ALT-01',     NULL, 80000)
        , ('RTP-ALT-02',     NULL, 150000)
        , ('RTP-ALT-03',     NULL, 120000)
        , ('RTP-CR-01',      NULL, NULL)
        , ('RTP-CR-02',      NULL, NULL)
    ) AS v (contract_id, trx_anno_precedente, num_rtp)
)
SELECT
      c.contract_id
    , c.institution_id
    , c.name
    , c.tax_code
    , c.tipologia_contratto
    , c.tipologia_contratto_descrizione
    , c.tsp_id
    , c.tsp_name
    , c.[year]
    , c.[month]
    , CAST(v.trx_anno_precedente AS bigint)                         AS trx_anno_precedente
    , CAST(COALESCE(fascia.descrizione, fisso.descrizione) AS nvarchar(255)) AS fascia
    , CAST(COALESCE(fascia.importo, fisso.importo) AS decimal(18, 2))       AS canone
    , CAST(v.num_rtp AS bigint)                                     AS num_rtp
    , CAST(CASE WHEN v.num_rtp > 100000 THEN v.num_rtp - 100000 ELSE 0 END AS bigint) AS num_rtp_oltre_soglia
    , CAST(CASE WHEN v.num_rtp > 100000 THEN (v.num_rtp - 100000) * fee.importo ELSE 0 END AS decimal(18, 2)) AS fee
    , CAST(COALESCE(fascia.importo, fisso.importo)
         + CASE WHEN v.num_rtp > 100000 THEN (v.num_rtp - 100000) * fee.importo ELSE 0 END AS decimal(18, 2)) AS totale
FROM [be].[vwRtpContracts] c
JOIN volumi v ON v.contract_id = c.contract_id
LEFT JOIN [be].[vwRtpCanoni] fascia
       ON fascia.tipologia_contratto = c.tipologia_contratto AND fascia.componente = 'FASCIA'
      AND v.trx_anno_precedente BETWEEN fascia.trx_da AND fascia.trx_a
LEFT JOIN [be].[vwRtpCanoni] fisso
       ON fisso.tipologia_contratto = c.tipologia_contratto AND fisso.componente = 'FISSO'
LEFT JOIN [be].[vwRtpCanoni] fee
       ON fee.tipologia_contratto = c.tipologia_contratto AND fee.componente = 'FEE'
GO
