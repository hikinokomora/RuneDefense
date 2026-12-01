using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Gameplay.Data
{
    public enum TalentKind
    {
        /// <summary>Ranged defenders: +value range (0.1 = +10 %).</summary>
        RangedRange,
        /// <summary>Melee defenders: +value damage.</summary>
        MeleeDamage,
        /// <summary>+value starting mana.</summary>
        StartMana,
        /// <summary>+value crystal health.</summary>
        CrystalHealth,
        /// <summary>Spells cost value mana less.</summary>
        SpellDiscount,
        /// <summary>Dragon slaps and reward ×(1 + value).</summary>
        DragonSlayer
    }

    /// <summary>Rune talents bought with campaign stars between maps; effects apply to every session.</summary>
    [CreateAssetMenu(menuName = "RuneDefense/Talent Book", fileName = "TalentBook")]
    public sealed class TalentBook : ScriptableObject
    {
        [Serializable]
        public sealed class Talent
        {
            public string nameRu = "Талант";
            public string descriptionRu = "";
            [Min(1)] public int cost = 1;
            public TalentKind kind;
            public float value;
        }

        public List<Talent> talents = new List<Talent>(6);
    }
}
