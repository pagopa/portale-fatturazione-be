/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Anagrafica contratti RTP, una riga per contratto e mese.
                         *** MOCK PF-1040 *** dati fittizi scritti nella vista, nessuna tabella sottostante.
                         Il corpo va sostituito da DATA con la lettura delle tabelle RTP reali,
                         mantenendo nomi e tipi delle colonne (contratto proposto in be-rtp-request-to-pay.md §5).
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, pagina "Anagrafica contratti" RTP e report Anagrafica
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpContracts]
AS
WITH contratti AS (
    SELECT * FROM (VALUES
        -- contract_id, institution_id, name, tax_code, tipologia, tsp_id, tsp_name, data_adesione
          ('RTP-PSP-01', 'ENTE-PSP-01', N'Banca Alfa S.p.A.',          '00000000001', 'PSP_PAGOPA', NULL,     NULL,              '2026-09-15')
        , ('RTP-PSP-02', 'ENTE-PSP-02', N'Banca Beta S.p.A.',          '00000000002', 'PSP_PAGOPA', 'TSP-01', N'TSP Kappa S.r.l.', '2026-10-01')
        , ('RTP-PSP-03', 'ENTE-PSP-03', N'Banca Gamma Credito Coop.',  '00000000003', 'PSP_PAGOPA', 'TSP-01', N'TSP Kappa S.r.l.', '2026-10-01')
        , ('RTP-PSP-04', 'ENTE-PSP-04', N'Banca Delta S.p.A.',         '00000000004', 'PSP_PAGOPA', 'TSP-01', N'TSP Kappa S.r.l.', '2026-10-01')
        , ('RTP-ALT-01', 'ENTE-ALT-01', N'Fintech Epsilon S.r.l.',     '00000000011', 'ALTRI',      NULL,     NULL,              '2026-10-01')
        , ('RTP-ALT-02', 'ENTE-ALT-02', N'Neobank Zeta S.p.A.',        '00000000012', 'ALTRI',      NULL,     NULL,              '2026-10-01')
        , ('RTP-ALT-03', 'ENTE-ALT-03', N'Wallet Eta S.r.l.',          '00000000013', 'ALTRI',      'TSP-01', N'TSP Kappa S.r.l.', '2026-11-01')
        , ('RTP-CR-01',  'ENTE-CR-01',  N'Service Provider Theta S.p.A.', '00000000021', 'CR',      NULL,     NULL,              '2026-10-01')
        , ('RTP-CR-02',  'ENTE-CR-02',  N'Service Provider Iota S.r.l.',  '00000000022', 'CR',      NULL,     NULL,              '2027-01-01')
    ) AS c (contract_id, institution_id, name, tax_code, tipologia_contratto, tsp_id, tsp_name, data_adesione)
),
mesi AS (
    SELECT * FROM (VALUES (2026, 10), (2026, 11), (2026, 12), (2027, 1), (2027, 2), (2027, 3)) AS m ([year], [month])
)
SELECT
      CAST(c.contract_id AS nvarchar(50))          AS contract_id
    , CAST(c.institution_id AS nvarchar(50))       AS institution_id
    , CAST(c.name AS nvarchar(255))                AS name
    , CAST(c.tax_code AS nvarchar(20))             AS tax_code
    , CAST(c.tipologia_contratto AS nvarchar(20))  AS tipologia_contratto
    , CAST(CASE c.tipologia_contratto
            WHEN 'PSP_PAGOPA' THEN N'SPD PSP pagoPA'
            WHEN 'ALTRI'      THEN N'SPD Altri'
            ELSE N'SPC Consultazione Repository' END AS nvarchar(50)) AS tipologia_contratto_descrizione
    , CAST(c.tsp_id AS nvarchar(50))               AS tsp_id
    , CAST(c.tsp_name AS nvarchar(255))            AS tsp_name
    , CAST(c.data_adesione AS date)                AS data_adesione
    , CAST(m.[year] AS int)                        AS [year]
    , CAST(m.[month] AS int)                       AS [month]
FROM contratti c
CROSS JOIN mesi m
-- un contratto compare dal mese di adesione in poi
WHERE DATEFROMPARTS(m.[year], m.[month], 1) >= DATEFROMPARTS(YEAR(c.data_adesione), MONTH(c.data_adesione), 1)
GO
