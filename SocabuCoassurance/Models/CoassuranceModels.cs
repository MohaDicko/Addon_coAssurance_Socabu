using System;
using System.Collections.Generic;

namespace Socabu.Coassurance.Models
{
    public enum CoassuranceType
    {
        None,
        Acceptee,
        Cedee
    }

    public enum SourceDocumentType
    {
        ORDR,
        OSCL,
        EMISSION
    }

    public enum RuleType
    {
        PRIME,
        COMMISSIONINTERMEDIAIRE,
        COMMISSION_FRAIS_APERITION,
        PRESTATION
    }

    public class ConventionHeader
    {
        public int DocEntry { get; set; }
        public int DocNum { get; set; }
        public string CodeConvention { get; set; }
        public string NomConvention { get; set; }
        public double QuotePartCompagnie { get; set; } // % (ex: 80)
        public bool IsSocabuAperitrice { get; set; }   // OUI / NON
        public double TauxAperition { get; set; }      // % (ex: 10)
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
        public string Statut { get; set; }             // Actif / Inactif
        public string NumPolice { get; set; }

        public double MontantPrimeSocabu { get; set; }
        public double MontantFraisAperitionSocabu { get; set; }
        public double MontantSinistreSocabu { get; set; }
        public double CommissionIntermediaireSocabu { get; set; }

        public List<ConventionLine> Lines { get; set; } = new List<ConventionLine>();

        public bool IsActive => string.Equals(Statut, "Actif", StringComparison.OrdinalIgnoreCase);
    }

    public class ConventionLine
    {
        public int LineId { get; set; }
        public string CodeCoassureur { get; set; }     // OCRD.CardCode
        public string Compagnie { get; set; }          // OCRD.CardName
        public bool IsAperitrice { get; set; }         // OUI / NON
        public double QuotePartCoassureur { get; set; } // % (ex: 20)
        public string Serie { get; set; }
        public string IdContrat { get; set; }
        public string NumPolice { get; set; }

        // Détails calculés
        public double PrimeSocabu { get; set; }
        public double PrimeCoassureur { get; set; }
        public double CommissionAperition { get; set; }
        public double FraisAperition { get; set; }
        public double CommissionIntermediaireSocabu { get; set; }
        public double CommissionIntermediaireCoassureur { get; set; }
        public double SinistreSocabu { get; set; }
        public double SinistreCoassureur { get; set; }
    }

    public class CoassuranceLineShare
    {
        public string CodeCoassureur { get; set; }
        public string Compagnie { get; set; }
        public bool IsAperitrice { get; set; }
        public double QuotePartPct { get; set; }
        public double Prime { get; set; }
        public double CommissionAperition { get; set; }
        public double FraisAperition { get; set; }
        public double CommissionIntermediaire { get; set; }
        public double Sinistre { get; set; }
    }

    public class CoassuranceCalculationResult
    {
        public double BasePrimeTotale { get; set; }
        public double BaseCommissionIntermediaire { get; set; }
        public double BaseSinistre { get; set; }

        public double PrimeSocabu { get; set; }
        public double CommissionIntermediaireSocabu { get; set; }
        public double SinistreSocabu { get; set; }
        public double TotalFraisAperitionSocabu { get; set; }
        public double TotalCommissionAperitionSocabu { get; set; }

        public List<CoassuranceLineShare> CoassureurShares { get; set; } = new List<CoassuranceLineShare>();
    }

    public class DocumentLineContext
    {
        public int LineNum { get; set; }
        public string Garantie { get; set; }           // ItemCode / CoverCode (ex: LFHC-001)
        public string CategorieAssurance { get; set; } // ex: Assurance Décès, Frais de gestion
        public double PrimeNette { get; set; }
        public double MontantCommission { get; set; }
        public string CodeEstimation { get; set; }     // ex: PREST-001..PREST-011
        public double MontantEstimation { get; set; }
    }

    public class CoassuranceDocumentContext
    {
        public SourceDocumentType SourceType { get; set; }
        public int DocEntry { get; set; }
        public string DocNum { get; set; }
        public int LineNum { get; set; }               // Pour OSCL (ligne d'estimation)
        public int BaseOrdrDocEntry { get; set; }
        public string Serie { get; set; }              // ex: 95-NEW-LFH, 98-REM-LFH, FAC-LFH
        public string NumPolice { get; set; }
        public string CardCodeSouscripteur { get; set; }
        public string CardCodeCommissionCoass { get; set; }
        public string CardCodeLieAuCompte { get; set; }
        public DateTime DocDate { get; set; } = DateTime.Today;

        public CoassuranceType TypeCoassurance { get; set; }
        public int ConventionDocEntry { get; set; }

        public string TypeAffaire { get; set; }        // ex: Direct-Endirect, Inward-Viaintermediaire, Via Intermédiaire
        public string TypeIntermediaire { get; set; }  // ex: COURTIERS, AGENTSGENERAUX...
        public string TypeContrat { get; set; }        // ex: Individual-Individuel, Group-Groupe
        public string Frequence { get; set; }          // ex: 0-Unique, Annuelle, Mensuelle, Autre
        public string CodeJE { get; set; }             // ex: IV, ID, IM, IE, ICC, IC, GV...
        public string TypeOperation { get; set; }      // ex: Invoice
        public bool IsCancellation { get; set; }

        public double PrimeTotale { get; set; }
        public double TotalCommissionIntermediaire { get; set; }
        public double MontantEstimation { get; set; }

        public List<DocumentLineContext> Lines { get; set; } = new List<DocumentLineContext>();
    }

    public class AccountingRuleHeader
    {
        public int DocEntry { get; set; }
        public RuleType TypeRegle { get; set; }
        public bool Actif { get; set; }
        public bool Aperitrice { get; set; }
        public string Description { get; set; }
        public List<AccountingRuleLine> Lines { get; set; } = new List<AccountingRuleLine>();
    }

    public class AccountingRuleLine
    {
        public string TypeAffaire { get; set; }
        public string SerieSource { get; set; }
        public string Garantie { get; set; }
        public string Frequence { get; set; }
        public string CategorieAssurance { get; set; }
        public string TypeOperation { get; set; }
        public string TypeContrat { get; set; }
        public string CodeJE { get; set; }
        public string TypeIntermediaire { get; set; }
        public string CodeEstimation { get; set; }
        public string DebitCredit { get; set; }        // DEBIT / CREDIT
        public string TypeSelection { get; set; }      // COMPTE / PARTENAIRE
        public string Compte { get; set; }             // ex: 70112000
        public string SourceMontant { get; set; }      // PRIME, MONTANTQUOTE-PARTCOMPAGNIE, COMMISSIONINTERMEDIAIRE, MONTANTFRAISAPERITION, QUOTE-PARTSINISTRE
        public string Signe { get; set; }              // + / -
        public string RolePartenaire { get; set; }     // BPCOASSUREUR, BPCOASSUREURAPERITEUR, BPSOUSCRIPTEUR, BPCommissionCoassurance, BPLIEAUCOMPTE
        public bool IsCancellationRule { get; set; }   // POUR ANNULATION
    }

    public class CoassuranceLogEntry
    {
        public string SourceType { get; set; }
        public int SourceDocEntry { get; set; }
        public string SourceSerie { get; set; }
        public int LineNum { get; set; }
        public string NumPolice { get; set; }
        public int ConventionDocEntry { get; set; }
        public string TypeCoassurance { get; set; }
        public string TypeRegle { get; set; }
        public int JournalEntryTransId { get; set; }
        public DateTime DateGeneration { get; set; }
    }
}
