using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NuclearShift
{
    // The four existing grabbable fuses stay interchangeable. Dropping one over
    // another slot swaps their destinations, so an occupied rack never blocks a repair.
    public sealed class JournalFuseRack
    {
        readonly RepairGameController game;
        readonly Transform[] slots = new Transform[4];
        readonly Collider[] targets = new Collider[4];
        readonly RepairFuse[] fuses;
        bool active, pendingDock;

        public JournalFuseRack(RepairGameController game, Transform box)
        {
            this.game = game;
            fuses = game.fuses;
            for (int i = 0; i < fuses.Length; i++)
            {
                fuses[i].JournalRack = this;
            }
            for (int i = 0; i < box.childCount; i++)
            {
                var part = box.GetChild(i);
                if (part.name.StartsWith("Boite_Fusibles_01/") &&
                    int.TryParse(part.name.Substring("Boite_Fusibles_01/".Length), out int index) && index >= 4)
                    part.gameObject.SetActive(false);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject($"Fusible {i + 1}", typeof(BoxCollider));
                slots[i] = slot.transform;
                slots[i].SetParent(box, false);
                slots[i].localPosition = new Vector3(-.09f + .06f * i, .061f, .02f);
                var hit = slot.GetComponent<BoxCollider>();
                hit.center = Vector3.down * .01f;
                hit.size = new Vector3(.052f, .003f, .06f);
                targets[i] = hit;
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
        }

        public void Sync()
        {
            var round = game.Round;
            if (!round.JournalMode) return;
            active = true;
            for (int i = 0; i < slots.Length; i++)
            {
                var fuse = fuses[round.FuseAt(i)];
                var grab = fuse.GetComponent<XRGrabInteractable>();
                if (grab.isSelected) continue;
                if (fuse.TryGetComponent<PlantPhysicalProp>(out var prop))
                    prop.DockAt(slots[i]);
                else
                {
                    fuse.transform.SetPositionAndRotation(slots[i].position, slots[i].rotation);
                    if (fuse.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
                }
            }
        }

        public bool UseDesktopSlot(Collider hit, int color)
        {
            if (!active) return false;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != hit) continue;
                if (color >= 0 && game.Round.MoveJournalFuse(color, i)) Sync();
                return true;
            }
            return false;
        }

        public void SwapDesktop(int held, int occupant)
        {
            if (!active) return;
            for (int i = 0; i < slots.Length; i++)
                if (game.Round.FuseAt(i) == occupant && game.Round.MoveJournalFuse(held, i)) { Sync(); return; }
        }

        public void Released(RepairFuse fuse)
        {
            if (!active) return;
            int nearest = -1;
            float distance = .07f * .07f;
            for (int i = 0; i < slots.Length; i++)
            {
                float candidate = (slots[i].position - fuse.transform.position).sqrMagnitude;
                if (candidate >= distance) continue;
                distance = candidate;
                nearest = i;
            }
            if (nearest >= 0) game.Round.MoveJournalFuse(fuse.color, nearest);
            pendingDock = true;
        }

        public void ApplyPendingDock()
        {
            if (!pendingDock) return;
            pendingDock = false;
            Sync();
        }
    }
}
