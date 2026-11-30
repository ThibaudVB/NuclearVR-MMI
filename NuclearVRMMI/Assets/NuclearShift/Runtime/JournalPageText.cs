using System.Text;

namespace NuclearShift
{
    /// <summary>
    /// Écrit les consignes du journal à partir de l'état normal tiré pour le quart (JournalState)
    /// et de l'état réel des commandes (RepairRound). Les pages dessinées ne portent que l'illustration.
    /// </summary>
    internal static class JournalPageText
    {
        const string Ink = "#1E3A64", Muted = "#7C8794", Bad = "#C0392B", Good = "#2E8B57";
        static readonly string[] FuseNames = { "rouge", "bleu", "vert", "jaune" };
        static readonly string[] FuseInk = { "#C0392B", "#2E6FD8", "#2E9E4F", "#B8920A" };
        static readonly StringBuilder text = new StringBuilder(256);

        /// <summary>Clé qui change dès que le texte de la page doit être réécrit (évite les allocations à chaque image).</summary>
        public static int Signature(int page, JournalState s, RepairRound r, int pumpWatch)
        {
            bool live = r != null && r.JournalMode;
            int key = page * 31 + (s != null ? s.name.GetHashCode() : 0);
            if (!live) return key;
            key = key * 7 + (int)r.Phase;
            key = key * 3 + (r.HasFault((JournalControl)page) ? 1 : 0);
            switch ((JournalControl)page)
            {
                case JournalControl.Pumps:
                    for (int i = 0; i < 3; i++) key = key * 2 + (r.IsPumpOn(i) ? 1 : 0);
                    return key * 8 + pumpWatch;
                case JournalControl.Power: return key * 8 + r.LeverNotch;
                case JournalControl.Fuses:
                    for (int i = 0; i < 4; i++) key = key * 4 + r.FuseAt(i);
                    return key;
                case JournalControl.Sensors:
                    for (int i = 0; i < 3; i++) key = key * 101 + r.GaugeAt(i);
                    return key;
                case JournalControl.Pressure: return key * 401 + UnityEngine.Mathf.RoundToInt(r.ValveValue * 200);
                case JournalControl.Keys: return key * 4 + (r.KeyFlat(0) ? 1 : 0) + (r.KeyFlat(1) ? 2 : 0);
                default: return key;
            }
        }

        public static string Build(int page, JournalState s, RepairRound r, int pumpWatch)
        {
            text.Clear();
            if (s == null) return string.Empty;
            bool live = r != null && r.JournalMode && r.Journal == s;
            var control = (JournalControl)page;
            if (live && r.Running)
            {
                bool fault = r.HasFault(control);
                text.Append("<size=78%><color=").Append(fault ? Bad : Good).Append(">")
                    .Append(fault ? "PANNE EN COURS" : "CONFORME").Append("</color></size>\n");
            }
            else if (!live)
                text.Append("<size=78%><color=").Append(Muted).Append(">réglage normal — journal ").Append(s.name).Append("</color></size>\n");

            switch (control)
            {
                case JournalControl.Pumps:
                    // Les pompes à remettre restent listées jusqu'à la fin de la panne, même une fois corrigées.
                    int listed = 7;
                    if (live && r.HasFault(control))
                    {
                        listed = pumpWatch;
                        for (int i = 0; i < 3; i++) if (r.IsPumpOn(i) != s.pumpsUp[i]) listed |= 1 << i;
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        if ((listed & 1 << i) == 0) continue;
                        bool up = s.pumpsUp[i];
                        Line(live, live && r.IsPumpOn(i) == up ? 1 : 0, 1)
                            .Append("Basculer <b>P").Append(i + 1).Append("</b> vers le <b>").Append(up ? "HAUT" : "BAS").Append("</b>");
                        Count(live, live && r.IsPumpOn(i) == up ? 1 : 0, 1);
                    }
                    break;

                case JournalControl.Power:
                {
                    int target = s.leverNotch, now = live ? r.LeverNotch : target;
                    string verb = !live || now == target ? "Placer" : now < target ? "Pousser" : "Tirer";
                    int done = live && now == target ? 1 : 0;
                    Line(live, done, 1).Append(verb).Append(" le levier au <b>CRAN ").Append(target).Append("</b>");
                    Count(live, done, 1);
                    break;
                }

                case JournalControl.Fuses:
                {
                    int done = 0;
                    if (live) for (int i = 0; i < 4; i++) if (r.FuseAt(i) == r.TargetFuseAt(i)) done++;
                    Line(live, done, 4).Append("Mettre les fusibles colorés dans leur emplacement");
                    Count(live, done, 4);
                    text.Append('\n');
                    for (int i = 0; i < 4; i++)
                    {
                        int color = System.Array.IndexOf(FuseNames, s.fuseOrder[i]);
                        bool ok = live && r.FuseAt(i) == color;
                        if (i > 0) text.Append("   ");
                        text.Append("<color=").Append(Ink).Append(">").Append(i + 1).Append("</color> ");
                        text.Append(ok ? "<u>" : "").Append("<b><color=").Append(color >= 0 ? FuseInk[color] : Ink).Append(">")
                            .Append(s.fuseOrder[i]).Append("</color></b>").Append(ok ? "</u>" : "");
                    }
                    break;
                }

                case JournalControl.Sensors:
                {
                    int done = 0;
                    if (live) for (int i = 0; i < 3; i++) if (r.GaugeAt(i) == s.gaugeValues[i]) done++;
                    Line(live, done, 3).Append("Capteurs : <b>A ").Append(s.gaugeValues[0]).Append("  B ").Append(s.gaugeValues[1])
                        .Append("  C ").Append(s.gaugeValues[2]).Append("</b>");
                    Count(live, done, 3);
                    if (live)
                    {
                        text.Append("\n<size=88%>");
                        for (int i = 0; i < 3; i++)
                        {
                            int value = r.GaugeAt(i);
                            if (i > 0) text.Append("    ");
                            text.Append("<color=").Append(value == s.gaugeValues[i] ? Good : Bad).Append(">")
                                .Append((char)('A' + i)).Append(" : ").Append(value).Append("</color>");
                        }
                        text.Append("</size>");
                    }
                    break;
                }

                case JournalControl.Pressure:
                {
                    int direction = live ? RepairRound.PressureDirection(r.ValveValue, s.pressureZone) : 0;
                    int done = live && direction == 0 ? 1 : 0;
                    Line(live, done, 1).Append("Tourner la vanne jusqu'à la zone <b>").Append(s.PressureLabel).Append("</b>");
                    Count(live, done, 1);
                    if (live)
                    {
                        text.Append("\n<size=88%><color=").Append(done == 1 ? Good : Bad).Append(">")
                            .Append((r.ValveValue * 20).ToString("0.0")).Append(" bar</color><color=").Append(Muted).Append(">")
                            .Append(direction > 0 ? "  — sens anti-horaire" : direction < 0 ? "  — sens horaire" : "  — dans la zone")
                            .Append("</color></size>");
                    }
                    break;
                }

                case JournalControl.Keys:
                {
                    int done = 0;
                    if (live) for (int i = 0; i < 2; i++) if (r.KeyFlat(i) == s.keysFlat) done++;
                    Line(live, done, 2).Append("Tourner les 2 clés <b>").Append(s.keysFlat ? "À PLAT" : "DEBOUT").Append("</b>");
                    Count(live, done, 2);
                    break;
                }
            }
            return text.ToString();
        }

        // Une consigne terminée est barrée, comme cochée au stylo.
        static StringBuilder Line(bool live, int done, int total)
        {
            if (text.Length > 0 && text[text.Length - 1] != '\n') text.Append('\n');
            text.Append("<color=").Append(live && done == total ? Muted : Ink).Append(">");
            if (live && done == total) text.Append("<s>");
            return text;
        }

        static void Count(bool live, int done, int total)
        {
            if (live && done == total) text.Append("</s>");
            text.Append("</color>");
            if (!live) return;
            text.Append("  <b><color=").Append(done == total ? Good : Bad).Append(">(")
                .Append(done).Append('/').Append(total).Append(")</color></b>");
        }
    }
}
