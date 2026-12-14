using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Feeds tracked index fingertips to the board keys and slaps enemies the fingertip touches.
    /// A hand that carries a figurine or pinches does neither, so moving units never presses keys
    /// or spends mana on an accidental slap.
    /// </summary>
    public sealed class PokeInput : MonoBehaviour
    {
        [SerializeField] private HandPlacer placer;
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private OVRHand[] hands = new OVRHand[2];

        private SurfacePlacer _surface;
        private void Awake() => _surface = FindAnyObjectByType<SurfacePlacer>();

        private void Update()
        {
            if (placer == null) return;
            for (var hand = 0; hand < 2; hand++)
            {
                if (placer.Busy(hand)) continue;
                if (hand < hands.Length && hands[hand] != null && hands[hand].GetFingerIsPinching(OVRHand.HandFinger.Index)) continue;
                var tip = placer.TipOf(hand);
                if (tip == null) continue;
                var position = tip.position;
                var buttons = DiegeticButton.Active;
                for (var i = 0; i < buttons.Count; i++)
                {
                    if (_surface != null && !_surface.IsPlaced && _surface.RequiresPlacement &&
                        !_surface.CanTouch(buttons[i].transform)) continue;
                    buttons[i].CheckFingertip(position);
                }

                if (runtime == null || !runtime.CanInteract) continue;
                if (runtime.Dragon != null && runtime.Dragon.TrySlap(position)) continue;
                var enemy = runtime.FindEnemyNear(position);
                if (enemy != null) runtime.TrySlap(enemy);
            }
        }
    }
}
