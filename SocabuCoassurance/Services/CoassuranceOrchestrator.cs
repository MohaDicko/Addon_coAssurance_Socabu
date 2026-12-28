using System;
using SAPbobsCOM;
using Socabu.Coassurance.Models;

namespace Socabu.Coassurance.Services
{
    /// <summary>
    /// Orchestre le workflow complet de coassurance (Contrôles -> Calculs -> EJ -> Traçabilité)
    /// dans une transaction DI API atomique pour garantir zéro EJ partielle (règle C10).
    /// </summary>
    internal class CoassuranceOrchestrator
    {
        private readonly Company _co;
        private readonly ConventionService _convSvc;
        private readonly TraceabilityService _traceSvc;
        private readonly AccountingEngine _acctEngine;

        public CoassuranceOrchestrator(Company co)
        {
            _co = co;
            _convSvc = new ConventionService(co);
            _traceSvc = new TraceabilityService(co);
            _acctEngine = new AccountingEngine(co);
        }

        public string Execute(CoassuranceDocumentContext ctx)
        {
            if (ctx == null) return "Contexte document invalide.";

            // 1. Contrôle anti-double génération (C07)
            if (_traceSvc.IsAlreadyGenerated(ctx))
            {
                switch (ctx.SourceType)
                {
                    case SourceDocumentType.ORDR:
                        return "Les écritures de coassurance ont déjà été générées pour ce document (ORDR + Série). Une nouvelle génération n'est pas autorisée.";
                    case SourceDocumentType.OSCL:
                        return "Les écritures de coassurance ont déjà été générées pour cette ligne d'estimation.";
                    case SourceDocumentType.EMISSION:
                        return "Les écritures de coassurance ont déjà été générées pour cette émission.";
                }
            }

            // 2. Chargement & validation de la Convention (C02–C06)
            var conv = _convSvc.GetByDocEntry(ctx.ConventionDocEntry);
            string validationErr = CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv);
            if (validationErr != null)
                return validationErr;

            // 3. Calculs des quote-parts (C09)
            CoassuranceCalculationResult calc;
            try
            {
                calc = CoassuranceCalculator.Calculate(ctx, conv);
            }
            catch (Exception ex)
            {
                return "C09 : Erreur lors du calcul des quote-parts : " + ex.Message;
            }

            // 4. Génération atomique des EJ + traçabilité (C10)
            bool startedTx = false;
            try
            {
                if (!_co.InTransaction)
                {
                    _co.StartTransaction();
                    startedTx = true;
                }

                var entries = _acctEngine.GenerateAllEntries(ctx, conv, calc);
                _convSvc.UpdateFromCalculation(ctx, conv, calc);
                string srcTag = ctx.SourceType.ToString() + (ctx.IsCancellation ? "_ANNUL" : string.Empty);

                foreach (var (rule, transId) in entries)
                {
                    _traceSvc.LogGeneration(new CoassuranceLogEntry
                    {
                        SourceType = srcTag,
                        SourceDocEntry = ctx.DocEntry,
                        SourceSerie = ctx.Serie,
                        LineNum = ctx.LineNum,
                        NumPolice = ctx.NumPolice,
                        ConventionDocEntry = ctx.ConventionDocEntry,
                        TypeCoassurance = ctx.TypeCoassurance.ToString(),
                        TypeRegle = rule.ToString(),
                        JournalEntryTransId = transId,
                        DateGeneration = DateTime.Today
                    });
                }

                if (startedTx && _co.InTransaction)
                    _co.EndTransaction(BoWfTransOpt.wf_Commit);

                return null;
            }
            catch (Exception ex)
            {
                if (startedTx && _co.InTransaction)
                    _co.EndTransaction(BoWfTransOpt.wf_RollBack);
                return "C10 : Erreur lors de la génération des écritures comptables : " + ex.Message;
            }
        }
    }
}
