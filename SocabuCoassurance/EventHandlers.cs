using SAPbobsCOM;
using SAPbouiCOM;

namespace Socabu.Coassurance
{
    internal class EventHandlers
    {
        private readonly SAPbouiCOM.Application _app;
        private readonly CoassuranceService _svc;

        public EventHandlers(SAPbouiCOM.Application app, Company co)
        {
            _app = app; _svc = new CoassuranceService(co);
        }

        public void Register()
        {
            _app.FormDataEvent += OnFormData;
            _app.AppEvent += OnAppEvent;
        }

        private void OnAppEvent(BoAppEventTypes t)
        {
            if (t == BoAppEventTypes.aet_ShutDown || t == BoAppEventTypes.aet_CompanyChanged || t == BoAppEventTypes.aet_ServerTerminition)
                System.Windows.Forms.Application.Exit();
        }

        // Commande client (139) : contrôle des quotes-parts à la mise à jour.
        // Facture client (133) : reprise du lien coassurance depuis la commande de base.
        private void OnFormData(ref BusinessObjectInfo info, out bool bubble)
        {
            bubble = true;
            if (info.BeforeAction || !info.ActionSuccess) return;
            if (info.EventType != BoEventTypes.et_FORM_DATA_ADD) return;

            if (info.Type == "17") // ORDR : message d'information si coassurance sans quotes-parts valides
            {
                var shares = _svc.GetShares(KeyOf(info));
                var form = _app.Forms.Item(info.FormUID);
                var flag = ((EditText)form.Items.Item("U_SOC_COASS").Specific).String;
                if (flag == "Y")
                {
                    string err = _svc.Validate(shares);
                    if (err != null)
                        _app.StatusBar.SetText("Coassurance : " + err, BoMessageTime.bmt_Medium, BoStatusBarMessageType.smt_Warning);
                }
            }
        }

        private static int KeyOf(BusinessObjectInfo info)
        {
            var doc = new System.Xml.XmlDocument();
            doc.LoadXml(info.ObjectKey);
            return int.Parse(doc.SelectSingleNode("//DocEntry").InnerText);
        }
    }
}
