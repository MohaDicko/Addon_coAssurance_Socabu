using System;
using System.Globalization;
using SAPbobsCOM;
using SAPbouiCOM;
using Company = SAPbobsCOM.Company;
using Application = SAPbouiCOM.Application;
using Socabu.Coassurance.Models;
using Socabu.Coassurance.Services;
using Socabu.Coassurance.UI;

namespace Socabu.Coassurance
{
    internal class EventHandlers
    {
        private readonly Application _app;
        private readonly Company _co;
        private readonly CoassuranceOrchestrator _orchestrator;
        private readonly ConventionService _convSvc;
        private readonly DocumentContextReader _reader;

        public EventHandlers(Application app, Company co)
        {
            _app = app;
            _co = co;
            _orchestrator = new CoassuranceOrchestrator(co);
            _convSvc = new ConventionService(co);
            _reader = new DocumentContextReader(co);
        }

        public void Register()
        {
            _app.ItemEvent += OnItemEvent;
            _app.AppEvent += OnAppEvent;
        }

        private void OnAppEvent(BoAppEventTypes t)
        {
            if (t == BoAppEventTypes.aet_ShutDown ||
                t == BoAppEventTypes.aet_CompanyChanged ||
                t == BoAppEventTypes.aet_ServerTerminition)
            {
                System.Windows.Forms.Application.Exit();
            }
        }

        private void OnItemEvent(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;
            try
            {
                bool isOrdrUdfForm = pVal.FormTypeEx == "-" + UiConfig.FormOrdr;
                bool isTrackedForm = pVal.FormTypeEx == UiConfig.FormOrdr ||
                                     isOrdrUdfForm ||
                                     pVal.FormTypeEx == UiConfig.FormClaimEstimations ||
                                     pVal.FormTypeEx == UiConfig.FormEmissionPeriodique ||
                                     pVal.FormTypeEx == UiConfig.FormConvention;

                if (!isTrackedForm) return;

                if (isOrdrUdfForm)
                {
                    HandleOrdrUdfFormEvents(formUID, ref pVal, out bubble);
                    return;
                }

                bool isActionEvent = pVal.EventType == BoEventTypes.et_ITEM_PRESSED ||
                                     pVal.EventType == BoEventTypes.et_VALIDATE ||
                                     pVal.EventType == BoEventTypes.et_CHOOSE_FROM_LIST ||
                                     pVal.EventType == BoEventTypes.et_FORM_LOAD;

                if (!isActionEvent) return;

                using (DiagnosticLogger.Measure("EventHandlers", $"ItemEvent Form={pVal.FormTypeEx} Event={pVal.EventType} Item={pVal.ItemUID} Col={pVal.ColUID} Before={pVal.BeforeAction}", 800, onlyLogSlow: true))
                {
                    if (pVal.FormTypeEx == UiConfig.FormOrdr)
                        HandleOrdrEvents(formUID, ref pVal, out bubble);
                    else if (pVal.FormTypeEx == UiConfig.FormClaimEstimations)
                        HandleClaimEvents(formUID, ref pVal, out bubble);
                    else if (pVal.FormTypeEx == UiConfig.FormEmissionPeriodique)
                        HandleEmissionEvents(formUID, ref pVal, out bubble);
                    else if (pVal.FormTypeEx == UiConfig.FormConvention)
                        HandleConventionEvents(formUID, ref pVal, out bubble);
                }
            }
            catch (Exception ex)
            {
                bubble = false;
                DiagnosticLogger.Error("EventHandlers", $"Erreur OnItemEvent Form={pVal.FormTypeEx} Item={pVal.ItemUID} Event={pVal.EventType}", ex);
                _app.StatusBar.SetText("Coassurance : " + ex.Message,
                    BoMessageTime.bmt_Long, BoStatusBarMessageType.smt_Error);
            }
        }

        private void HandleOrdrUdfFormEvents(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;
            if (pVal.EventType == BoEventTypes.et_FORM_LOAD && !pVal.BeforeAction)
            {
                var udfForm = TryGetForm(formUID);
                if (udfForm != null) AttachConventionCfl(udfForm);
                return;
            }

            if (pVal.EventType == BoEventTypes.et_CHOOSE_FROM_LIST && !pVal.BeforeAction && pVal.ItemUID == UiConfig.UdfConv)
            {
                var cflEvent = (IChooseFromListEvent)pVal;
                var dt = cflEvent.SelectedObjects;
                if (dt == null || dt.Rows.Count == 0) return;

                string docEntryStr = Convert.ToString(dt.GetValue("DocEntry", 0))?.Trim();
                if (!int.TryParse(docEntryStr, out int convDocEntry) || convDocEntry <= 0) return;

                var udfForm = TryGetForm(formUID);
                if (udfForm != null)
                {
                    SetFormField(udfForm, UiConfig.UdfConv, docEntryStr);
                    var conv = _convSvc.GetByDocEntry(convDocEntry);
                    if (conv != null)
                    {
                        SetFormField(udfForm, UiConfig.UdfCoass, "OUI");
                        SetFormField(udfForm, UiConfig.UdfType, conv.IsSocabuAperitrice ? "Cédée" : "Acceptée");
                    }
                }
                return;
            }

            if (pVal.EventType == BoEventTypes.et_VALIDATE && !pVal.BeforeAction && pVal.ItemUID == UiConfig.UdfConv)
            {
                var udfForm = TryGetForm(formUID);
                if (udfForm == null) return;
                string raw = GetFormField(udfForm, UiConfig.UdfConv);
                if (int.TryParse(raw, out int convDocEntry) && convDocEntry > 0)
                {
                    var conv = _convSvc.GetByDocEntry(convDocEntry);
                    if (conv != null)
                    {
                        SetFormField(udfForm, UiConfig.UdfCoass, "OUI");
                        SetFormField(udfForm, UiConfig.UdfType, conv.IsSocabuAperitrice ? "Cédée" : "Acceptée");
                    }
                }
            }
        }

        private void AttachConventionCfl(Form form)
        {
            try
            {
                var item = form.Items.Item(UiConfig.UdfConv);
                if (item.Type != BoFormItemTypes.it_EDIT) return;

                var cfls = form.ChooseFromLists;
                bool exists = false;
                for (int i = 0; i < cfls.Count; i++)
                {
                    if (cfls.Item(i).UniqueID == "CFL_CONV") { exists = true; break; }
                }

                if (!exists)
                {
                    var cflParams = (ChooseFromListCreationParams)_app.CreateObject(BoCreatableObjectType.cot_ChooseFromListCreationParams);
                    cflParams.MultiSelection = false;
                    cflParams.ObjectType = "SOC_CONV";
                    cflParams.UniqueID = "CFL_CONV";
                    cfls.Add(cflParams);
                }

                var edit = (EditText)item.Specific;
                edit.ChooseFromListUID = "CFL_CONV";
                edit.ChooseFromListAlias = "DocEntry";
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warn("EventHandlers", $"Impossible d'attacher le CFL SOC_CONV sur {form.TypeEx}.{UiConfig.UdfConv} : {ex.Message}");
            }
        }

        private void HandleOrdrEvents(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;

            // Auto-alimentation du Type de coassurance (Cédée / Acceptée) lors du choix de la Convention
            if ((pVal.EventType == BoEventTypes.et_VALIDATE || pVal.EventType == BoEventTypes.et_CHOOSE_FROM_LIST)
                && !pVal.BeforeAction && pVal.ItemUID == UiConfig.UdfConv)
            {
                var form = TryGetForm(formUID);
                if (form == null) return;
                int convDocEntry = GetIntFromDataSource(form, "ORDR", UiConfig.UdfConv);
                if (convDocEntry > 0)
                {
                    var conv = _convSvc.GetByDocEntry(convDocEntry);
                    if (conv != null)
                    {
                        SetDataSourceField(form, "ORDR", UiConfig.UdfCoass, "OUI");
                        SetDataSourceField(form, "ORDR", UiConfig.UdfType, conv.IsSocabuAperitrice ? "Cédée" : "Acceptée");
                    }
                }
                return;
            }

            // Contrôle obligatoire à la création/màj d'un ORDR si Affaire en coassurance = OUI
            if (pVal.EventType == BoEventTypes.et_ITEM_PRESSED && pVal.BeforeAction && pVal.ItemUID == UiConfig.BtnSapOkAdd)
            {
                var formAdd = TryGetForm(formUID);
                if (formAdd != null && (formAdd.Mode == BoFormMode.fm_ADD_MODE || formAdd.Mode == BoFormMode.fm_UPDATE_MODE))
                {
                    string coassFlag = GetStringFromDataSource(formAdd, "ORDR", UiConfig.UdfCoass);
                    if (string.Equals(coassFlag, "OUI", StringComparison.OrdinalIgnoreCase))
                    {
                        string typeCoass = GetStringFromDataSource(formAdd, "ORDR", UiConfig.UdfType);
                        int convEntry = GetIntFromDataSource(formAdd, "ORDR", UiConfig.UdfConv);
                        if (string.IsNullOrWhiteSpace(typeCoass))
                        {
                            ShowError("C02 : Le Type de coassurance (Acceptée / Cédée) est obligatoire lorsque l'affaire est en coassurance.");
                            bubble = false;
                            return;
                        }
                        if (convEntry <= 0)
                        {
                            ShowError("C03 : Une Convention de coassurance valide est obligatoire lorsque l'affaire est en coassurance.");
                            bubble = false;
                            return;
                        }
                    }
                }
                return;
            }

            if (pVal.EventType != BoEventTypes.et_ITEM_PRESSED || !pVal.BeforeAction) return;
            if (pVal.ItemUID != UiConfig.BtnOrdrFinalize) return;

            var ordrForm = TryGetForm(formUID);
            if (ordrForm == null) return;
            int docEntry = GetIntFromDataSource(ordrForm, "ORDR", "DocEntry");
            if (docEntry <= 0)
            {
                ShowError("Veuillez enregistrer l'ORDR avant de cliquer sur Finalize.");
                bubble = false;
                return;
            }

            var ctx = _reader.ReadFromOrdr(docEntry);
            if (ctx == null) return; // Affaire en coassurance = NON

            string err = _orchestrator.Execute(ctx);
            if (err != null)
            {
                ShowError(err);
                bubble = false;
                return;
            }

            _app.StatusBar.SetText("Écritures de coassurance générées avec succès.",
                BoMessageTime.bmt_Short, BoStatusBarMessageType.smt_Success);
        }

        private void HandleClaimEvents(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;

            // Alimentation automatique des 3 champs coassurance lors de la saisie du N° Police
            if (pVal.EventType == BoEventTypes.et_VALIDATE && !pVal.BeforeAction && pVal.ItemUID == UiConfig.TxtClaimPolice)
            {
                var form = TryGetForm(formUID);
                if (form == null) return;
                string police = ((EditText)form.Items.Item(UiConfig.TxtClaimPolice).Specific).Value;
                var info = _reader.LookupCoassFromPolice(police);
                SetFormField(form, UiConfig.UdfCoass, info.CoassFlag);
                SetFormField(form, UiConfig.UdfType, info.TypeCoass);
                SetFormField(form, UiConfig.UdfConv, info.ConvDocEntry > 0 ? info.ConvDocEntry.ToString() : string.Empty);
                return;
            }

            // Déclencheur Finalize Invoice sur la ligne d'estimation sélectionnée
            if (pVal.EventType == BoEventTypes.et_ITEM_PRESSED && pVal.BeforeAction && pVal.ItemUID == UiConfig.BtnClaimFinalizeInv)
            {
                var form = TryGetForm(formUID);
                if (form == null) return;
                var matrix = (Matrix)form.Items.Item(UiConfig.MatrixClaimEstim).Specific;
                int selRow = matrix.GetNextSelectedRow(0, BoOrderType.ot_RowOrder);
                if (selRow <= 0)
                {
                    ShowError("Veuillez sélectionner une ligne d'estimation avant de lancer Finalize Invoice.");
                    bubble = false;
                    return;
                }

                string status = ((EditText)matrix.Columns.Item(UiConfig.ColClaimStatus).Cells.Item(selRow).Specific).Value;
                if (!status.StartsWith("Post", StringComparison.OrdinalIgnoreCase))
                {
                    ShowError("La ligne d'estimation doit obligatoirement être Postée avant la finalisation.");
                    bubble = false;
                    return;
                }

                string police = ((EditText)form.Items.Item(UiConfig.TxtClaimPolice).Specific).Value;
                var ordrInfo = _reader.LookupCoassFromPolice(police);
                if (!string.Equals(ordrInfo.CoassFlag, "OUI", StringComparison.OrdinalIgnoreCase))
                    return;

                string codeEstim = ((EditText)matrix.Columns.Item(UiConfig.ColClaimCodeEstim).Cells.Item(selRow).Specific).Value;
                double mntEstim = ParseDouble(((EditText)matrix.Columns.Item(UiConfig.ColClaimMontant).Cells.Item(selRow).Specific).Value);
                int claimDocEntry = GetIntFromDataSource(form, "OSCL", "callID");
                string customerCode = GetStringFromDataSource(form, "OSCL", "customer");

                var ctx = new CoassuranceDocumentContext
                {
                    SourceType = SourceDocumentType.OSCL,
                    DocEntry = claimDocEntry,
                    DocNum = claimDocEntry.ToString(),
                    LineNum = selRow,
                    BaseOrdrDocEntry = ordrInfo.OrdrDocEntry,
                    NumPolice = police,
                    CardCodeSouscripteur = customerCode,
                    TypeCoassurance = string.Equals(ordrInfo.TypeCoass, "Cédée", StringComparison.OrdinalIgnoreCase)
                        ? CoassuranceType.Cedee
                        : CoassuranceType.Acceptee,
                    ConventionDocEntry = ordrInfo.ConvDocEntry,
                    TypeOperation = "Invoice",
                    MontantEstimation = mntEstim
                };
                ctx.Lines.Add(new DocumentLineContext
                {
                    LineNum = selRow,
                    CodeEstimation = codeEstim,
                    MontantEstimation = mntEstim
                });

                string err = _orchestrator.Execute(ctx);
                if (err != null)
                {
                    ShowError(err);
                    bubble = false;
                    return;
                }

                _app.StatusBar.SetText("Écritures de coassurance sinistre générées avec succès.",
                    BoMessageTime.bmt_Short, BoStatusBarMessageType.smt_Success);
            }
        }

        private void HandleEmissionEvents(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;
            if (pVal.EventType != BoEventTypes.et_ITEM_PRESSED || pVal.BeforeAction) return;

            bool isGen = pVal.ItemUID == UiConfig.BtnEmissionGen;
            bool isAnnul = pVal.ItemUID == UiConfig.BtnEmissionAnnul;
            if (!isGen && !isAnnul) return;

            var form = _app.Forms.Item(formUID);
            int docEntry = GetIntFromDataSource(form, "OINV", "DocEntry");
            int baseOrdr = GetIntFromDataSource(form, "OINV", UiConfig.UdfOrder);
            if (docEntry <= 0 || baseOrdr <= 0) return;

            var baseCtx = _reader.ReadFromOrdr(baseOrdr);
            if (baseCtx == null) return; // Affaire en coassurance = NON

            baseCtx.SourceType = SourceDocumentType.EMISSION;
            baseCtx.DocEntry = docEntry;
            string invDocNum = GetStringFromDataSource(form, "OINV", "DocNum");
            if (!string.IsNullOrWhiteSpace(invDocNum))
                baseCtx.DocNum = invDocNum;
            double invTotal = ParseDouble(GetStringFromDataSource(form, "OINV", "DocTotal"));
            if (invTotal > 0)
                baseCtx.PrimeTotale = invTotal;
            baseCtx.Serie = "FAC-LFH";
            baseCtx.IsCancellation = isAnnul;

            string err = _orchestrator.Execute(baseCtx);
            if (err != null)
            {
                ShowError(err);
                bubble = false;
                return;
            }

            _app.StatusBar.SetText(isAnnul
                ? "Écritures d'annulation coassurance générées avec succès."
                : "Écritures coassurance émission périodique générées avec succès.",
                BoMessageTime.bmt_Short, BoStatusBarMessageType.smt_Success);
        }

        private void HandleConventionEvents(string formUID, ref ItemEvent pVal, out bool bubble)
        {
            bubble = true;

            // Auto-remplissage du nom de compagnie (OCRD.CardName) lors de la saisie du Code Coassureur
            if ((pVal.EventType == BoEventTypes.et_VALIDATE || pVal.EventType == BoEventTypes.et_CHOOSE_FROM_LIST)
                && !pVal.BeforeAction && pVal.ColUID == "U_CODE_COASS" && pVal.Row > 0)
            {
                var form = TryGetForm(formUID);
                if (form == null) return;
                var matrix = (Matrix)form.Items.Item(pVal.ItemUID).Specific;
                string code = ((EditText)matrix.Columns.Item("U_CODE_COASS").Cells.Item(pVal.Row).Specific).Value?.Trim();
                if (!string.IsNullOrWhiteSpace(code))
                {
                    string cardName = _convSvc.GetBusinessPartnerName(code);
                    if (!string.IsNullOrWhiteSpace(cardName))
                    {
                        ((EditText)matrix.Columns.Item("U_COMPAGNIE").Cells.Item(pVal.Row).Specific).Value = cardName;
                    }
                }
                return;
            }

            // Confirmation à la fermeture si modifications non enregistrées
            if (pVal.EventType == BoEventTypes.et_ITEM_PRESSED && pVal.BeforeAction && pVal.ItemUID == UiConfig.BtnSapCancelClose)
            {
                var form = TryGetForm(formUID);
                if (form != null && (form.Mode == BoFormMode.fm_ADD_MODE || form.Mode == BoFormMode.fm_UPDATE_MODE))
                {
                    int choice = _app.MessageBox(
                        "Des modifications n'ont pas été enregistrées. Voulez-vous quitter sans enregistrer ?",
                        2, "Oui", "Non");
                    if (choice != 1) bubble = false;
                }
                return;
            }

            // Validation C01–C08 au clic sur Créer / Mettre à jour
            if (pVal.EventType == BoEventTypes.et_ITEM_PRESSED && pVal.BeforeAction && pVal.ItemUID == UiConfig.BtnSapOkAdd)
            {
                var form = TryGetForm(formUID);
                if (form == null || (form.Mode != BoFormMode.fm_ADD_MODE && form.Mode != BoFormMode.fm_UPDATE_MODE))
                    return;

                var conv = ReadConventionFromForm(form);
                string err = CoassuranceCalculator.ValidateConvention(conv);
                if (err == null && !_convSvc.IsCodeConventionUnique(conv.CodeConvention, conv.DocEntry))
                    err = "C01 : Ce Code Convention existe déjà.";

                if (err != null)
                {
                    ShowError(err);
                    bubble = false;
                }
            }
        }

        private static ConventionHeader ReadConventionFromForm(Form form)
        {
            // Forcer le vidage de la matrice vers le DBDataSource avant lecture (indispensable en BeforeAction)
            for (int idx = 0; idx < form.Items.Count; idx++)
            {
                var item = form.Items.Item(idx);
                if (item.Type == BoFormItemTypes.it_MATRIX)
                {
                    try { ((Matrix)item.Specific).FlushToDataSource(); }
                    catch { /* Ignorer si matrice en lecture seule */ }
                }
            }

            var dsH = form.DataSources.DBDataSources.Item("@SOC_CONV");
            var dsL = form.DataSources.DBDataSources.Item("@SOC_CONV_L");

            int.TryParse(dsH.GetValue("DocEntry", 0), out int docEntry);
            double qpComp = ParseDouble(dsH.GetValue("U_QP_COMP", 0));
            double tauxAper = ParseDouble(dsH.GetValue("U_TAUX_APER", 0));

            var conv = new ConventionHeader
            {
                DocEntry = docEntry,
                CodeConvention = dsH.GetValue("U_CODE_CONV", 0)?.Trim(),
                NomConvention = dsH.GetValue("U_NOM_CONV", 0)?.Trim(),
                QuotePartCompagnie = qpComp,
                IsSocabuAperitrice = string.Equals(dsH.GetValue("U_APERITRICE", 0)?.Trim(), "OUI", StringComparison.OrdinalIgnoreCase),
                TauxAperition = tauxAper,
                DateDebut = ParseSapDate(dsH.GetValue("U_DATE_DEB", 0)),
                DateFin = ParseSapDate(dsH.GetValue("U_DATE_FIN", 0)),
                Statut = dsH.GetValue("U_STATUT", 0)?.Trim()
            };

            for (int i = 0; i < dsL.Size; i++)
            {
                string code = dsL.GetValue("U_CODE_COASS", i)?.Trim();
                if (string.IsNullOrWhiteSpace(code)) continue;
                double qpLine = ParseDouble(dsL.GetValue("U_QP_COASS", i));
                conv.Lines.Add(new ConventionLine
                {
                    CodeCoassureur = code,
                    Compagnie = dsL.GetValue("U_COMPAGNIE", i)?.Trim(),
                    IsAperitrice = string.Equals(dsL.GetValue("U_APERITRICE", i)?.Trim(), "OUI", StringComparison.OrdinalIgnoreCase),
                    QuotePartCoassureur = qpLine
                });
            }

            return conv;
        }

        private SAPbouiCOM.Form TryGetForm(string formUID)
        {
            try
            {
                return _app.Forms.Item(formUID);
            }
            catch
            {
                return null;
            }
        }

        private static int GetIntFromDataSource(Form form, string table, string field)
        {
            try
            {
                string val = form.DataSources.DBDataSources.Item(table).GetValue(field, 0);
                return int.TryParse(val, out int res) ? res : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static string GetStringFromDataSource(Form form, string table, string field)
        {
            try
            {
                return form.DataSources.DBDataSources.Item(table).GetValue(field, 0)?.Trim();
            }
            catch
            {
                return null;
            }
        }

        private static DateTime? ParseSapDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
                return dt;
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt) ? dt : (DateTime?)null;
        }

        private static double ParseDouble(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0.0;
            string normalized = raw.Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out double val)
                ? val
                : 0.0;
        }

        private static void SetDataSourceField(Form form, string table, string field, string value)
        {
            try
            {
                form.DataSources.DBDataSources.Item(table).SetValue(field, 0, value ?? string.Empty);
            }
            catch
            {
                // Ignorer si la source de données n'est pas exposée sur ce formulaire
            }
            SetFormField(form, field, value);
        }

        private static string GetFormField(Form form, string itemUid)
        {
            try
            {
                return ((EditText)form.Items.Item(itemUid).Specific).Value?.Trim();
            }
            catch
            {
                return null;
            }
        }

        private static void SetFormField(Form form, string itemUid, string value)
        {
            try
            {
                ((EditText)form.Items.Item(itemUid).Specific).Value = value ?? string.Empty;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warn("EventHandlers", $"Champ UI '{itemUid}' absent/non modifiable sur Form '{form.TypeEx}' : {ex.Message}");
            }
        }

        private void ShowError(string message)
        {
            DiagnosticLogger.Warn("EventHandlers", $"Message erreur affiché à l'utilisateur : {message}");
            _app.StatusBar.SetText(message, BoMessageTime.bmt_Long, BoStatusBarMessageType.smt_Error);
            _app.MessageBox(message, 1, "OK");
        }
    }
}
