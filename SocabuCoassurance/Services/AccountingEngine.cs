using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Data;
using Socabu.Coassurance.Models;

namespace Socabu.Coassurance.Services
{
    /// <summary>
    /// Moteur de génération des Écritures au Journal (OJDT) via DI API à partir des 8 règles
    /// stockées dans l'UDO SOC_REG_COMPTA.
    /// </summary>
    internal class AccountingEngine
    {
        private readonly Company _co;

        public AccountingEngine(Company co)
        {
            _co = co;
        }

        public List<(RuleType Rule, int TransId)> GenerateAllEntries(
            CoassuranceDocumentContext ctx,
            ConventionHeader conv,
            CoassuranceCalculationResult calc)
        {
            var created = new List<(RuleType, int)>();
            bool isAperitrice = conv.IsSocabuAperitrice;

            if (ctx.SourceType == SourceDocumentType.OSCL)
            {
                var transId = GenerateForRuleType(RuleType.PRESTATION, isAperitrice, ctx, conv, calc);
                if (transId > 0) created.Add((RuleType.PRESTATION, transId));
                return created;
            }

            // ORDR ou EMISSION : Prime + Commission/Frais apérition + (si Via Intermédiaire) Commission intermédiaire
            int primeJe = GenerateForRuleType(RuleType.PRIME, isAperitrice, ctx, conv, calc);
            if (primeJe > 0) created.Add((RuleType.PRIME, primeJe));

            int aperJe = GenerateForRuleType(RuleType.COMMISSION_FRAIS_APERITION, isAperitrice, ctx, conv, calc);
            if (aperJe > 0) created.Add((RuleType.COMMISSION_FRAIS_APERITION, aperJe));

            if (CoassuranceCalculator.IsViaIntermediaire(ctx.TypeAffaire))
            {
                int commJe = GenerateForRuleType(RuleType.COMMISSIONINTERMEDIAIRE, isAperitrice, ctx, conv, calc);
                if (commJe > 0) created.Add((RuleType.COMMISSIONINTERMEDIAIRE, commJe));
            }

            return created;
        }

        private int GenerateForRuleType(
            RuleType ruleType,
            bool isAperitrice,
            CoassuranceDocumentContext ctx,
            ConventionHeader conv,
            CoassuranceCalculationResult calc)
        {
            var rule = LoadActiveRule(ruleType, isAperitrice);
            if (rule == null || rule.Lines.Count == 0)
            {
                DiagnosticLogger.Warn("AccountingEngine", $"Aucune règle active trouvée pour TypeRegle={ruleType}, Aperitrice={isAperitrice}");
                return 0;
            }

            var jeLines = BuildJournalLines(rule, ctx, conv, calc);
            if (jeLines.Count == 0)
            {
                DiagnosticLogger.Warn("AccountingEngine",
                    $"0 ligne d'écriture générée pour {ruleType} (Apér={isAperitrice}) | Serie={ctx.Serie}, TypeAff={ctx.TypeAffaire}, Freq={ctx.Frequence}, Contrat={ctx.TypeContrat}, Op={ctx.TypeOperation}, Annul={ctx.IsCancellation}, LignesDoc={ctx.Lines?.Count ?? 0}");
                return 0;
            }

            double totalDebit = CoassuranceCalculator.Round(jeLines.Sum(l => l.Debit));
            double totalCredit = CoassuranceCalculator.Round(jeLines.Sum(l => l.Credit));
            if (totalDebit <= 0 || totalCredit <= 0) return 0;

            // Ajustement d'arrondi minime (<= 0.05) sur la dernière ligne pour équilibrer l'écriture
            double diff = CoassuranceCalculator.Round(totalDebit - totalCredit);
            if (Math.Abs(diff) > 0 && Math.Abs(diff) <= 0.05)
            {
                var last = jeLines[jeLines.Count - 1];
                if (last.Credit > 0) last.Credit = CoassuranceCalculator.Round(last.Credit + diff);
                else if (last.Debit > 0) last.Debit = CoassuranceCalculator.Round(last.Debit - diff);
            }
            else if (Math.Abs(diff) > 0.05)
            {
                throw new Exception($"Écriture déséquilibrée pour {ruleType} : Débit={totalDebit}, Crédit={totalCredit}.");
            }

            return PostJournalEntry(rule, ctx, jeLines);
        }

        private List<JeLineSpec> BuildJournalLines(
            AccountingRuleHeader rule,
            CoassuranceDocumentContext ctx,
            ConventionHeader conv,
            CoassuranceCalculationResult calc)
        {
            var result = new List<JeLineSpec>();
            var aperiteurLine = calc.CoassureurShares.FirstOrDefault(s => s.IsAperitrice);
            string aperiteurCardCode = aperiteurLine?.CodeCoassureur;

            if (rule.Aperitrice)
            {
                // Cas Apéritrice = OUI (Coassurance Cédée) : répartition par coassureur non-apériteur
                foreach (var share in calc.CoassureurShares)
                {
                    if (rule.TypeRegle == RuleType.PRIME && share.Prime > 0)
                    {
                        AddMatchedLines(rule, ctx, share.Prime, share.CodeCoassureur, aperiteurCardCode, result);
                    }
                    else if (rule.TypeRegle == RuleType.COMMISSION_FRAIS_APERITION && share.CommissionAperition > 0)
                    {
                        AddMatchedLines(rule, ctx, share.CommissionAperition, share.CodeCoassureur, aperiteurCardCode, result);
                    }
                    else if (rule.TypeRegle == RuleType.COMMISSIONINTERMEDIAIRE && share.CommissionIntermediaire > 0)
                    {
                        AddMatchedLines(rule, ctx, share.CommissionIntermediaire, share.CodeCoassureur, aperiteurCardCode, result);
                    }
                    else if (rule.TypeRegle == RuleType.PRESTATION && share.Sinistre > 0)
                    {
                        AddMatchedLines(rule, ctx, share.Sinistre, share.CodeCoassureur, aperiteurCardCode, result);
                    }
                }
            }
            else
            {
                // Cas Apéritrice = NON (Coassurance Acceptée) : part SOCABU vis-à-vis de l'apériteur / souscripteur
                double amount = 0;
                switch (rule.TypeRegle)
                {
                    case RuleType.PRIME:
                        amount = calc.PrimeSocabu;
                        break;
                    case RuleType.COMMISSION_FRAIS_APERITION:
                        amount = calc.TotalFraisAperitionSocabu;
                        break;
                    case RuleType.COMMISSIONINTERMEDIAIRE:
                        amount = calc.CommissionIntermediaireSocabu;
                        break;
                    case RuleType.PRESTATION:
                        amount = calc.SinistreSocabu;
                        break;
                }

                if (amount > 0)
                    AddMatchedLines(rule, ctx, amount, null, aperiteurCardCode, result);
            }

            return result;
        }

        private void AddMatchedLines(
            AccountingRuleHeader rule,
            CoassuranceDocumentContext ctx,
            double totalAmountForShare,
            string coassureurCardCode,
            string aperiteurCardCode,
            List<JeLineSpec> target)
        {
            // Si le document a plusieurs lignes (ex: garanties ORDR) et la règle filtre sur Garantie/CodeEstimation
            bool hasDocLines = ctx.Lines != null && ctx.Lines.Count > 0;
            bool ruleUsesGarantie = rule.Lines.Any(l => !IsWildcard(l.Garantie));

            if (hasDocLines && ruleUsesGarantie && ctx.PrimeTotale > 0)
            {
                double sumLinePrimes = ctx.Lines.Sum(l => l.PrimeNette);
                double denom = sumLinePrimes > 0 ? sumLinePrimes : ctx.PrimeTotale;

                foreach (var docLine in ctx.Lines)
                {
                    double ratio = docLine.PrimeNette / denom;
                    double lineAmt = CoassuranceCalculator.Round(totalAmountForShare * ratio);
                    if (lineAmt <= 0) continue;

                    var matched = rule.Lines.Where(r => Matches(r, ctx, docLine) && IsAccountLine(r)).ToList();
                    foreach (var r in matched)
                        AppendJeLine(r, lineAmt, ctx, coassureurCardCode, aperiteurCardCode, target);
                }

                // Lignes de contrepartie partenaire (Garantie = NA)
                var partnerRules = rule.Lines.Where(r => Matches(r, ctx, null) && !IsAccountLine(r)).ToList();
                foreach (var r in partnerRules)
                    AppendJeLine(r, totalAmountForShare, ctx, coassureurCardCode, aperiteurCardCode, target);
            }
            else
            {
                var docLine = hasDocLines ? ctx.Lines[0] : null;
                var matched = rule.Lines.Where(r => Matches(r, ctx, docLine)).ToList();
                foreach (var r in matched)
                    AppendJeLine(r, totalAmountForShare, ctx, coassureurCardCode, aperiteurCardCode, target);
            }
        }

        private static void AppendJeLine(
            AccountingRuleLine r,
            double amount,
            CoassuranceDocumentContext ctx,
            string coassureurCardCode,
            string aperiteurCardCode,
            List<JeLineSpec> target)
        {
            if (amount <= 0) return;

            bool isDebit = string.Equals(r.DebitCredit, "DEBIT", StringComparison.OrdinalIgnoreCase);
            if (string.Equals(r.Signe, "-", StringComparison.Ordinal))
                isDebit = !isDebit;

            bool isAccount = IsAccountLine(r);
            string code = isAccount
                ? r.Compte
                : ResolvePartnerCode(r.RolePartenaire, ctx, coassureurCardCode, aperiteurCardCode);

            if (string.IsNullOrWhiteSpace(code))
                throw new Exception($"Code {(isAccount ? "compte" : "partenaire (" + r.RolePartenaire + ")")} manquant pour la règle comptable.");

            target.Add(new JeLineSpec
            {
                IsAccount = isAccount,
                Code = code.Trim(),
                Debit = isDebit ? CoassuranceCalculator.Round(amount) : 0.0,
                Credit = !isDebit ? CoassuranceCalculator.Round(amount) : 0.0
            });
        }

        private static string ResolvePartnerCode(
            string role,
            CoassuranceDocumentContext ctx,
            string coassureurCardCode,
            string aperiteurCardCode)
        {
            switch ((role ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "BPCOASSUREUR":
                    return coassureurCardCode;
                case "BPCOASSUREURAPERITEUR":
                    return aperiteurCardCode;
                case "BPSOUSCRIPTEUR":
                    return ctx.CardCodeSouscripteur;
                case "BPCOMMISSIONCOASSURANCE":
                    return !string.IsNullOrWhiteSpace(ctx.CardCodeCommissionCoass) ? ctx.CardCodeCommissionCoass : ctx.CardCodeSouscripteur;
                case "BPLIEAUCOMPTE":
                    return !string.IsNullOrWhiteSpace(ctx.CardCodeLieAuCompte) ? ctx.CardCodeLieAuCompte : ctx.CardCodeSouscripteur;
                default:
                    return null;
            }
        }

        private static bool Matches(AccountingRuleLine r, CoassuranceDocumentContext ctx, DocumentLineContext docLine)
        {
            if (r.IsCancellationRule != ctx.IsCancellation) return false;
            if (!MatchTokenOrPrefix(r.TypeAffaire, ctx.TypeAffaire)) return false;
            if (!MatchTokenOrPrefix(r.SerieSource, ctx.Serie)) return false;
            if (!MatchFrequence(r.Frequence, ctx.Frequence)) return false;
            if (!MatchField(r.TypeOperation, ctx.TypeOperation)) return false;
            if (!MatchTokenOrPrefix(r.TypeContrat, ctx.TypeContrat) && !string.Equals(r.TypeContrat, "Tous/Toutes", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!MatchField(r.CodeJE, ctx.CodeJE)) return false;
            if (!MatchTokenOrPrefix(r.TypeIntermediaire, ctx.TypeIntermediaire)) return false;

            if (docLine != null)
            {
                if (!MatchField(r.Garantie, docLine.Garantie)) return false;
                if (!MatchField(r.CategorieAssurance, docLine.CategorieAssurance)) return false;
                if (!MatchField(r.CodeEstimation, docLine.CodeEstimation)) return false;
            }
            else
            {
                if (!IsWildcard(r.Garantie) || !IsWildcard(r.CategorieAssurance) || !IsWildcard(r.CodeEstimation))
                    return false;
            }

            return true;
        }

        private static bool MatchField(string ruleVal, string docVal)
        {
            if (IsWildcard(ruleVal)) return true;
            if (string.IsNullOrWhiteSpace(docVal)) return false;
            return string.Equals(ruleVal.Trim(), docVal.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gère les valeurs au format "95" vs "95-NEW-LFH", "Individual" vs "Individual-Individuel", etc.
        /// </summary>
        private static bool MatchTokenOrPrefix(string ruleVal, string docVal)
        {
            if (MatchField(ruleVal, docVal)) return true;
            if (IsWildcard(ruleVal) || string.IsNullOrWhiteSpace(docVal)) return false;

            string r = ruleVal.Trim();
            string d = docVal.Trim();
            string rPrefix = r.Split('-')[0].Trim();
            string dPrefix = d.Split('-')[0].Trim();
            return string.Equals(rPrefix, dPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Mappe les codes numériques SAP B1 (0, 1, 2, 3, 4, 5) et les libellés (Unique, Mensuelle, Annuelle...).
        /// </summary>
        private static bool MatchFrequence(string ruleVal, string docVal)
        {
            if (MatchTokenOrPrefix(ruleVal, docVal)) return true;
            if (IsWildcard(ruleVal) || string.IsNullOrWhiteSpace(docVal)) return false;

            string normR = NormalizeFrequenceCode(ruleVal);
            string normD = NormalizeFrequenceCode(docVal);
            return string.Equals(normR, normD, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeFrequenceCode(string val)
        {
            string v = val.Trim().ToUpperInvariant();
            if (v == "0" || v.StartsWith("0-") || v.Contains("UNIQUE")) return "0";
            if (v == "1" || v.StartsWith("1-") || v.Contains("MENSUEL")) return "1";
            if (v == "2" || v.StartsWith("2-") || v.Contains("TRIMEST")) return "2";
            if (v == "3" || v.StartsWith("3-") || v.Contains("ANNUEL")) return "3";
            if (v == "4" || v.StartsWith("4-") || v.Contains("SEMEST")) return "4";
            if (v == "5" || v.StartsWith("5-") || v.Contains("AUTRE")) return "5";
            return v;
        }

        private static bool IsWildcard(string val)
        {
            return string.IsNullOrWhiteSpace(val) || string.Equals(val.Trim(), "NA", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAccountLine(AccountingRuleLine r)
        {
            return string.Equals(r.TypeSelection, "COMPTE", StringComparison.OrdinalIgnoreCase);
        }

        private int PostJournalEntry(AccountingRuleHeader rule, CoassuranceDocumentContext ctx, List<JeLineSpec> lines)
        {
            using (DiagnosticLogger.Measure("AccountingEngine", $"PostJournalEntry({rule.TypeRegle}, {lines.Count} lignes)", 500))
            {
                var je = (JournalEntries)_co.GetBusinessObject(BoObjectTypes.oJournalEntries);
                try
                {
                    je.ReferenceDate = ctx.DocDate;
                    je.TaxDate = ctx.DocDate;
                    je.DueDate = ctx.DocDate;
                    je.Memo = $"{rule.Description} - {ctx.Serie}".Trim();
                    if (!string.IsNullOrWhiteSpace(ctx.NumPolice))
                        je.Reference = ctx.NumPolice;
                    je.Reference2 = string.IsNullOrWhiteSpace(ctx.DocNum) ? ctx.DocEntry.ToString() : ctx.DocNum;

                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (i > 0) je.Lines.Add();
                        var l = lines[i];
                        if (l.IsAccount)
                            je.Lines.AccountCode = l.Code;
                        else
                            je.Lines.ShortName = l.Code;

                        if (l.Debit > 0) je.Lines.Debit = l.Debit;
                        if (l.Credit > 0) je.Lines.Credit = l.Credit;
                    }

                    if (je.Add() != 0)
                    {
                        string sapErr = _co.GetLastErrorDescription();
                        DiagnosticLogger.Error("AccountingEngine", $"Échec je.Add() ({rule.TypeRegle}) : {_co.GetLastErrorCode()} - {sapErr}");
                        throw new Exception($"Erreur création EJ ({rule.TypeRegle}) : {sapErr}");
                    }

                    int transId = int.Parse(_co.GetNewObjectKey());
                    DiagnosticLogger.Info("AccountingEngine", $"EJ créée : TransId={transId}, Règle={rule.TypeRegle}, Lignes={lines.Count}");
                    return transId;
                }
                finally
                {
                    Marshal.ReleaseComObject(je);
                }
            }
        }

        private AccountingRuleHeader LoadActiveRule(RuleType ruleType, bool isAperitrice)
        {
            string typeRegleDb = MapRuleTypeToDb(ruleType);
            string aperVal = isAperitrice ? "OUI" : "NON";

            string sqlH = $@"
                SELECT ""DocEntry"", ""U_DESC_REGLE""
                FROM ""@SOC_REG_COMPTA""
                WHERE ""U_TYPE_REGLE"" = '{SqlHelper.Escape(typeRegleDb)}'
                  AND ""U_APERITRICE"" = '{aperVal}'
                  AND ""U_ACTIF"" = 'OUI'";

            AccountingRuleHeader header = null;
            var rsH = SqlHelper.Query(_co, sqlH);
            try
            {
                if (rsH.EoF) return null;
                header = new AccountingRuleHeader
                {
                    DocEntry = Convert.ToInt32(rsH.Fields.Item("DocEntry").Value),
                    TypeRegle = ruleType,
                    Actif = true,
                    Aperitrice = isAperitrice,
                    Description = Convert.ToString(rsH.Fields.Item("U_DESC_REGLE").Value)
                };
            }
            finally
            {
                Marshal.ReleaseComObject(rsH);
            }

            string sqlL = $@"
                SELECT ""U_TYPE_AFFAIRE"", ""U_SERIE_SRC"", ""U_GARANTIE"", ""U_FREQUENCE"",
                       ""U_CATEG_ASSUR"", ""U_TYPE_OP"", ""U_TYPE_CONTRAT"", ""U_CODE_JE"",
                       ""U_TYPE_INTERM"", ""U_CODE_ESTIM"", ""U_SENS_DC"", ""U_TYPE_SEL"",
                       ""U_COMPTE"", ""U_SRC_MONTANT"", ""U_SIGNE"", ""U_ROLE_PART"", ""U_ANNULATION""
                FROM ""@SOC_REG_COMPTA_L""
                WHERE ""DocEntry"" = {header.DocEntry}
                ORDER BY ""LineId""";

            var rsL = SqlHelper.Query(_co, sqlL);
            try
            {
                while (!rsL.EoF)
                {
                    header.Lines.Add(new AccountingRuleLine
                    {
                        TypeAffaire = Convert.ToString(rsL.Fields.Item("U_TYPE_AFFAIRE").Value),
                        SerieSource = Convert.ToString(rsL.Fields.Item("U_SERIE_SRC").Value),
                        Garantie = Convert.ToString(rsL.Fields.Item("U_GARANTIE").Value),
                        Frequence = Convert.ToString(rsL.Fields.Item("U_FREQUENCE").Value),
                        CategorieAssurance = Convert.ToString(rsL.Fields.Item("U_CATEG_ASSUR").Value),
                        TypeOperation = Convert.ToString(rsL.Fields.Item("U_TYPE_OP").Value),
                        TypeContrat = Convert.ToString(rsL.Fields.Item("U_TYPE_CONTRAT").Value),
                        CodeJE = Convert.ToString(rsL.Fields.Item("U_CODE_JE").Value),
                        TypeIntermediaire = Convert.ToString(rsL.Fields.Item("U_TYPE_INTERM").Value),
                        CodeEstimation = Convert.ToString(rsL.Fields.Item("U_CODE_ESTIM").Value),
                        DebitCredit = Convert.ToString(rsL.Fields.Item("U_SENS_DC").Value),
                        TypeSelection = Convert.ToString(rsL.Fields.Item("U_TYPE_SEL").Value),
                        Compte = Convert.ToString(rsL.Fields.Item("U_COMPTE").Value),
                        SourceMontant = Convert.ToString(rsL.Fields.Item("U_SRC_MONTANT").Value),
                        Signe = Convert.ToString(rsL.Fields.Item("U_SIGNE").Value),
                        RolePartenaire = Convert.ToString(rsL.Fields.Item("U_ROLE_PART").Value),
                        IsCancellationRule = string.Equals(Convert.ToString(rsL.Fields.Item("U_ANNULATION").Value), "O", StringComparison.OrdinalIgnoreCase)
                    });
                    rsL.MoveNext();
                }
            }
            finally
            {
                Marshal.ReleaseComObject(rsL);
            }

            return header;
        }

        private static string MapRuleTypeToDb(RuleType ruleType)
        {
            switch (ruleType)
            {
                case RuleType.PRIME: return "PRIME";
                case RuleType.COMMISSIONINTERMEDIAIRE: return "COMMISSIONINTERMEDIAIRE";
                case RuleType.COMMISSION_FRAIS_APERITION: return "COMMISSION-FraisAPERITION";
                case RuleType.PRESTATION: return "PRESTATION";
                default: throw new ArgumentOutOfRangeException(nameof(ruleType));
            }
        }

        private class JeLineSpec
        {
            public bool IsAccount { get; set; }
            public string Code { get; set; }
            public double Debit { get; set; }
            public double Credit { get; set; }
        }
    }
}
