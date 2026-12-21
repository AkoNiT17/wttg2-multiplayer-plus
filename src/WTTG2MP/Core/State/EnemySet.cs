using System.Collections.Generic;

namespace WTTG2MP.Core.State
{
    /// <summary>
    /// A set of enemies as bits, one per ENEMY_STATE value. WTTG2+ can hold several enemies at once; IDLE (0) and LOCKED (6) are
    /// no enemies and never in a set.
    /// </summary>
    public static class EnemySet
    {
        /// <summary>The original game's enemies (1 to 5).</summary>
        public const uint Original = 0x3E;
        const uint NoEnemies = 1u << ThreatBoard.EnemyIdle | 1u << ThreatBoard.EnemyLocked;
        /// <summary>The first enemy of WTTG2+ in its ENEMY_STATE.</summary>
        public const byte FirstPlus = 7;

        public static uint Of(byte state) { return state <= WorldState.MaxEnemyState ? Clean(1u << state) : 0; }

        public static uint Clean(uint set) { return set & ~NoEnemies; }

        public static bool Has(uint set, byte state) { return (set & Of(state)) != 0; }

        public static int Count(uint set)
        {
            int n = 0;
            for (; set != 0; set &= set - 1) n++;
            return n;
        }

        /// <summary>The operator's name for an enemy of WTTG2+.</summary>
        public static string PlusName(byte state)
        {
            switch (state)
            {
                case 7: return "The Bomb Maker";
                case 8: return "Tanner";
                case 9: return "The Kidnapper";
                case 10: return "The Executioner";
                case 11: return "Delfalco";
                case 12: return "The new Noir";
                default: return "A stranger";
            }
        }

        /// <summary>"Tanner is here", "Tanner and Delfalco are here"; null without an enemy of WTTG2+ in the set.</summary>
        public static string PlusBanner(uint set)
        {
            var names = new List<string>();
            for (byte s = FirstPlus; s <= WorldState.MaxEnemyState; s++) if (Has(set, s)) names.Add(PlusName(s));
            if (names.Count == 0) return null;
            return string.Join(" and ", names.ToArray()) + (names.Count == 1 ? " is here" : " are here");
        }
    }
}
