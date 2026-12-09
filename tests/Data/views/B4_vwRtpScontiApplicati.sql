/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Sconti RTP applicati per mese: sconto di adesione per contratto (PSP pagoPA, Altri)
                         e sconto TSP per aggregatore, sul totale dei canoni degli SP aggregati.
                         *** MOCK PF-1040 *** ricavati dalle viste mock solo per avere dati coerenti.
                         Ipotesi del mock da confermare con DATA (Q3): lo sconto TSP si applica ai soli canoni,
                         dopo lo sconto di adesione. Nella versione reale il calcolo è di DATA.
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, report "Sconti RTP" (3 sheet per tipologia)
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpScontiApplicati]
AS
WITH adesione AS (
    SELECT
          ca.contract_id, ca.institution_id, ca.name, ca.tipologia_contratto, ca.tsp_id, ca.tsp_name
        , ca.[year], ca.[month], ca.canone
        , ISNULL(s.percentuale, 0) AS percentuale
    FROM [be].[vwRtpCanoniApplicati] ca
    LEFT JOIN [be].[vwRtpSconti] s
           ON s.tipologia_sconto = ca.tipologia_contratto AND s.anno = ca.[year]
    WHERE ca.tipologia_contratto IN ('PSP_PAGOPA', 'ALTRI')
),
tsp AS (
    SELECT
          a.tsp_id, a.tsp_name, a.[year], a.[month]
        , COUNT(*)                                          AS sp_aggregati
        , SUM(a.canone - a.canone * a.percentuale / 100)    AS imponibile
    FROM adesione a
    WHERE a.tsp_id IS NOT NULL
    GROUP BY a.tsp_id, a.tsp_name, a.[year], a.[month]
)
SELECT
      CAST(a.tipologia_contratto AS nvarchar(20))                    AS tipologia_sconto
    , CAST(a.contract_id AS nvarchar(50))                            AS contract_id
    , CAST(a.institution_id AS nvarchar(50))                         AS institution_id
    , CAST(a.tsp_id AS nvarchar(50))                                 AS tsp_id
    , CAST(a.name AS nvarchar(255))                                  AS name
    , CAST(a.[year] AS int)                                          AS [year]
    , CAST(a.[month] AS int)                                         AS [month]
    , CAST(NULL AS int)                                              AS sp_aggregati
    , CAST(a.canone AS decimal(18, 2))                               AS imponibile
    , CAST(a.percentuale AS decimal(5, 2))                           AS percentuale
    , CAST(a.canone * a.percentuale / 100 AS decimal(18, 2))         AS importo_sconto
FROM adesione a
WHERE a.percentuale > 0
UNION ALL
SELECT
      CAST('TSP' AS nvarchar(20))
    , CAST(NULL AS nvarchar(50))
    , CAST(NULL AS nvarchar(50))
    , CAST(t.tsp_id AS nvarchar(50))
    , CAST(t.tsp_name AS nvarchar(255))
    , CAST(t.[year] AS int)
    , CAST(t.[month] AS int)
    , CAST(t.sp_aggregati AS int)
    , CAST(t.imponibile AS decimal(18, 2))
    , CAST(s.percentuale AS decimal(5, 2))
    , CAST(t.imponibile * s.percentuale / 100 AS decimal(18, 2))
FROM tsp t
JOIN [be].[vwRtpSconti] s
  ON s.tipologia_sconto = 'TSP'
 AND t.sp_aggregati >= s.sp_aggregati_da
 AND t.sp_aggregati <= ISNULL(s.sp_aggregati_a, 2147483647)
GO
