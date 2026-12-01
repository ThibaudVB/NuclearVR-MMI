using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    /// <summary>
    /// LA BOÎTE À FUSIBLES : 4 emplacements numérotés de 1 à 4.
    /// - Les 4 fusibles de couleur s'y rangent selon le jeu (RepairRound.FuseAt).
    /// - Lâcher un fusible près d'un emplacement le met dans cet emplacement ;
    ///   si un autre fusible y était, les deux échangent leur place.
    /// - À la souris : on clique un fusible, puis un emplacement (ou un autre fusible).
    /// Ce n'est pas un composant Unity : RepairGameController le crée au démarrage.
    /// </summary>
    public sealed class JournalFuseRack
    {
        const string OldSlotPrefix = "Boite_Fusibles_01/";
        const float SnapDistance = .07f; // 7 cm

        readonly RepairGameController game;
        readonly RepairFuse[] fuses;
        readonly Transform[] slots = new Transform[4];
        readonly Collider[] slotColliders = new Collider[4];
        bool active;       // vrai dès que le mode « journal » a placé les fusibles
        bool pendingDock;  // un fusible a été lâché : il faut tout ranger à la prochaine image

        public JournalFuseRack(RepairGameController game, Transform box)
        {
            this.game = game;
            fuses = game.fuses;
            foreach (var fuse in fuses) fuse.JournalRack = this;

            HideExtraOldSlots(box);
            for (int i = 0; i < slots.Length; i++) CreateSlot(box, i);
        }

        // Le modèle 3D a plus de 4 emplacements : on cache ceux en trop (numéros 4 et plus).
        static void HideExtraOldSlots(Transform box)
        {
            for (int i = 0; i < box.childCount; i++)
            {
                var part = box.GetChild(i);
                if (!part.name.StartsWith(OldSlotPrefix)) continue;
                if (int.TryParse(part.name.Substring(OldSlotPrefix.Length), out int number) && number >= 4)
                    part.gameObject.SetActive(false);
            }
        }

        // Un emplacement = un point invisible + une zone cliquable + un numéro jaune.
        void CreateSlot(Transform box, int i)
        {
            var slot = new GameObject($"Fusible {i + 1}", typeof(BoxCollider));
            slots[i] = slot.transform;
            slots[i].SetParent(box, false);
            slots[i].localPosition = new Vector3(-.09f + .06f * i, .061f, .02f);

            var clickZone = slot.GetComponent<BoxCollider>();
            clickZone.center = Vector3.down * .01f;
            clickZone.size = new Vector3(.052f, .003f, .06f);
            slotColliders[i] = clickZone;

            var label = new GameObject($"Repère {i + 1}", typeof(RectTransform), typeof(TextMeshPro));
            label.transform.SetParent(slots[i], false);
            label.transform.SetLocalPositionAndRotation(new Vector3(0, .014f, -.045f), Quaternion.Euler(90, 0, 0));
            label.transform.localScale = Vector3.one * .013f;

            var text = label.GetComponent<TextMeshPro>();
            text.font = game.clock != null ? game.clock.font : TMP_Settings.defaultFontAsset;
            text.text = (i + 1).ToString();
            text.fontSize = 2;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1, .9f, .53f);
            text.rectTransform.sizeDelta = new Vector2(2, 2);
        }

        /// <summary>Range chaque fusible dans l'emplacement que le jeu lui donne (sauf celui tenu en main).</summary>
        public void Sync()
        {
            var round = game.Round;
            if (!round.JournalMode) return;
            active = true;

            for (int i = 0; i < slots.Length; i++)
            {
                var fuse = fuses[round.FuseAt(i)];
                if (fuse.GetComponent<XRGrabInteractable>().isSelected) continue;

                if (fuse.TryGetComponent<PlantPhysicalProp>(out var prop))
                {
                    prop.DockAt(slots[i]);
                }
                else
                {
                    fuse.transform.SetPositionAndRotation(slots[i].position, slots[i].rotation);
                    if (fuse.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
                }
            }
        }

        /// <summary>Souris : clic sur un emplacement avec un fusible « en main » (color = -1 si aucun).</summary>
        public bool UseDesktopSlot(Collider hit, int color)
        {
            if (!active) return false;
            for (int i = 0; i < slotColliders.Length; i++)
            {
                if (slotColliders[i] != hit) continue;
                if (color >= 0 && game.Round.MoveJournalFuse(color, i)) Sync();
                return true;
            }
            return false;
        }

        /// <summary>Souris : clic sur un fusible avec un autre fusible « en main » → ils échangent.</summary>
        public void SwapDesktop(int held, int occupant)
        {
            if (!active) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (game.Round.FuseAt(i) != occupant) continue;
                if (game.Round.MoveJournalFuse(held, i)) Sync();
                return;
            }
        }

        /// <summary>VR : un fusible vient d'être lâché. S'il est près d'un emplacement, il y va.</summary>
        public void Released(RepairFuse fuse)
        {
            if (!active) return;

            int nearest = -1;
            float bestDistance = SnapDistance * SnapDistance;
            for (int i = 0; i < slots.Length; i++)
            {
                float distance = (slots[i].position - fuse.transform.position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = i;
            }

            if (nearest >= 0) game.Round.MoveJournalFuse(fuse.color, nearest);
            pendingDock = true;
        }

        /// <summary>Appelé à chaque image par RepairGameController : range les fusibles après un lâcher.</summary>
        public void ApplyPendingDock()
        {
            if (!pendingDock) return;
            pendingDock = false;
            Sync();
        }
    }
}
