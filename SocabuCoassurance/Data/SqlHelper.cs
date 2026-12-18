using System;
using System.Runtime.InteropServices;
using SAPbobsCOM;

namespace Socabu.Coassurance.Data
{
    internal static class SqlHelper
    {
        public static string Escape(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.Replace("'", "''");
        }

        public static bool IsHana(Company company)
        {
            return company.DbServerType == BoDataServerTypes.dst_HANADB;
        }

        public static Recordset Query(Company company, string sql)
        {
            var rs = (Recordset)company.GetBusinessObject(BoObjectTypes.BoRecordset);
            rs.DoQuery(sql);
            return rs;
        }

        public static T ExecuteScalar<T>(Company company, string sql, T defaultValue = default)
        {
            var rs = (Recordset)company.GetBusinessObject(BoObjectTypes.BoRecordset);
            try
            {
                rs.DoQuery(sql);
                if (rs.EoF) return defaultValue;
                object val = rs.Fields.Item(0).Value;
                if (val == null || val == DBNull.Value) return defaultValue;
                return (T)Convert.ChangeType(val, typeof(T));
            }
            finally
            {
                Marshal.ReleaseComObject(rs);
            }
        }
    }
}
