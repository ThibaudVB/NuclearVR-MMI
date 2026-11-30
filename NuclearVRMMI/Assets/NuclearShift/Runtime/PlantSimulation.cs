using System;

namespace NuclearShift
{
    // ANCIEN JEU DE GESTION (puissance, diesel, fuites) : ne tourne plus. Le jeu actif est RepairRound / RepairGameController.
    // Gardé seulement pour les types PlantAction / PlantControl encore utilisés par PlantGameController.
    public enum ShiftResult { Ready, Running, Survived, SafeShutdown, ContainmentFailure }
    public enum PlantControl { Power, Cooling, Turbine }
    public enum PlantAction { BeginShift, StartDiesel, Repair, InjectWater, Scram, BeginTutorial }

    /// <summary>Deterministic fictional management game. Values and thresholds are game balance, not reactor engineering.</summary>
    public sealed class PlantSimulation
    {
        public bool BeginnerMode { get; set; } = true;
        public string Progression => Elapsed < 90 ? "1 / 3 — PRENDRE EN MAIN" : Elapsed < 210 ? "2 / 3 — PREMIÈRE PANNE" : "3 / 3 — GARDER LE CAP";
        public const double ShiftDuration = 300;
        public const double TemperatureWarning = 780, TemperatureCritical = 900, TemperatureFailure = 1050;
        public const double PressureWarning = 145, PressureCritical = 160, PressureFailure = 175;
        public ShiftResult Result { get; private set; }
        public double Elapsed { get; private set; }
        public double PowerSetpoint { get; private set; } = .55;
        public double CoolingSetpoint { get; private set; } = .65;
        public double TurbineSetpoint { get; private set; } = .85;
        public double ReactorPower { get; private set; } = .55;
        public double Temperature { get; private set; } = 500;
        public double Pressure { get; private set; } = 105;
        public double Coolant { get; private set; } = 100;
        public double Integrity { get; private set; } = 100;
        public double Battery { get; private set; } = 100;
        public double DieselFuel { get; private set; } = 100;
        public double WaterReserve { get; private set; } = 30;
        public double CoolingFlow { get; private set; } = .65;
        public double GenerationMW { get; private set; }
        public double DemandMW => BeginnerMode ? (Elapsed < 90 ? 350 : Elapsed < 210 ? 450 : 500) : (Elapsed < 90 ? 400 : Elapsed < 180 ? 550 : 450);
        public double DeliveredMWh { get; private set; }
        public double RequestedMWh { get; private set; }
        public double DeliveryRatio => RequestedMWh > .001 ? DeliveredMWh / RequestedMWh : 0;
        public bool BusFault { get; private set; }
        public bool CoolantLeak { get; private set; }
        public bool DieselFault { get; private set; }
        public bool DieselRunning { get; private set; }
        public bool Scrammed { get; private set; }
        public bool GridAvailable => BeginnerMode || Elapsed < 205 || Elapsed >= 245;
        public bool NormalSupply => GridAvailable && !BusFault;
        public bool BackupSupply => DieselRunning && !DieselFault && DieselFuel > 0;
        public double ElectricalHealth => BusFault ? 25 : DieselFault ? 60 : 100;
        public double DieselStartRemaining { get; private set; }
        public double RepairRemaining { get; private set; }
        public int SpareParts { get; private set; } = 3;
        public double FailureCountdown => Math.Max(0, 8 - failureExposure);
        public string LastEvent { get; private set; } = "Prêt : démarrer un quart de 5 minutes.";
        double failureExposure, residualHeat, accumulator;
        int scheduledEvent, repairTarget;

        public void SetControl(PlantControl control, double value)
        {
            if (Result != ShiftResult.Ready && Result != ShiftResult.Running) return;
            value = Clamp(value, 0, 1);
            switch (control)
            {
                case PlantControl.Power: PowerSetpoint = value; break;
                case PlantControl.Cooling: CoolingSetpoint = value; break;
                case PlantControl.Turbine: TurbineSetpoint = value; break;
            }
        }

        public bool Act(PlantAction action)
        {
            if (action == PlantAction.BeginShift)
            {
                if (Result == ShiftResult.Running) return false;
                Reset(); Result = ShiftResult.Running;
                LastEvent = "Quart démarré : répondre à la demande sans perdre le confinement.";
                return true;
            }
            if (Result != ShiftResult.Running) return false;
            switch (action)
            {
                case PlantAction.StartDiesel:
                    if (DieselRunning || DieselStartRemaining > 0 || DieselFault || DieselFuel <= 0) return false;
                    DieselStartRemaining = 8;
                    LastEvent = "Diesel : démarrage en 8 secondes.";
                    return true;
                case PlantAction.Repair:
                    if (RepairRemaining > 0 || (!BeginnerMode && SpareParts <= 0)) return false;
                    repairTarget = BusFault ? 1 : CoolantLeak ? 2 : DieselFault ? 3 : 0;
                    if (repairTarget == 0) { LastEvent = "Aucune panne à réparer."; return false; }
                    if (!BeginnerMode) SpareParts--;
                    RepairRemaining = BeginnerMode ? 10 : 18;
                    LastEvent = "Réparation en cours : patienter " + RepairRemaining + " secondes.";
                    return true;
                case PlantAction.InjectWater:
                    if (WaterReserve <= 0 || Coolant >= 100) return false;
                    double amount = Math.Min(12, Math.Min(WaterReserve, 100 - Coolant));
                    WaterReserve -= amount; Coolant += amount;
                    LastEvent = "Réserve injectée. Réparer la fuite pour conserver l'eau.";
                    return true;
                case PlantAction.Scram:
                    if (Scrammed) return false;
                    Scrammed = true;
                    residualHeat = Math.Max(.25, ReactorPower);
                    LastEvent = "ARRÊT D'URGENCE : maintenir le refroidissement résiduel.";
                    return true;
            }
            return false;
        }

        void Reset()
        {
            Elapsed = failureExposure = residualHeat = accumulator = 0;
            scheduledEvent = repairTarget = 0;
            PowerSetpoint = ReactorPower = .55; CoolingSetpoint = CoolingFlow = .65; TurbineSetpoint = .85;
            Temperature = 500; Pressure = 105;
            Coolant = Integrity = Battery = DieselFuel = 100;
            WaterReserve = 30; SpareParts = 3;
            GenerationMW = DeliveredMWh = RequestedMWh = DieselStartRemaining = RepairRemaining = 0;
            BusFault = CoolantLeak = DieselFault = DieselRunning = Scrammed = false;
        }

        /// <summary>Bounded fixed steps make event timing and outcomes independent of rendering frame rate.</summary>
        public void Advance(double seconds)
        {
            if (Result != ShiftResult.Running || seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
            accumulator += Math.Min(seconds, 1);
            while (accumulator + .0000001 >= .05 && Result == ShiftResult.Running)
            {
                accumulator -= .05;
                Step(.05);
            }
        }

        void Step(double dt)
        {
            Elapsed = Math.Min(ShiftDuration, Elapsed + dt);
            if (BeginnerMode) TurbineSetpoint = .9;
            if (scheduledEvent == 0 && Elapsed >= (BeginnerMode ? 120 : 55))
            {
                BusFault = true; scheduledEvent++;
                if (BeginnerMode) DieselRunning = true;
                LastEvent = "DÉFAUT TABLEAU A : secours ou réparation nécessaires.";
            }
            if (scheduledEvent == 1 && Elapsed >= (BeginnerMode ? 210 : 125) && (!BeginnerMode || !BusFault))
            {
                CoolantLeak = true; scheduledEvent++;
                LastEvent = "FUITE CIRCUIT : réparer, réserve d'eau disponible.";
            }
            if (!BeginnerMode && scheduledEvent == 2 && Elapsed >= 205)
            {
                DieselFault = true; DieselRunning = false; DieselStartRemaining = 0; scheduledEvent++;
                LastEvent = "RÉSEAU PERDU / DIESEL EN PANNE : réparer le secours.";
            }
            if (RepairRemaining > 0)
            {
                RepairRemaining = Math.Max(0, RepairRemaining - dt);
                if (RepairRemaining == 0)
                {
                    if (repairTarget == 1) BusFault = false;
                    if (repairTarget == 2) CoolantLeak = false;
                    if (repairTarget == 3) DieselFault = false;
                    LastEvent = repairTarget == 3 ? "Diesel réparé : appuyer sur SECOURS pour le démarrer." : "Intervention terminée : circuit rétabli.";
                    Integrity = Math.Min(100, Integrity + 5);
                    repairTarget = 0;
                }
            }
            if (DieselStartRemaining > 0)
            {
                DieselStartRemaining = Math.Max(0, DieselStartRemaining - dt);
                if (DieselStartRemaining == 0) { DieselRunning = true; LastEvent = "Diesel opérationnel : alimentation de secours active."; }
            }
            if (BackupSupply && !BeginnerMode) DieselFuel = Math.Max(0, DieselFuel - .18 * dt);
            if (DieselFuel == 0) DieselRunning = false;
            double supply;
            if (NormalSupply || BackupSupply)
            {
                supply = 1;
                Battery = Math.Min(100, Battery + 1.8 * dt);
            }
            else
            {
                supply = Battery > 0 ? .35 : 0;
                Battery = Math.Max(0, Battery - 3 * dt);
            }
            if (CoolantLeak) Coolant = Math.Max(0, Coolant - (BeginnerMode ? .22 : .48) * dt);
            CoolingFlow = CoolingSetpoint * (Coolant / 100) * supply;
            if (BeginnerMode && BusFault) CoolingFlow *= .55;
            if (BeginnerMode && !CoolantLeak) Coolant = Math.Min(100, Coolant + dt);
            ReactorPower = MoveTowards(ReactorPower, Scrammed ? 0 : PowerSetpoint, (Scrammed ? .18 : .018) * dt);
            if (Scrammed) residualHeat *= Math.Exp(-dt / 65);
            double heat = Scrammed ? residualHeat * 16 : ReactorPower * 34;
            Temperature = Clamp(Temperature + (heat - CoolingFlow * 24 - .018 * (Temperature - 330)) * dt, 80, 1400);
            double pressureTarget = 70 + .12 * (Temperature - 300) + 60 * ReactorPower - 35 * TurbineSetpoint;
            Pressure += (pressureTarget - Pressure) * dt * .25;
            double damage = Math.Max(0, Temperature - TemperatureWarning) / 250 * .65 + Math.Max(0, Pressure - PressureWarning) / 25 * .7;
            GenerationMW = Math.Max(0, ReactorPower * TurbineSetpoint * 1000 - CoolingSetpoint * 55 - 10);
            // A sustained mismatch also costs integrity, so maximizing all levers is not the best policy.
            if (!BeginnerMode) damage += Math.Max(0, GenerationMW - DemandMW * 1.25) / 200 * .35;
            Integrity = Clamp(Integrity - damage * dt, 0, 100);
            RequestedMWh += DemandMW * dt / 3600;
            DeliveredMWh += (GridAvailable ? Math.Min(DemandMW, GenerationMW) : 0) * dt / 3600;
            if (Temperature >= TemperatureFailure || (!BeginnerMode && Pressure >= PressureFailure)) failureExposure += dt;
            else failureExposure = Math.Max(0, failureExposure - dt * 2);
            if (Integrity <= 0 || failureExposure >= 8)
            {
                Result = ShiftResult.ContainmentFailure;
                LastEvent = "ÉCHEC : rupture du confinement après dépassement prolongé des limites.";
            }
            else if (Elapsed >= ShiftDuration)
            {
                Result = !Scrammed && DeliveryRatio >= .75 && (!BeginnerMode || (!BusFault && !CoolantLeak)) ? ShiftResult.Survived : ShiftResult.SafeShutdown;
                LastEvent = Result == ShiftResult.Survived ? "QUART RÉUSSI : site préservé et au moins 75 % de la demande livrée." : "SITE PRÉSERVÉ : objectif de production non atteint.";
            }
        }

        public string PriorityInstruction
        {
            get
            {
                if (Result != ShiftResult.Running) return LastEvent;
                if (BeginnerMode)
                {
                    if (Scrammed) return "ARRÊT SÛR : garder le refroidissement élevé.";
                    if (RepairRemaining > 0) return "RÉPARATION : " + Math.Ceiling(RepairRemaining) + " s. Garder la température dans le vert.";
                    if (BusFault || CoolantLeak) return "PANNE : appuyer sur RÉPARER. Le secours électrique est automatique.";
                    if (Temperature >= TemperatureWarning) return "TROP CHAUD : monter REFROIDISSEMENT ou baisser PUISSANCE.";
                    if (GenerationMW < DemandMW * .9) return "MONTER PUISSANCE pour rejoindre la demande de " + DemandMW + " MW.";
                    return "BIEN ! Garder ces réglages. Prochaine étape : " + (Elapsed < 120 ? "première panne à 2:00." : "finir le quart calmement.");
                }
                if (Temperature >= TemperatureCritical || Pressure >= PressureCritical)
                    return "DANGER : ARRÊT D'URGENCE + refroidissement maximum.";
                if (!NormalSupply && !BackupSupply)
                    return DieselFault ? "ALIMENTATION : réparer puis démarrer le diesel." : "ALIMENTATION : démarrer le diesel ou réparer le tableau A.";
                if (CoolantLeak) return "FUITE : lancer une réparation, surveiller l'eau disponible.";
                if (Temperature >= TemperatureWarning) return "SURCHAUFFE : réduire la puissance / augmenter le refroidissement.";
                if (Scrammed) return "ARRÊT : conserver le refroidissement et l'alimentation.";
                if (GenerationMW > DemandMW * 1.25) return "SURPRODUCTION : réduire la charge turbine pour préserver les équipements.";
                if (GenerationMW < DemandMW * .9) return "PRODUCTION BASSE : ajuster puissance et turbine sans surchauffer.";
                return "STABLE : suivre la demande et surveiller les circuits.";
            }
        }

        static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));
        static double MoveTowards(double value, double target, double delta) => value < target ? Math.Min(target, value + delta) : Math.Max(target, value - delta);
    }
}
