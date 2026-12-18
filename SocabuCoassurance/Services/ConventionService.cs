using System;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Data;
using Socabu.Coassurance.Models;

namespace Socabu.Coassurance.Services
{
    internal class ConventionService
    {
        private readonly Company _co;

        public ConventionService(Company co)
        {
            _co = co;
        }

        public ConventionHeader GetByDocEntry(int docEntry)
        {
            if (docEntry <= 0) return null;

            ConventionHeader header = null;
            string sqlH = $@"
                SELECT ""DocEntry"", ""DocNum"", ""U_CODE_CONV"", ""U_NOM_CONV"", ""U_QP_COMP"",
                       ""U_APERITRICE"", ""U_TAUX_APER"", ""U_DATE_DEB"", ""U_DATE_FIN"",
                       ""U_STATUT"", ""U_NUM_POLICE"", ""U_MNT_PRIME_SOC"", ""U_MNT_APER_SOC"",
                       ""U_MNT_SIN_SOC"", ""U_COMM_INT_SOC""
                FROM ""@SOC_CONV""
                WHERE ""DocEntry"" = {docEntry}";

            var rsH = SqlHelper.Query(_co, sqlH);
            try
            {
                if (rsH.EoF) return null;
                header = new ConventionHeader
                {
                    DocEntry = Convert.ToInt32(rsH.Fields.Item("DocEntry").Value),
                    DocNum = Convert.ToInt32(rsH.Fields.Item("DocNum").Value),
                    CodeConvention = Convert.ToString(rsH.Fields.Item("U_CODE_CONV").Value),
                    NomConvention = Convert.ToString(rsH.Fields.Item("U_NOM_CONV").Value),
                    QuotePartCompagnie = Convert.ToDouble(rsH.Fields.Item("U_QP_COMP").Value),
                    IsSocabuAperitrice = string.Equals(Convert.ToString(rsH.Fields.Item("U_APERITRICE").Value), "OUI", StringComparison.OrdinalIgnoreCase),
                    TauxAperition = Convert.ToDouble(rsH.Fields.Item("U_TAUX_APER").Value),
                    DateDebut = ToNullableDate(rsH.Fields.Item("U_DATE_DEB").Value),
                    DateFin = ToNullableDate(rsH.Fields.Item("U_DATE_FIN").Value),
                    Statut = Convert.ToString(rsH.Fields.Item("U_STATUT").Value),
                    NumPolice = Convert.ToString(rsH.Fields.Item("U_NUM_POLICE").Value),
                    MontantPrimeSocabu = Convert.ToDouble(rsH.Fields.Item("U_MNT_PRIME_SOC").Value),
                    MontantFraisAperitionSocabu = Convert.ToDouble(rsH.Fields.Item("U_MNT_APER_SOC").Value),
                    MontantSinistreSocabu = Convert.ToDouble(rsH.Fields.Item("U_MNT_SIN_SOC").Value),
                    CommissionIntermediaireSocabu = Convert.ToDouble(rsH.Fields.Item("U_COMM_INT_SOC").Value)
                };
            }
            finally
            {
                Marshal.ReleaseComObject(rsH);
            }

            string sqlL = $@"
                SELECT ""LineId"", ""U_CODE_COASS"", ""U_COMPAGNIE"", ""U_APERITRICE"",
                       ""U_QP_COASS"", ""U_SERIE"", ""U_ID_CONTRAT"", ""U_NUM_POLICE"",
                       ""U_PRIME_SOC"", ""U_PRIME_COASS"", ""U_COMM_APER"", ""U_FRAIS_APER"",
                       ""U_COMM_INT_SOC"", ""U_COMM_INT_COASS"", ""U_SIN_SOC"", ""U_SIN_COASS""
                FROM ""@SOC_CONV_L""
                WHERE ""DocEntry"" = {docEntry}
                ORDER BY ""LineId""";

            var rsL = SqlHelper.Query(_co, sqlL);
            try
            {
                while (!rsL.EoF)
                {
                    string code = Convert.ToString(rsL.Fields.Item("U_CODE_COASS").Value);
                    if (!string.IsNullOrWhiteSpace(code))
                    {
                        header.Lines.Add(new ConventionLine
                        {
                            LineId = Convert.ToInt32(rsL.Fields.Item("LineId").Value),
                            CodeCoassureur = code,
                            Compagnie = Convert.ToString(rsL.Fields.Item("U_COMPAGNIE").Value),
                            IsAperitrice = string.Equals(Convert.ToString(rsL.Fields.Item("U_APERITRICE").Value), "OUI", StringComparison.OrdinalIgnoreCase),
                            QuotePartCoassureur = Convert.ToDouble(rsL.Fields.Item("U_QP_COASS").Value),
                            Serie = Convert.ToString(rsL.Fields.Item("U_SERIE").Value),
                            IdContrat = Convert.ToString(rsL.Fields.Item("U_ID_CONTRAT").Value),
                            NumPolice = Convert.ToString(rsL.Fields.Item("U_NUM_POLICE").Value),
                            PrimeSocabu = Convert.ToDouble(rsL.Fields.Item("U_PRIME_SOC").Value),
                            PrimeCoassureur = Convert.ToDouble(rsL.Fields.Item("U_PRIME_COASS").Value),
                            CommissionAperition = Convert.ToDouble(rsL.Fields.Item("U_COMM_APER").Value),
                            FraisAperition = Convert.ToDouble(rsL.Fields.Item("U_FRAIS_APER").Value),
                            CommissionIntermediaireSocabu = Convert.ToDouble(rsL.Fields.Item("U_COMM_INT_SOC").Value),
                            CommissionIntermediaireCoassureur = Convert.ToDouble(rsL.Fields.Item("U_COMM_INT_COASS").Value),
                            SinistreSocabu = Convert.ToDouble(rsL.Fields.Item("U_SIN_SOC").Value),
                            SinistreCoassureur = Convert.ToDouble(rsL.Fields.Item("U_SIN_COASS").Value)
                        });
                    }
                    rsL.MoveNext();
                }
            }
            finally
            {
                Marshal.ReleaseComObject(rsL);
            }

            return header;
        }

        public string GetBusinessPartnerName(string cardCode)
        {
            if (string.IsNullOrWhiteSpace(cardCode)) return null;
            string sql = $"SELECT \"CardName\" FROM \"OCRD\" WHERE \"CardCode\" = '{SqlHelper.Escape(cardCode.Trim())}'";
            return SqlHelper.ExecuteScalar<string>(_co, sql, null);
        }

        public bool IsCodeConventionUnique(string codeConv, int excludeDocEntry = 0)
        {
            if (string.IsNullOrWhiteSpace(codeConv)) return false;
            string sql = $@"
                SELECT COUNT(*) FROM ""@SOC_CONV""
                WHERE ""U_CODE_CONV"" = '{SqlHelper.Escape(codeConv.Trim())}'
                  AND ""DocEntry"" <> {excludeDocEntry}";
            return SqlHelper.ExecuteScalar<int>(_co, sql, 0) == 0;
        }

        private static DateTime? ToNullableDate(object value)
        {
            if (value == null || value == DBNull.Value) return null;
            var dt = Convert.ToDateTime(value);
            return dt.Year < 1900 ? (DateTime?)null : dt;
        }
    }
}
