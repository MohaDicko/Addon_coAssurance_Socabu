using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using SAPbobsCOM;

namespace Socabu.Coassurance
{
    internal class Share
    {
        public string Coassureur;
        public double QuotePart;      // %
        public double CommAperition;  // %
        public char Role;             // A / C
    }

    internal class CoassuranceService
    {
        private readonly Company _co;
        public CoassuranceService(Company co) { _co = co; }

        public List<Share> GetShares(int orderDocEntry)
        {
            var list = new List<Share>();
            var rs = (Recordset)_co.GetBusinessObject(BoObjectTypes.BoRecordset);
            try
            {
                rs.DoQuery($"SELECT \"U_COASSUREUR\",\"U_QUOTE_PART\",\"U_COMM_APERITION\",\"U_ROLE\" FROM \"@SOC_COASS\" WHERE \"U_ORDER_DOCENTRY\"={orderDocEntry}");
                while (!rs.EoF)
                {
                    list.Add(new Share
                    {
                        Coassureur = (string)rs.Fields.Item(0).Value,
                        QuotePart = Convert.ToDouble(rs.Fields.Item(1).Value),
                        CommAperition = Convert.ToDouble(rs.Fields.Item(2).Value),
                        Role = ((string)rs.Fields.Item(3).Value).FirstOrDefault()
                    });
                    rs.MoveNext();
                }
            }
            finally { Marshal.ReleaseComObject(rs); }
            return list;
        }

        /// <summary>Règles : total = 100 %, un seul apériteur, pas de doublon de coassureur.</summary>
        public string Validate(IList<Share> shares)
        {
            if (shares.Count == 0) return "Aucune quote-part définie.";
            if (Math.Abs(shares.Sum(s => s.QuotePart) - 100.0) > 0.0001) return "Le total des quotes-parts doit être égal à 100 %.";
            if (shares.Count(s => s.Role == 'A') != 1) return "Un seul apériteur est requis.";
            if (shares.Select(s => s.Coassureur).Distinct().Count() != shares.Count) return "Coassureur en double.";
            return null;
        }

        /// <summary>Montant revenant à chaque coassureur (prime × quote-part, net de la commission d'apérition pour les non-apériteurs).</summary>
        public Dictionary<string, double> Distribute(double amount, IList<Share> shares)
        {
            var res = new Dictionary<string, double>();
            foreach (var s in shares)
            {
                double part = amount * s.QuotePart / 100.0;
                if (s.Role == 'C') part -= part * s.CommAperition / 100.0;
                res[s.Coassureur] = Math.Round(part, 2);
            }
            return res;
        }

        /// <summary>Propage coassurance et lien commande d'origine de la commande vers la facture.</summary>
        public void LinkInvoiceToOrder(int invoiceDocEntry, int orderDocEntry)
        {
            var inv = (Documents)_co.GetBusinessObject(BoObjectTypes.oInvoices);
            try
            {
                if (!inv.GetByKey(invoiceDocEntry)) return;
                inv.UserFields.Fields.Item("U_SOC_COASS").Value = "Y";
                inv.UserFields.Fields.Item("U_SOC_ORDER").Value = orderDocEntry;
                if (inv.Update() != 0) throw new Exception(_co.GetLastErrorDescription());
            }
            finally { Marshal.ReleaseComObject(inv); }
        }
    }
}
