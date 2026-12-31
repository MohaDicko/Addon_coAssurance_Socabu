using System;
using System.Collections.Generic;
using System.Linq;
using Socabu.Coassurance.Models;

namespace Socabu.Coassurance.Services
{
    /// <summary>
    /// Moteur de calcul des quote-parts de coassurance (primes, frais/commissions d'apérition,
    /// commissions intermédiaires et sinistres) selon les règles SOCABU.
    /// </summary>
    internal static class CoassuranceCalculator
    {
        public static string ValidateConvention(ConventionHeader conv)
        {
            if (conv == null)
                return "La convention de coassurance est introuvable.";
            if (string.IsNullOrWhiteSpace(conv.CodeConvention))
                return "C01 : Le N° / Code Convention est obligatoire.";
            if (string.IsNullOrWhiteSpace(conv.NomConvention))
                return "C01 : Le Nom de la Convention est obligatoire.";
            if (!conv.DateDebut.HasValue || !conv.DateFin.HasValue)
                return "C04 : Les dates de début et de fin de la Convention sont obligatoires.";
            if (conv.DateFin.Value.Date < conv.DateDebut.Value.Date)
                return "C04 : La date de fin ne peut pas être antérieure à la date de début.";
            if (conv.QuotePartCompagnie <= 0 || conv.QuotePartCompagnie > 100)
                return "C02 : La quote-part SOCABU doit être comprise entre 0 % et 100 %.";

            var activeLines = conv.Lines.Where(l => !string.IsNullOrWhiteSpace(l.CodeCoassureur)).ToList();
            if (activeLines.Count == 0)
                return "C03 : Au moins un coassureur valide doit être renseigné.";

            // C07 : Pas de doublon de coassureur
            if (activeLines.Select(l => l.CodeCoassureur.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != activeLines.Count)
                return "C07 : Un même coassureur ne peut pas être ajouté plusieurs fois dans la même Convention.";

            // C05 : Apéritrice unique
            int aperiteursLignes = activeLines.Count(l => l.IsAperitrice);
            if (conv.IsSocabuAperitrice && aperiteursLignes > 0)
                return "C05 : SOCABU est déjà apéritrice ; aucun coassureur du tableau ne peut être apériteur.";
            if (!conv.IsSocabuAperitrice && aperiteursLignes != 1)
                return "C05 : Une seule compagnie doit être définie comme apéritrice dans le tableau.";

            // C06 : Somme des quote-parts = 100 %
            double totalQp = conv.QuotePartCompagnie + activeLines.Sum(l => l.QuotePartCoassureur);
            if (Math.Abs(totalQp - 100.0) > 0.01)
                return $"C06 : La somme des quote-parts ({totalQp:0.##} %) doit être égale à 100 %.";

            return null;
        }

        public static string ValidateDocumentBeforeCalculation(CoassuranceDocumentContext ctx, ConventionHeader conv)
        {
            if (ctx.TypeCoassurance == CoassuranceType.None)
                return "C02 : Le Type de coassurance (Acceptée / Cédée) est obligatoire.";
            if (ctx.ConventionDocEntry <= 0 || conv == null)
                return "C03/C04 : Une Convention valide doit être sélectionnée.";
            if (!conv.IsActive)
                return "C04 : La Convention sélectionnée n'est pas active.";
            if (conv.DateDebut.HasValue && ctx.DocDate.Date < conv.DateDebut.Value.Date)
                return $"C04 : La Convention n'est pas encore valide à la date du document ({ctx.DocDate:dd/MM/yyyy} < {conv.DateDebut:dd/MM/yyyy}).";
            if (conv.DateFin.HasValue && ctx.DocDate.Date > conv.DateFin.Value.Date)
                return $"C04 : La Convention est expirée à la date du document ({ctx.DocDate:dd/MM/yyyy} > {conv.DateFin:dd/MM/yyyy}).";

            string convErr = ValidateConvention(conv);
            if (convErr != null)
                return convErr;

            // Vérification cohérence N° Police (si renseigné sur la convention)
            if (!string.IsNullOrWhiteSpace(conv.NumPolice) &&
                !string.IsNullOrWhiteSpace(ctx.NumPolice) &&
                !string.Equals(conv.NumPolice.Trim(), ctx.NumPolice.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return $"Incohérence N° Police : Document ({ctx.NumPolice}) != Convention ({conv.NumPolice}).";
            }

            if (ctx.SourceType == SourceDocumentType.OSCL)
            {
                if (ctx.MontantEstimation <= 0)
                    return "C05 : Le Montant Estimation de la ligne sélectionnée doit être supérieur à 0.";
            }
            else
            {
                if (ctx.PrimeTotale <= 0)
                    return "C05 : La Prime Totale doit être renseignée et supérieure à 0.";
            }

            return null;
        }

        /// <summary>
        /// Calcule les quote-parts selon les formules de l'onglet 'Convention Coass -Automatique'.
        /// - Si SOCABU Apéritrice = OUI : la base document représente 100% de l'affaire.
        /// - Si SOCABU Apéritrice = NON : la base document représente la part SOCABU (base 100% = base / QP_SOCABU).
        /// </summary>
        public static CoassuranceCalculationResult Calculate(CoassuranceDocumentContext ctx, ConventionHeader conv)
        {
            var result = new CoassuranceCalculationResult
            {
                BasePrimeTotale = ctx.PrimeTotale,
                BaseCommissionIntermediaire = IsViaIntermediaire(ctx.TypeAffaire) ? ctx.TotalCommissionIntermediaire : 0.0,
                BaseSinistre = ctx.MontantEstimation
            };

            double qpSoc = conv.QuotePartCompagnie / 100.0;
            double tauxAper = conv.TauxAperition / 100.0;
            bool isAperitrice = conv.IsSocabuAperitrice;

            // Facteur d'échelle pour passer de la base document à 100% de l'affaire
            double fullPrime = isAperitrice ? result.BasePrimeTotale : (result.BasePrimeTotale / qpSoc);
            double fullCommInt = isAperitrice ? result.BaseCommissionIntermediaire : (result.BaseCommissionIntermediaire / qpSoc);
            double fullSinistre = isAperitrice ? result.BaseSinistre : (result.BaseSinistre / qpSoc);

            result.PrimeSocabu = Round(fullPrime * qpSoc);
            result.CommissionIntermediaireSocabu = Round(fullCommInt * qpSoc);
            result.SinistreSocabu = Round(fullSinistre * qpSoc);

            if (!isAperitrice)
            {
                result.TotalFraisAperitionSocabu = Round(result.PrimeSocabu * tauxAper);
            }

            var activeLines = conv.Lines.Where(l => !string.IsNullOrWhiteSpace(l.CodeCoassureur)).ToList();
            foreach (var line in activeLines)
            {
                double qpLine = line.QuotePartCoassureur / 100.0;
                double primeCoass = Round(fullPrime * qpLine);
                double commAper = isAperitrice ? Round(primeCoass * tauxAper) : 0.0;
                double fraisAper = !isAperitrice && line.IsAperitrice ? Round(result.PrimeSocabu * tauxAper) : 0.0;
                double commIntCoass = Round(fullCommInt * qpLine);
                double sinistreCoass = Round(fullSinistre * qpLine);

                result.TotalCommissionAperitionSocabu += commAper;

                result.CoassureurShares.Add(new CoassuranceLineShare
                {
                    CodeCoassureur = line.CodeCoassureur,
                    Compagnie = line.Compagnie,
                    IsAperitrice = line.IsAperitrice,
                    QuotePartPct = line.QuotePartCoassureur,
                    Prime = primeCoass,
                    CommissionAperition = commAper,
                    FraisAperition = fraisAper,
                    CommissionIntermediaire = commIntCoass,
                    Sinistre = sinistreCoass
                });
            }

            result.TotalCommissionAperitionSocabu = Round(result.TotalCommissionAperitionSocabu);
            return result;
        }

        public static bool IsViaIntermediaire(string typeAffaire)
        {
            if (string.IsNullOrWhiteSpace(typeAffaire)) return false;
            return typeAffaire.IndexOf("interm", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
