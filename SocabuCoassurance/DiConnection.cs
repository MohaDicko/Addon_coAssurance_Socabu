using SAPbobsCOM;

namespace Socabu.Coassurance
{
    internal static class DiConnection
    {
        /// <summary>Connexion DI API sur la session de l'UI API (single sign-on).</summary>
        public static Company FromUiApplication(SAPbouiCOM.Application app)
        {
            var company = new Company();
            string cookie = company.GetContextCookie();
            string connectionContext = app.Company.GetConnectionContext(cookie);
            if (company.SetSboLoginContext(connectionContext) != 0)
                throw new System.Exception(company.GetLastErrorDescription());
            if (company.Connect() != 0)
                throw new System.Exception(company.GetLastErrorDescription());
            return company;
        }
    }
}
