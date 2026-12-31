using System;
using System.Collections.Generic;
using Socabu.Coassurance.Models;
using Socabu.Coassurance.Services;
using Xunit;

namespace SocabuCoassurance.Tests
{
    public class CoassuranceCalculatorTests
    {
        private static ConventionHeader BuildValidConvention(bool isSocabuAperitrice)
        {
            return new ConventionHeader
            {
                DocEntry = 1,
                CodeConvention = "CONV-001",
                NomConvention = "Convention Test",
                QuotePartCompagnie = 60.0,
                IsSocabuAperitrice = isSocabuAperitrice,
                TauxAperition = 10.0,
                DateDebut = new DateTime(2026, 1, 1),
                DateFin = new DateTime(2026, 12, 31),
                Statut = "Actif",
                NumPolice = "POL-2026-01",
                Lines = new List<ConventionLine>
                {
                    new ConventionLine
                    {
                        LineId = 1,
                        CodeCoassureur = "COASS-A",
                        Compagnie = "Assureur A",
                        IsAperitrice = !isSocabuAperitrice,
                        QuotePartCoassureur = 40.0
                    }
                }
            };
        }

        private static CoassuranceDocumentContext BuildValidOrdrContext(CoassuranceType type)
        {
            return new CoassuranceDocumentContext
            {
                SourceType = SourceDocumentType.ORDR,
                DocEntry = 100,
                NumPolice = "POL-2026-01",
                TypeCoassurance = type,
                ConventionDocEntry = 1,
                TypeAffaire = "Via Intermédiaire",
                PrimeTotale = 1000.0,
                TotalCommissionIntermediaire = 100.0
            };
        }

        [Fact]
        public void ValidateConvention_ReturnsNull_WhenValid()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            Assert.Null(CoassuranceCalculator.ValidateConvention(conv));
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenQuotePartsDoNotSumTo100()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.Lines[0].QuotePartCoassureur = 30.0; // Total = 90%

            string err = CoassuranceCalculator.ValidateConvention(conv);
            Assert.NotNull(err);
            Assert.StartsWith("C06", err);
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenDuplicateCoassureur()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.Lines[0].QuotePartCoassureur = 20.0;
            conv.Lines.Add(new ConventionLine
            {
                LineId = 2,
                CodeCoassureur = "coass-a",
                IsAperitrice = false,
                QuotePartCoassureur = 20.0
            });

            string err = CoassuranceCalculator.ValidateConvention(conv);
            Assert.NotNull(err);
            Assert.StartsWith("C07", err);
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenTwoAperitrices()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.Lines[0].IsAperitrice = true;

            string err = CoassuranceCalculator.ValidateConvention(conv);
            Assert.NotNull(err);
            Assert.StartsWith("C05", err);
        }

        [Fact]
        public void ValidateDocument_ReturnsError_WhenPoliceMismatch()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            var ctx = BuildValidOrdrContext(CoassuranceType.Cedee);
            ctx.NumPolice = "POL-AUTRE";

            string err = CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv);
            Assert.NotNull(err);
            Assert.Contains("Incohérence N° Police", err);
        }

        [Fact]
        public void Calculate_Cedee_SocabuAperitrice_ComputesSharesAndCommissionAperition()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            var ctx = BuildValidOrdrContext(CoassuranceType.Cedee);

            var res = CoassuranceCalculator.Calculate(ctx, conv);

            // Base 100% = 1000, QP SOCABU = 60% -> 600, COASS-A = 40% -> 400
            Assert.Equal(600.0, res.PrimeSocabu);
            Assert.Equal(60.0, res.CommissionIntermediaireSocabu);
            Assert.Equal(0.0, res.TotalFraisAperitionSocabu);

            Assert.Single(res.CoassureurShares);
            var share = res.CoassureurShares[0];
            Assert.Equal(400.0, share.Prime);
            Assert.Equal(40.0, share.CommissionAperition); // 10% de 400
            Assert.Equal(0.0, share.FraisAperition);
            Assert.Equal(40.0, share.CommissionIntermediaire);
            Assert.Equal(40.0, res.TotalCommissionAperitionSocabu);
        }

        [Fact]
        public void Calculate_Acceptee_NonAperitrice_ScalesFromSocabuBase()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: false);
            var ctx = BuildValidOrdrContext(CoassuranceType.Acceptee);
            // Document SOCABU = 600 (60% de 1000)
            ctx.PrimeTotale = 600.0;
            ctx.TotalCommissionIntermediaire = 60.0;
            ctx.TypeAffaire = "Direct-Endirect"; // Pas via intermédiaire => comm interm = 0

            var res = CoassuranceCalculator.Calculate(ctx, conv);

            Assert.Equal(600.0, res.PrimeSocabu);
            Assert.Equal(0.0, res.CommissionIntermediaireSocabu);
            Assert.Equal(60.0, res.TotalFraisAperitionSocabu); // 10% de 600

            Assert.Single(res.CoassureurShares);
            var share = res.CoassureurShares[0];
            Assert.Equal(400.0, share.Prime);
            Assert.Equal(60.0, share.FraisAperition);
            Assert.Equal(0.0, share.CommissionAperition);
        }

        [Fact]
        public void Calculate_OsclSinistre_ComputesSinistreShares()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            var ctx = new CoassuranceDocumentContext
            {
                SourceType = SourceDocumentType.OSCL,
                DocEntry = 50,
                NumPolice = "POL-2026-01",
                TypeCoassurance = CoassuranceType.Cedee,
                ConventionDocEntry = 1,
                MontantEstimation = 5000.0
            };

            var res = CoassuranceCalculator.Calculate(ctx, conv);

            Assert.Equal(3000.0, res.SinistreSocabu);
            Assert.Single(res.CoassureurShares);
            Assert.Equal(2000.0, res.CoassureurShares[0].Sinistre);
        }

        [Fact]
        public void ValidateDocument_ReturnsError_WhenBeforeDateDebut()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.DateDebut = new DateTime(2026, 2, 1);
            var ctx = BuildValidOrdrContext(CoassuranceType.Cedee);
            ctx.DocDate = new DateTime(2026, 1, 15);

            string err = CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv);
            Assert.NotNull(err);
            Assert.StartsWith("C04", err);
        }

        [Fact]
        public void ValidateDocument_ReturnsError_WhenAfterDateFin()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.DateDebut = new DateTime(2026, 1, 1);
            conv.DateFin = new DateTime(2026, 12, 31);
            var ctx = BuildValidOrdrContext(CoassuranceType.Cedee);
            ctx.DocDate = new DateTime(2027, 1, 5);

            string err = CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv);
            Assert.NotNull(err);
            Assert.StartsWith("C04", err);
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenNomConventionMissing()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.NomConvention = " ";

            string err = CoassuranceCalculator.ValidateConvention(conv);
            Assert.NotNull(err);
            Assert.StartsWith("C01", err);
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenDatesMissingOrInverted()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.DateFin = null;
            Assert.StartsWith("C04", CoassuranceCalculator.ValidateConvention(conv));

            conv.DateDebut = new DateTime(2026, 6, 1);
            conv.DateFin = new DateTime(2026, 5, 1);
            Assert.StartsWith("C04", CoassuranceCalculator.ValidateConvention(conv));
        }

        [Fact]
        public void ValidateConvention_AllowsSameStartAndEndDate()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.DateDebut = new DateTime(2026, 6, 1);
            conv.DateFin = new DateTime(2026, 6, 1);
            Assert.Null(CoassuranceCalculator.ValidateConvention(conv));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-10)]
        [InlineData(105)]
        public void ValidateConvention_ReturnsError_WhenQuotePartOutOfRange(double qp)
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            conv.QuotePartCompagnie = qp;
            Assert.StartsWith("C02", CoassuranceCalculator.ValidateConvention(conv));
        }

        [Fact]
        public void ValidateConvention_ReturnsError_WhenNoCoassureurOrNoAperitriceWhenNonAperitrice()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: false);
            conv.Lines[0].IsAperitrice = false;
            Assert.StartsWith("C05", CoassuranceCalculator.ValidateConvention(conv));

            conv.Lines.Clear();
            Assert.StartsWith("C03", CoassuranceCalculator.ValidateConvention(conv));
        }

        [Fact]
        public void ValidateDocument_ReturnsError_WhenInactiveOrMissingTypeOrZeroAmount()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: true);
            var ctx = BuildValidOrdrContext(CoassuranceType.None);
            Assert.StartsWith("C02", CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv));

            ctx.TypeCoassurance = CoassuranceType.Cedee;
            conv.Statut = "Inactif";
            Assert.StartsWith("C04", CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv));

            conv.Statut = "Actif";
            ctx.PrimeTotale = 0;
            Assert.StartsWith("C05", CoassuranceCalculator.ValidateDocumentBeforeCalculation(ctx, conv));
        }

        [Fact]
        public void Calculate_MultipleCoassureurs_Cedee_DistributesAllShares()
        {
            var conv = new ConventionHeader
            {
                DocEntry = 2,
                CodeConvention = "CONV-MULTI",
                NomConvention = "Multi Coassureurs",
                QuotePartCompagnie = 50.0,
                IsSocabuAperitrice = true,
                TauxAperition = 10.0,
                DateDebut = new DateTime(2026, 1, 1),
                DateFin = new DateTime(2026, 12, 31),
                Statut = "Actif",
                Lines = new List<ConventionLine>
                {
                    new ConventionLine { LineId = 1, CodeCoassureur = "COASS-A", QuotePartCoassureur = 30.0 },
                    new ConventionLine { LineId = 2, CodeCoassureur = "COASS-B", QuotePartCoassureur = 20.0 }
                }
            };
            var ctx = BuildValidOrdrContext(CoassuranceType.Cedee);
            ctx.NumPolice = null;
            ctx.PrimeTotale = 2000.0;
            ctx.TotalCommissionIntermediaire = 200.0;

            var res = CoassuranceCalculator.Calculate(ctx, conv);

            Assert.Equal(1000.0, res.PrimeSocabu);
            Assert.Equal(100.0, res.CommissionIntermediaireSocabu);
            Assert.Equal(2, res.CoassureurShares.Count);
            Assert.Equal(600.0, res.CoassureurShares[0].Prime);
            Assert.Equal(60.0, res.CoassureurShares[0].CommissionAperition);
            Assert.Equal(400.0, res.CoassureurShares[1].Prime);
            Assert.Equal(40.0, res.CoassureurShares[1].CommissionAperition);
            Assert.Equal(100.0, res.TotalCommissionAperitionSocabu);
        }

        [Fact]
        public void Calculate_Acceptee_MultipleCoassureurs_FraisAperitionOnlyOnAperiteur()
        {
            var conv = new ConventionHeader
            {
                DocEntry = 3,
                CodeConvention = "CONV-ACC",
                NomConvention = "Acceptée Multi",
                QuotePartCompagnie = 40.0,
                IsSocabuAperitrice = false,
                TauxAperition = 10.0,
                DateDebut = new DateTime(2026, 1, 1),
                DateFin = new DateTime(2026, 12, 31),
                Statut = "Actif",
                Lines = new List<ConventionLine>
                {
                    new ConventionLine { LineId = 1, CodeCoassureur = "APER-1", IsAperitrice = true, QuotePartCoassureur = 40.0 },
                    new ConventionLine { LineId = 2, CodeCoassureur = "COASS-2", IsAperitrice = false, QuotePartCoassureur = 20.0 }
                }
            };
            var ctx = BuildValidOrdrContext(CoassuranceType.Acceptee);
            ctx.NumPolice = null;
            ctx.PrimeTotale = 400.0; // Part SOCABU = 40% -> base 100% = 1000
            ctx.TypeAffaire = "Inward-Viaintermediaire";
            ctx.TotalCommissionIntermediaire = 40.0; // Base 100% = 100

            var res = CoassuranceCalculator.Calculate(ctx, conv);

            Assert.Equal(400.0, res.PrimeSocabu);
            Assert.Equal(40.0, res.TotalFraisAperitionSocabu);
            Assert.Equal(400.0, res.CoassureurShares[0].Prime);
            Assert.Equal(40.0, res.CoassureurShares[0].FraisAperition);
            Assert.Equal(200.0, res.CoassureurShares[1].Prime);
            Assert.Equal(0.0, res.CoassureurShares[1].FraisAperition);
            Assert.Equal(20.0, res.CoassureurShares[1].CommissionIntermediaire);
        }

        [Fact]
        public void Calculate_OsclSinistre_Acceptee_ScalesFromSocabuBase()
        {
            var conv = BuildValidConvention(isSocabuAperitrice: false); // 60% SOCABU, 40% COASS-A
            var ctx = new CoassuranceDocumentContext
            {
                SourceType = SourceDocumentType.OSCL,
                DocEntry = 51,
                NumPolice = "POL-2026-01",
                TypeCoassurance = CoassuranceType.Acceptee,
                ConventionDocEntry = 1,
                MontantEstimation = 600.0
            };

            var res = CoassuranceCalculator.Calculate(ctx, conv);
            Assert.Equal(600.0, res.SinistreSocabu);
            Assert.Equal(400.0, res.CoassureurShares[0].Sinistre);
        }
    }
}
