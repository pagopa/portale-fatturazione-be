/****** Oggetto: View [be].[vwGestioneFattureReport]    Data dello script 21/12/2026 15:44:03 ******/
-- Script autorevole estratto dal DB reale. CREATE OR ALTER per essere riapplicabile a caldo.
-- 2026-12-22: la vista porta gli storni in negativo (-ABS sulla somma): il segno non e' piu' solo di MapExport.
-- 2026-12-21: v1.1 della vista reale: quattro colonne di storno per lo sheet "Non Fatturate"
-- (CTE StorniFatture su pfd.FattureRighe e StorniFattureEliminate su pfd.FattureRighe_Eliminate),
-- consumate da GestioneFattureQueryBuilder.SelectReport(). Unica differenza dal reale: CREATE OR ALTER.
-- 2026-09-08: aggiunta [NoteJson] (v. commento in-linea); allineata alla vista reale.
-- 2026-07-27: aggiunta la colonna [Stato] = gf.Azione (stringa POSTICIPATA/ELIMINATA...), consumata
-- da GestioneFattureQueryBuilder.SelectReport() -> GestioneFattureReportDto per il foglio Excel del
-- report documenti emessi (agganciata in FattureExtensions.ReportFatture).
-- ATTENZIONE ambiguita': il SELECT aliasa gf.Azione come "Stato", ma il WHERE "Stato IN (0,3)" NON usa
-- quell'alias -> in T-SQL il WHERE risolve "Stato" sulla COLONNA FISICA cfg.GestioneFatture.Stato
-- (int 0/3). Sono due cose diverse con lo stesso nome: la colonna esposta e' la stringa Azione, il
-- filtro e' l'int Stato. Funziona ma e' fragile; e' del DB reale, riprodotto fedelmente.
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO

/*
  Data creazione:        17/07/2026
  Data ultima modifica:  21/12/2026
  Descrizione:           Visualizza tutte le fatture posticipate
  Target utilizzo:       Report documenti emessi, sheet dedicato alla visualizzazione delle fatture posticipate
  Versione:              1.0
  Versione:              1.1 - 21/12/2026 - Aggiunta degli STORNI all'interno del REPORT NON FATTURATE
*/

CREATE OR ALTER view [be].[vwGestioneFattureReport] as
WITH StorniFatture AS (
    SELECT
        FkIdFattura,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ANT.NA', 'STORNO ANTICIPO NA', 'ACC STORN 50% ANT.NA')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAnticipoAnalogico,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ANT.ND', 'STORNO ANTICIPO ND', 'ACC STORN 50% ANT.ND')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAnticipoDigitale,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ACC.NA', 'STORNO ACCONTO NA')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAccontoAnalogico,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ACC.ND', 'STORNO ACCONTO ND')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAccontoDigitale
    FROM pfd.FattureRighe
    WHERE CodiceMateriale LIKE '%STORN%'
    GROUP BY FkIdFattura
),
StorniFattureEliminate AS (
    SELECT
        FkIdFattura,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ANT.NA', 'STORNO ANTICIPO NA', 'ACC STORN 50% ANT.NA')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAnticipoAnalogico,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ANT.ND', 'STORNO ANTICIPO ND', 'ACC STORN 50% ANT.ND')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAnticipoDigitale,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ACC.NA', 'STORNO ACCONTO NA')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAccontoAnalogico,
        SUM(CASE WHEN CodiceMateriale IN ('STORNO 50% ACC.ND', 'STORNO ACCONTO ND')
                 THEN ISNULL( Imponibile,0)  ELSE 0 END) AS StornoAccontoDigitale
    FROM pfd.FattureRighe_Eliminate
    WHERE CodiceMateriale LIKE '%STORN%'
    GROUP BY FkIdFattura
)
SELECT DISTINCT
    gf.FkIdEnte AS [IdEnte],
    e.description AS [Ragione Sociale],
    c.onboardingtokenid AS [IdContratto],
    gf.FkTipologiaFattura AS [TipologiaFattura],
    ft.Progressivo AS [NumeroFattura],
    ft.FkIdTipoDocumento AS [TipoDocumento],
    gf.Anno AS Anno,
    gf.Mese AS Mese,
    rt.TotaleNotificheAnalogiche AS TotaleNotificheAnalogiche,
    rt.TotaleNotificheDigitali AS TotaleNotificheDigitali,
    rt.TotaleNotificheAnalogiche + rt.TotaleNotificheDigitali AS TotaleNotifiche,
    rt.TotaleAnalogico AS TotaleImponibileAnalogico,
    rt.TotaleDigitale AS TotaleImponibileDigitale,
    rt.TotaleAnalogico + rt.TotaleDigitale AS TotaleImponibile,
    rt.TotaleAnalogicoIva AS [TotaleIvatoAnalogico],
    rt.TotaleDigitaleIva AS [TotaleIvatoDigitale],
    rt.TotaleAnalogicoIva + rt.TotaleDigitaleIva AS [TotaleIvato],
    CASE
        WHEN rt.Caricata = 1 THEN 'Firmata'
        ELSE 'Non Caricata'
    END AS Firmata,
    ft.TotaleFattura AS [TotaleFatturaImponibile],
    tc.Descrizione AS TipoContratto,
    gf.Azione AS Stato,
    -- NoteJson = storico note dell'azione di staging (cfg.GestioneFatture.Note).
    -- Il CAST NON e' cosmetico: Note e' del tipo nativo 'json', che non e' comparabile e in un
    -- SELECT DISTINCT come questo fa fallire la vista con l'errore 421. Il JSON grezzo arriva
    -- fino a GestioneFattureReportDto.NoteJson; l'appiattimento e' in FattureExtensions.FlattenNote.
    CAST(gf.[Note] AS nvarchar(max)) AS [NoteJson],
    -- Storni (sempre in negativo): prima dalla fattura attiva, altrimenti da quella eliminata
    -ABS(CASE WHEN st.FkIdFattura IS NULL THEN ste.StornoAnticipoAnalogico ELSE st.StornoAnticipoAnalogico END) AS StornoAnticipoAnalogico,
    -ABS(CASE WHEN st.FkIdFattura IS NULL THEN ste.StornoAnticipoDigitale ELSE st.StornoAnticipoDigitale END) AS StornoAnticipoDigitale,
    -ABS(CASE WHEN st.FkIdFattura IS NULL THEN ste.StornoAccontoAnalogico ELSE st.StornoAccontoAnalogico END) AS StornoAccontoAnalogico,
    -ABS(CASE WHEN st.FkIdFattura IS NULL THEN ste.StornoAccontoDigitale ELSE st.StornoAccontoDigitale END) AS StornoAccontoDigitale

FROM cfg.GestioneFatture gf
    INNER JOIN pfd.enti e ON e.InternalIstitutionId = gf.FkIdEnte
    INNER JOIN pfd.Contratti c ON e.InternalIstitutionId = c.internalistitutionid
    INNER JOIN pfw.TipoContratto tc ON c.FkIdTipoContratto = tc.IdTipoContratto
    LEFT JOIN pfd.RelTestata rt ON
        gf.Anno = rt.[year]
        AND gf.Mese = rt.[month]
        AND gf.FkIdEnte = rt.internal_organization_id
        AND gf.FkTipologiaFattura = rt.TipologiaFattura
    LEFT JOIN pfd.FattureTestata ft ON
        gf.FkIdEnte = ft.FkIdEnte
        AND gf.Anno = ft.AnnoRiferimento
        AND gf.Mese = ft.MeseRiferimento
        AND gf.FkTipologiaFattura = ft.FkTipologiaFattura
    LEFT JOIN pfd.FattureTestata_Eliminate fte ON
        gf.FkIdEnte = fte.FkIdEnte
        AND gf.Anno = fte.AnnoRiferimento
        AND gf.Mese = fte.MeseRiferimento
        AND gf.FkTipologiaFattura = fte.FkTipologiaFattura
    LEFT JOIN StorniFatture st ON st.FkIdFattura = ft.IdFattura
    LEFT JOIN StorniFattureEliminate ste ON ste.FkIdFattura = fte.IdFattura
WHERE Stato IN (0, 3) -- Seleziona solo fatture Posticipate oppure Eliminate
--order by Anno desc, mese desc
GO
