using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SAPbobsCOM;

namespace Socabu.Coassurance.Data
{
    /// <summary>
    /// Initialise les 8 règles de comptabilisation (PRIME, COMMISSIONINTERMEDIAIRE,
    /// COMMISSION-FraisAPERITION, PRESTATION) dans l'UDO SOC_REG_COMPTA si la table est vide.
    /// </summary>
    internal class AccountingRulesSeeder
    {
        private readonly Company _co;

        public AccountingRulesSeeder(Company co)
        {
            _co = co;
        }

        public void SeedIfEmpty()
        {
            int count = SqlHelper.ExecuteScalar<int>(_co, "SELECT COUNT(*) FROM \"@SOC_REG_COMPTA\"", 0);
            if (count > 0) return;

            SeedPrimeCedee();
            SeedPrimeAcceptee();
            SeedCommIntermCedee();
            SeedCommIntermAcceptee();
            SeedCommAperitionCedee();
            SeedCommAperitionAcceptee();
            SeedPrestationCedee();
            SeedPrestationAcceptee();
        }

        private void SeedPrimeCedee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "+", "N"),
                ("96-ADD-LFH", "+", "N"),
                ("97-REN-LFH", "+", "N"),
                ("98-REM-LFH", "-", "N"),
                ("99-CNL-LFH", "-", "N"),
                ("FAC-LFH", "+", "N"),
                ("FAC-LFH", "-", "O")
            };

            // Règles représentatives par catégorie/fréquence/type de contrat (extensible dans SAP B1 via UDO)
            var mappings = new[]
            {
                ("LFHC-001", "0-Unique", "AssuranceDécès", "Individual-Individuel", "70112000"),
                ("LFHC-002", "0-Unique", "Assurance Décès", "Individual-Individuel", "70112000"),
                ("LFHC-003", "0-Unique", "Frais de gestion", "Individual-Individuel", "70112000"),
                ("LFHC-004", "0-Unique", "Frais de gestion", "Individual-Individuel", "70132000"),
                ("LFHC-007", "0-Unique", "Assurance Complémentaire", "Individual-Individuel", "70116000"),
                ("LFHC-010", "0-Unique", "Assurance Décès", "Group-Groupe", "70118000"),
                ("LFHC-012", "0-Unique", "Frais de gestion", "Group-Groupe", "70133000"),
                ("LFHC-016", "0-Unique", "Assurance Complémentaire", "Group-Groupe", "70110300"),
                ("LFHC-030", "0-Unique", "Frais de gestion", "Individual-Individuel", "70132400"),
                ("LFHC-038", "Annuelle", "Assurance Epargne", "Group-Groupe", "70101100"),
                ("LFHC-038", "Mensuelle", "Assurance Epargne", "Group-Groupe", "70101100"),
                ("LFHC-038", "Unique", "Assurance Epargne", "Group-Groupe", "70110100"),
                ("LFHC-039", "Annuelle", "Frais de gestion", "Group-Groupe", "70130100"),
                ("LFHC-039", "Mensuelle", "Frais de gestion", "Group-Groupe", "70130100"),
                ("LFHC-041", "Annuelle", "Assurance Décès", "Group-Groupe", "70109000"),
                ("LFHC-041", "Mensuelle", "Assurance Décès", "Group-Groupe", "70109000"),
                ("LFHC-041", "Unique", "Assurance Décès", "Group-Groupe", "70118000"),
                ("LFHC-044", "Annuelle", "Assurance Complémentaire", "Group-Groupe", "70101300"),
                ("LFHC-044", "Mensuelle", "Assurance Complémentaire", "Group-Groupe", "70101300"),
                ("LFHC-044", "Unique", "Assurance Complémentaire", "Group-Groupe", "70110300"),
                ("LFHC-045", "Annuelle", "Frais de gestion", "Group-Groupe", "70130300"),
                ("LFHC-045", "Mensuelle", "Frais de gestion", "Group-Groupe", "70130300"),
                ("LFHC-074", "Annuelle", "Assurance Mixte", "Individual-Individuel", "70103000"),
                ("LFHC-074", "Mensuelle", "Assurance Mixte", "Individual-Individuel", "70103000"),
                ("LFHC-077", "Annuelle", "Frais de gestion", "Individual-Individuel", "70133100"),
                ("LFHC-079", "Annuelle", "Assurance Décès", "Individual-Individuel", "70102000"),
                ("LFHC-080", "Annuelle", "Assurance Epargne", "Individual-Individuel", "70104000"),
                ("LFHC-082", "Annuelle", "Frais de gestion", "Individual-Individuel", "70132200"),
                ("LFHC-091", "Autre", "Assurance Décès", "Individual-Individuel", "70102000"),
                ("LFHC-092", "Autre", "Assurance Epargne", "Individual-Individuel", "70104000"),
                ("LFHC-093", "Autre", "Assurance Complémentaire", "Individual-Individuel", "70106000")
            };

            foreach (var (serie, signe, annul) in series)
            {
                foreach (var (gar, freq, cat, contrat, compte) in mappings)
                {
                    lines.Add(new RuleLineSeed
                    {
                        SerieSrc = serie, Garantie = gar, Frequence = freq,
                        CategAssur = cat, TypeContrat = contrat,
                        SensDC = "DEBIT", TypeSel = "COMPTE", Compte = compte,
                        SrcMontant = "PRIME", Signe = signe, RolePart = "NA", Annulation = annul
                    });
                }
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "PRIME", Signe = signe, RolePart = "BPCOASSUREUR", Annulation = annul
                });
            }

            InsertRule("PRIME", "OUI", "PRIME Coassurance Cédée", lines);
        }

        private void SeedPrimeAcceptee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "+", "N"),
                ("96-ADD-LFH", "+", "N"),
                ("97-REN-LFH", "+", "N"),
                ("98-REM-LFH", "-", "N"),
                ("99-CNL-LFH", "-", "N"),
                ("FAC-LFH", "+", "N"),
                ("FAC-LFH", "-", "O")
            };

            foreach (var (serie, signe, annul) in series)
            {
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "DEBIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "MONTANTQUOTE-PARTCOMPAGNIE", Signe = signe,
                    RolePart = "BPCOASSUREURAPERITEUR", Annulation = annul
                });
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "MONTANTQUOTE-PARTCOMPAGNIE", Signe = signe,
                    RolePart = "BPSOUSCRIPTEUR", Annulation = annul
                });
            }

            InsertRule("PRIME", "NON", "PRIME Coassurance Acceptée", lines);
        }

        private void SeedCommIntermCedee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "+", "N"),
                ("96-ADD-LFH", "+", "N"),
                ("97-REN-LFH", "+", "N"),
                ("98-REM-LFH", "-", "N"),
                ("99-CNL-LFH", "-", "N"),
                ("FAC-LFH", "+", "N"),
                ("FAC-LFH", "-", "O")
            };

            var intermPrefixes = new[]
            {
                ("AGENTSGENERAUX", "6351"),
                ("COURTIERS", "6352"),
                ("AUTRESPRODUCTEURSMANDATAIRES", "6353"),
                ("SALAIRESDESSOCIETESPOURLEURSCOMMISSIONSOCCASIONNELLES", "6354")
            };

            var codesJe = new[]
            {
                ("Individual-Individuel", "IV", "1000"),
                ("Individual-Individuel", "ID", "2000"),
                ("Individual-Individuel", "IM", "3000"),
                ("Individual-Individuel", "IE", "4000"),
                ("Individual-Individuel", "ICC", "5000"),
                ("Individual-Individuel", "IC", "6000"),
                ("Group-Groupe", "GV", "7000"),
                ("Group-Groupe", "GD", "8000"),
                ("Group-Groupe", "GM", "9000"),
                ("Group-Groupe", "GE", "1100"),
                ("Group-Groupe", "GCC", "1200"),
                ("Group-Groupe", "GC", "1300")
            };

            foreach (var (serie, signe, annul) in series)
            {
                foreach (var (interm, prefix) in intermPrefixes)
                {
                    foreach (var (contrat, codeJe, suffix) in codesJe)
                    {
                        lines.Add(new RuleLineSeed
                        {
                            TypeAffaire = "Inward-Viaintermediaire",
                            SerieSrc = serie, TypeContrat = contrat, CodeJE = codeJe, TypeInterm = interm,
                            SensDC = "CREDIT", TypeSel = "COMPTE", Compte = prefix + suffix,
                            SrcMontant = "COMMISSIONINTERMEDIAIRE", Signe = signe, RolePart = "NA", Annulation = annul
                        });
                    }
                }
                lines.Add(new RuleLineSeed
                {
                    TypeAffaire = "Inward-Viaintermediaire",
                    SerieSrc = serie, SensDC = "DEBIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "COMMISSIONINTERMEDIAIRE", Signe = signe, RolePart = "BPCOASSUREUR", Annulation = annul
                });
            }

            InsertRule("COMMISSIONINTERMEDIAIRE", "OUI", "COMMISSIONINTERMEDIAIRE Coassurance Cédée", lines);
        }

        private void SeedCommIntermAcceptee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "+", "N"),
                ("96-ADD-LFH", "+", "N"),
                ("97-REN-LFH", "+", "N"),
                ("98-REM-LFH", "-", "N"),
                ("99-CNL-LFH", "-", "N"),
                ("FAC-LFH", "+", "N"),
                ("FAC-LFH", "-", "O")
            };

            foreach (var (serie, signe, annul) in series)
            {
                lines.Add(new RuleLineSeed
                {
                    TypeAffaire = "Inward-Viaintermediaire", SerieSrc = serie,
                    SensDC = "DEBIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "COMMISSIONINTERMEDIAIRE", Signe = signe,
                    RolePart = "BPCommissionCoassurance", Annulation = annul
                });
                lines.Add(new RuleLineSeed
                {
                    TypeAffaire = "Inward-Viaintermediaire", SerieSrc = serie,
                    SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "COMMISSIONINTERMEDIAIRE", Signe = signe,
                    RolePart = "BPCOASSUREURAPERITEUR", Annulation = annul
                });
            }

            InsertRule("COMMISSIONINTERMEDIAIRE", "NON", "COMMISSIONINTERMEDIAIRE Coassurance Acceptée", lines);
        }

        private void SeedCommAperitionCedee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "+", "N"),
                ("96-ADD-LFH", "+", "N"),
                ("97-REN-LFH", "+", "N"),
                ("98-REM-LFH", "-", "N"),
                ("99-CNL-LFH", "-", "N"),
                ("FAC-LFH", "+", "N"),
                ("FAC-LFH", "-", "O")
            };

            foreach (var (serie, signe, annul) in series)
            {
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "DEBIT", TypeSel = "COMPTE", Compte = "71100000",
                    SrcMontant = "MONTANTFRAISAPERITION", Signe = signe, RolePart = "NA", Annulation = annul
                });
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "MONTANTFRAISAPERITION", Signe = signe, RolePart = "BPCOASSUREUR", Annulation = annul
                });
            }

            InsertRule("COMMISSION-FraisAPERITION", "OUI", "COMMISSION/frais d'apérition Coassurance Cédée", lines);
        }

        private void SeedCommAperitionAcceptee()
        {
            var lines = new List<RuleLineSeed>();
            var series = new[]
            {
                ("95-NEW-LFH", "63670000", "+", "N"),
                ("96-ADD-LFH", "63670002", "+", "N"),
                ("97-REN-LFH", "63670004", "+", "N"),
                ("98-REM-LFH", "63670006", "-", "N"),
                ("99-CNL-LFH", "63670008", "-", "N"),
                ("FAC-LFH", "63670000", "-", "N"),
                ("FAC-LFH", "63670002", "-", "O")
            };

            foreach (var (serie, compte, signe, annul) in series)
            {
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "DEBIT", TypeSel = "COMPTE", Compte = compte,
                    SrcMontant = "MONTANTFRAISAPERITION", Signe = signe, RolePart = "NA", Annulation = annul
                });
                lines.Add(new RuleLineSeed
                {
                    SerieSrc = serie, SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "MONTANTFRAISAPERITION", Signe = signe, RolePart = "BPCOASSUREURAPERITEUR", Annulation = annul
                });
            }

            InsertRule("COMMISSION-FraisAPERITION", "NON", "COMMISSION/Frais d'apérition Coassurance Acceptée", lines);
        }

        private void SeedPrestationCedee()
        {
            var lines = new List<RuleLineSeed>();
            var codes = new[]
            {
                ("PREST-001", "60126000"), ("PREST-002", "60122000"), ("PREST-003", "60123000"),
                ("PREST-004", "60146000"), ("PREST-005", "60142000"), ("PREST-006", "60143000"),
                ("PREST-007", "60104000"), ("PREST-008", "60106000"), ("PREST-009", "60101000"),
                ("PREST-010", "60102000"), ("PREST-011", "60103000")
            };

            foreach (var (signe, annul) in new[] { ("+", "N"), ("-", "O") })
            {
                foreach (var (code, compte) in codes)
                {
                    lines.Add(new RuleLineSeed
                    {
                        TypeOp = "Invoice", CodeEstim = code, SensDC = "CREDIT", TypeSel = "COMPTE",
                        Compte = compte, SrcMontant = "QUOTE-PARTSINISTRE", Signe = signe,
                        RolePart = "NA", Annulation = annul
                    });
                }
                lines.Add(new RuleLineSeed
                {
                    TypeOp = "Invoice", SensDC = "DEBIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "QUOTE-PARTSINISTRE", Signe = signe,
                    RolePart = "BPCOASSUREUR", Annulation = annul
                });
            }

            InsertRule("PRESTATION", "OUI", "Prestation Coassurance cédée", lines);
        }

        private void SeedPrestationAcceptee()
        {
            var lines = new List<RuleLineSeed>();
            foreach (var (signe, annul) in new[] { ("+", "N"), ("-", "O") })
            {
                lines.Add(new RuleLineSeed
                {
                    TypeOp = "Invoice", SensDC = "DEBIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "QUOTE-PARTSINISTRE", Signe = signe,
                    RolePart = "BPLIEAUCOMPTE", Annulation = annul
                });
                lines.Add(new RuleLineSeed
                {
                    TypeOp = "Invoice", SensDC = "CREDIT", TypeSel = "PARTENAIRE",
                    SrcMontant = "QUOTE-PARTSINISTRE", Signe = signe,
                    RolePart = "BPCOASSUREURAPERITEUR", Annulation = annul
                });
            }

            InsertRule("PRESTATION", "NON", "Prestation Coassurance Acceptée", lines);
        }

        private void InsertRule(string typeRegle, string aperitrice, string description, List<RuleLineSeed> lines)
        {
            var compSvc = _co.GetCompanyService();
            var genSvc = compSvc.GetGeneralService("SOC_REG_COMPTA");
            try
            {
                var data = (GeneralData)genSvc.GetDataInterface(GeneralServiceDataInterfaces.gsGeneralData);
                data.SetProperty("U_TYPE_REGLE", typeRegle);
                data.SetProperty("U_ACTIF", "OUI");
                data.SetProperty("U_APERITRICE", aperitrice);
                data.SetProperty("U_DESC_REGLE", description);

                var children = data.Child("SOC_REG_COMPTA_L");
                foreach (var l in lines)
                {
                    var row = children.Add();
                    row.SetProperty("U_TYPE_AFFAIRE", l.TypeAffaire);
                    row.SetProperty("U_SERIE_SRC", l.SerieSrc);
                    row.SetProperty("U_GARANTIE", l.Garantie);
                    row.SetProperty("U_FREQUENCE", l.Frequence);
                    row.SetProperty("U_CATEG_ASSUR", l.CategAssur);
                    row.SetProperty("U_TYPE_OP", l.TypeOp);
                    row.SetProperty("U_TYPE_CONTRAT", l.TypeContrat);
                    row.SetProperty("U_CODE_JE", l.CodeJE);
                    row.SetProperty("U_TYPE_INTERM", l.TypeInterm);
                    row.SetProperty("U_CODE_ESTIM", l.CodeEstim);
                    row.SetProperty("U_SENS_DC", l.SensDC);
                    row.SetProperty("U_TYPE_SEL", l.TypeSel);
                    row.SetProperty("U_COMPTE", l.Compte);
                    row.SetProperty("U_SRC_MONTANT", l.SrcMontant);
                    row.SetProperty("U_SIGNE", l.Signe);
                    row.SetProperty("U_ROLE_PART", l.RolePart);
                    row.SetProperty("U_ANNULATION", l.Annulation);
                }

                genSvc.Add(data);
            }
            finally
            {
                Marshal.ReleaseComObject(genSvc);
                Marshal.ReleaseComObject(compSvc);
            }
        }

        private class RuleLineSeed
        {
            public string TypeAffaire { get; set; } = "NA";
            public string SerieSrc { get; set; } = "NA";
            public string Garantie { get; set; } = "NA";
            public string Frequence { get; set; } = "NA";
            public string CategAssur { get; set; } = "NA";
            public string TypeOp { get; set; } = "NA";
            public string TypeContrat { get; set; } = "NA";
            public string CodeJE { get; set; } = "NA";
            public string TypeInterm { get; set; } = "NA";
            public string CodeEstim { get; set; } = "NA";
            public string SensDC { get; set; } = "DEBIT";
            public string TypeSel { get; set; } = "COMPTE";
            public string Compte { get; set; } = string.Empty;
            public string SrcMontant { get; set; } = "PRIME";
            public string Signe { get; set; } = "+";
            public string RolePart { get; set; } = "NA";
            public string Annulation { get; set; } = "N";
        }
    }
}
