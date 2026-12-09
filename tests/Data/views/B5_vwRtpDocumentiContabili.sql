/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Documenti contabili RTP: un documento per contratto e trimestre, una riga per mese.
                         *** MOCK PF-1040 *** ricavati dalle viste mock solo per avere dati coerenti.
                         Ipotesi del mock da confermare con DATA (Q3): il documento è intestato allo SP anche
                         quando aderisce tramite TSP, e la quota di sconto TSP compare sulla sua riga.
                         Nella versione reale il calcolo è di DATA e la vista legge il risultato.
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, pagina e report "Documenti contabili" RTP
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpDocumentiContabili]
AS
WITH righe AS (
    SELECT
          ca.contract_id, ca.institution_id, ca.name, ca.tax_code
        , ca.tipologia_contratto, ca.tipologia_contratto_descrizione, ca.tsp_id, ca.tsp_name
        , ca.[year], ca.[month], (ca.[month] + 2) / 3 AS [quarter]
        , ca.canone, ca.fee
        , ISNULL(ad.importo_sconto, 0)                                         AS sconto_adesione
        , (ca.canone - ISNULL(ad.importo_sconto, 0)) * ISNULL(ts.percentuale, 0) / 100 AS sconto_tsp
    FROM [be].[vwRtpCanoniApplicati] ca
    LEFT JOIN [be].[vwRtpScontiApplicati] ad
           ON ad.contract_id = ca.contract_id AND ad.[year] = ca.[year] AND ad.[month] = ca.[month]
          AND ad.tipologia_sconto <> 'TSP'
    LEFT JOIN [be].[vwRtpScontiApplicati] ts
           ON ts.tipologia_sconto = 'TSP' AND ts.tsp_id = ca.tsp_id
          AND ts.[year] = ca.[year] AND ts.[month] = ca.[month]
)
SELECT
      CAST(CONCAT('RTP-', r.[year], '_', r.[quarter], '-', r.contract_id) AS nvarchar(100)) AS numero_documento
    , CAST(DATEADD(DAY, 14, DATEADD(MONTH, 1, DATEFROMPARTS(r.[year], r.[quarter] * 3, 1))) AS date) AS data_documento
    , CAST(r.tipologia_contratto AS nvarchar(20))              AS tipologia_contratto
    , CAST(r.tipologia_contratto_descrizione AS nvarchar(50))  AS tipologia_contratto_descrizione
    , CAST(r.contract_id AS nvarchar(50))                      AS contract_id
    , CAST(r.institution_id AS nvarchar(50))                   AS institution_id
    , CAST(r.name AS nvarchar(255))                            AS name
    , CAST(r.tax_code AS nvarchar(20))                         AS tax_code
    , CAST(r.tsp_id AS nvarchar(50))                           AS tsp_id
    , CAST(r.tsp_name AS nvarchar(255))                        AS tsp_name
    , CAST(CONCAT(r.[year], '_', r.[quarter]) AS nvarchar(6))  AS year_quarter
    , CAST(r.[year] AS int)                                    AS [year]
    , CAST(r.[quarter] AS int)                                 AS [quarter]
    , CAST(r.[month] AS int)                                   AS [month]
    , CAST(r.canone AS decimal(18, 2))                         AS canone
    , CAST(r.fee AS decimal(18, 2))                            AS fee
    , CAST(r.sconto_adesione AS decimal(18, 2))                AS sconto_adesione
    , CAST(r.sconto_tsp AS decimal(18, 2))                     AS sconto_tsp
    , CAST(r.canone + r.fee - r.sconto_adesione - r.sconto_tsp AS decimal(18, 2)) AS importo
FROM righe r
GO
