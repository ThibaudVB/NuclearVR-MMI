using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NuclearShift
{
    // ANCIEN JEU DE GESTION (puissance, diesel, fuites) : ne tourne plus. Le jeu actif est RepairRound / RepairGameController.
    // Composant désactivé dans la scène NuclearPlant.
    public enum PlantMetric { Temperature, Pressure, Coolant, Integrity, Generation, Electrical, Battery, Fuel, Reserve, Delivery }

    [Serializable]
    public sealed class PlantMetricView
    {
        public PlantMetric metric;
        public TMP_Text value;
        public TMP_Text state;
        public Image fill;
        public Transform needle;
    }

    public sealed class PlantDashboard : MonoBehaviour
    {
        public PlantGameController game;
        public PlantMetricView[] metrics = Array.Empty<PlantMetricView>();
        public TMP_Text alarm, secondaryAlarm, shift, electricalDiagram, objective, eventLog;
        static readonly Color Normal = new Color(.28f, .84f, .48f), Warning = new Color(1, .68f, .15f), Critical = new Color(1, .27f, .22f);
        protected void OnEnable() { if (game != null) game.StateChanged += Refresh; Refresh(); }
        protected void OnDisable() { if (game != null) game.StateChanged -= Refresh; }
        void Start() { Refresh(); }
        public void Refresh()
        {
            if (game == null) return;
            var s = game.Simulation;
            foreach (var view in metrics)
            {
                double v = 0, max = 100;
                string suffix = " %", status = "NORMAL";
                int severity = 0;
                switch (view.metric)
                {
                    case PlantMetric.Temperature:
                        v = s.Temperature; max = 1100; suffix = " °C";
                        severity = v >= PlantSimulation.TemperatureCritical ? 2 : v >= PlantSimulation.TemperatureWarning ? 1 : 0;
                        break;
                    case PlantMetric.Pressure:
                        v = s.Pressure; max = 180; suffix = " bar";
                        severity = v >= PlantSimulation.PressureCritical ? 2 : v >= PlantSimulation.PressureWarning ? 1 : 0;
                        break;
                    case PlantMetric.Coolant: v = s.Coolant; severity = v < 25 ? 2 : v < 55 || s.CoolantLeak ? 1 : 0; break;
                    case PlantMetric.Integrity: v = s.Integrity; severity = v < 30 ? 2 : v < 70 ? 1 : 0; break;
                    case PlantMetric.Generation:
                        v = s.GenerationMW; max = 1000; suffix = " MW";
                        severity = s.Result == ShiftResult.Running && (v < s.DemandMW * .9 || v > s.DemandMW * 1.25) ? 1 : 0;
                        status = "DEMANDE " + s.DemandMW.ToString("F0") + " MW";
                        break;
                    case PlantMetric.Electrical:
                        v = s.ElectricalHealth; severity = !s.NormalSupply && !s.BackupSupply ? 2 : s.BusFault || s.DieselFault ? 1 : 0;
                        status = s.NormalSupply ? "RÉSEAU" : s.BackupSupply ? "SECOURS" : s.Battery > 0 ? "BATTERIE / DÉBIT RÉDUIT" : "SANS ALIMENTATION";
                        break;
                    case PlantMetric.Battery: v = s.Battery; severity = v < 20 ? 2 : v < 50 ? 1 : 0; status = "AUTONOMIE " + (v / 3).ToString("F0") + " s"; break;
                    case PlantMetric.Fuel: v = s.DieselFuel; severity = v < 15 ? 2 : v < 35 ? 1 : 0; break;
                    case PlantMetric.Reserve: v = s.WaterReserve / 30 * 100; severity = v < 1 ? 1 : 0; status = s.WaterReserve.ToString("F0") + " POINTS D'EAU"; break;
                    case PlantMetric.Delivery: v = s.DeliveryRatio * 100; severity = v < 75 ? 1 : 0; status = "OBJECTIF >= 75 %"; break;
                }
                Color color = severity == 2 ? Critical : severity == 1 ? Warning : Normal;
                if (view.value != null) { view.value.text = v.ToString("F0") + suffix; view.value.color = color; }
                if (view.state != null)
                {
                    view.state.text = status == "NORMAL" ? severity == 2 ? "! CRITIQUE" : severity == 1 ? "! ALERTE" : "OK / NORMAL" : status;
                    view.state.color = color;
                }
                if (view.fill != null)
                {
                    // A plain UI Image has no sprite; scaling a left-pivoted rect also works on mobile.
                    view.fill.rectTransform.localScale = new Vector3(Mathf.Clamp01((float)(v / max)), 1, 1);
                    view.fill.color = color;
                }
                if (view.needle != null) view.needle.localRotation = Quaternion.Euler(0, Mathf.Lerp(-115, 115, Mathf.Clamp01((float)(v / max))), 0);
            }
            if (alarm != null)
            {
                alarm.text = game.TutorialStep > 0 ? game.TutorialInstruction : s.PriorityInstruction;
                alarm.color = s.Result == ShiftResult.ContainmentFailure || s.Temperature >= PlantSimulation.TemperatureCritical || (!s.NormalSupply && !s.BackupSupply) ? Critical : s.BusFault || s.CoolantLeak || s.DieselFault || s.Scrammed ? Warning : Normal;
                if (secondaryAlarm != null) { secondaryAlarm.text = (s.BeginnerMode && s.Result == ShiftResult.Running ? s.Progression + "\n" : "") + alarm.text; secondaryAlarm.color = alarm.color; }
            }
            if (shift != null)
            {
                var remaining = TimeSpan.FromSeconds(Math.Max(0, PlantSimulation.ShiftDuration - s.Elapsed));
                shift.text = (s.Result == ShiftResult.Ready ? "PRÊT" : s.Result == ShiftResult.Running ? "QUART EN COURS" : s.Result == ShiftResult.Survived ? "QUART RÉUSSI" : s.Result == ShiftResult.SafeShutdown ? "SITE PRÉSERVÉ" : "RUPTURE CONFINEMENT") + "   |   " + remaining.ToString(@"mm\:ss");
            }
            if (electricalDiagram != null)
                electricalDiagram.text = "TABLEAU A    " + (s.BusFault ? "[PANNE]" : "[OK]") + "\nRÉSEAU        " + (s.GridAvailable ? "DISPONIBLE" : "COUPÉ") + "\nDIESEL        " + (s.DieselFault ? "EN PANNE" : s.DieselStartRemaining > 0 ? "DÉMARRAGE " + s.DieselStartRemaining.ToString("F0") + " s" : s.BackupSupply ? "EN SERVICE" : "ARRÊT") + "\nPOMPES        " + (s.CoolingFlow * 100).ToString("F0") + " % DÉBIT\nFUITE          " + (s.CoolantLeak ? "DÉTECTÉE" : "AUCUNE") + "\nINTERVENTION  " + (s.RepairRemaining > 0 ? s.RepairRemaining.ToString("F0") + " s" : "DISPONIBLE") + "\nPIÈCES          " + s.SpareParts + " / 3";
            if (objective != null && !s.BeginnerMode)
                objective.text = "TENIR 5 MINUTES\nLivrer >= 75 % de l'énergie demandée.\nPréserver le confinement.\n\nLivré : " + s.DeliveredMWh.ToString("F1") + " MWh\nDemandé : " + s.RequestedMWh.ToString("F1") + " MWh\n\nLimites de rupture (jeu) :\n1050 °C ou 175 bar pendant 8 s.\nIntégrité à 0 % = défaite.\n" + (s.Temperature >= PlantSimulation.TemperatureFailure || s.Pressure >= PlantSimulation.PressureFailure ? "RUPTURE DANS " + s.FailureCountdown.ToString("F1") + " s" : "");
            if (objective != null && s.BeginnerMode) objective.text = "LE BUT\nTenir 5 minutes et livrer 75 % de la demande.\n\n1. PUISSANCE : monter pour produire plus.\n2. REFROIDISSEMENT : monter si ça chauffe.\n3. Une panne ? Appuyer sur RÉPARER.\n\nTurbine et secours : automatiques.\nTutoriel facultatif, sans chronomètre.\nPRÊT permet de le passer et de jouer.";
            if (eventLog != null) eventLog.text = s.BeginnerMode ? "PUISSANCE + REFROIDISSEMENT  |  Panne = RÉPARER" : s.LastEvent;
        }
    }
}
