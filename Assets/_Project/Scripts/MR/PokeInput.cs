using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Feeds tracked index fingertips to the board keys once per frame. A hand that carries a
    /// figurine does not press keys, so a drop near a key never triggers it.
    /// </summary>
    public sealed class PokeInput : MonoBehaviour
    {
        [SerializeField] private HandPlacer placer;

        private void Update()
        {
            if (placer == null) return;
            for (var hand = 0; hand < 2; hand++)
            {
                if (placer.IsHolding && placer.Owner == hand) continue;
                var tip = placer.TipOf(hand);
                if (tip == null) continue;
                var position = tip.position;
                var buttons = DiegeticButton.Active;
                for (var i = 0; i < buttons.Count; i++) buttons[i].CheckFingertip(position);
            }
        }
    }
}
