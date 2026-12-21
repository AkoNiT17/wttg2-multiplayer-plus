using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace WTTG2MP.Game
{
    /// <summary>
    /// The game members that differ between the original game and the WTTG2+ mod (decisions R146). WTTG2+ replaces the game's
    /// Assembly-CSharp, so one plugin build meets either of two games: whatever WTTG2+ moved or removed is resolved by name here,
    /// once, and the rest of the mod uses only this class for it. A direct reference to such a member compiles (the plugin is
    /// built against the original game) but throws in WTTG2+ when the method that holds it first runs.
    /// A member that is missing is null here and shows up as MISSING in the hook audit (<see cref="HookTargets"/>).
    /// </summary>
    internal static class GameCompat
    {
        static readonly Assembly Game = typeof(GameManager).Assembly;

        /// <summary>The game runs with WTTG2+ installed.</summary>
        public static readonly bool Plus = Game.GetType("DOSCoinsCurrencyManager") != null;

        /// <summary>The class with the DOS coins.</summary>
        public static readonly Type CurrencyType = Game.GetType(Plus ? "DOSCoinsCurrencyManager" : "CurrencyManager");
        /// <summary>The class with the 1337 mode switch.</summary>
        public static readonly Type LeetType = Plus ? Game.GetType("DifficultyManager") : typeof(DataManager);
        /// <summary>WTTG2+ only: several enemies at once, and named locks instead of the LOCKED state.</summary>
        public static readonly Type EnemyStateType = Game.GetType("EnemyStateManager");
        /// <summary>WTTG2+ only: named power locks (its <c>PowerBehaviour.LockedOut</c> still exists, but nothing reads it).</summary>
        public static readonly Type PowerStateType = Game.GetType("PowerStateManager");
        /// <summary>WTTG2+ only: its title menu.</summary>
        public static readonly Type PlusMenuType = Game.GetType("NewMenuManager");

        // fields that WTTG2+ turned into automatic properties
        public static readonly string DoorOpenField = Plus ? Backing("IsOpen") : "amOpend";
        public static readonly string SensorPlacedField = Plus ? Backing("Placed") : "amPlaced";
        public static readonly string DollReleasedField = Plus ? Backing("IsDollMakerActive") : "dollMakerReleased";

        static string Backing(string property) { return "<" + property + ">k__BackingField"; }

        // ---- DOS coins ----

        static readonly Func<float> GetCoins = Bind<Func<float>>(Getter(CurrencyType, "CurrentCurrency"));
        static readonly Action<float> SetCoinsTo = Bind<Action<float>>(Find(CurrencyType, "SetCurrency"));
        static readonly Action<float> AddCoinsOf = Bind<Action<float>>(Find(CurrencyType, "AddCurrency"));
        static readonly MethodInfo RemoveCoinsOf = Find(CurrencyType, "RemoveCurrency");
        static readonly MethodInfo CoinTextTo = Find(CurrencyType, "updateCurrencyText");

        public static float Coins { get { return GetCoins(); } }
        public static void SetCoins(float amount) { SetCoinsTo(amount); }
        public static void AddCoins(float amount) { AddCoinsOf(amount); }
        public static void RemoveCoins(float amount) { InvokeAmount(RemoveCoinsOf, amount); }
        /// <summary>Rolls the counter's text from the held coins to <paramref name="amount"/>.</summary>
        public static void RollCoinText(float amount) { InvokeAmount(CoinTextTo, amount); }

        /// <summary>WTTG2+ gave these methods a second, optional parameter.</summary>
        static void InvokeAmount(MethodInfo m, float amount)
        {
            m.Invoke(null, m.GetParameters().Length == 1 ? new object[] { amount } : new object[] { amount, false });
        }

        // ---- difficulty ----

        static readonly Func<bool> GetLeet = Bind<Func<bool>>(Getter(LeetType, "LeetMode"));

        /// <summary>1337 mode. Setting it in WTTG2+ also clears that mod's other difficulties.</summary>
        public static bool LeetMode
        {
            get { return GetLeet(); }
            set
            {
                if (Plus)
                    foreach (string other in new[] { "CasualMode", "Nightmare", "HackerMode" })
                        SetProperty(LeetType, other, false);
                SetProperty(LeetType, "LeetMode", value);
            }
        }

        static void SetProperty(Type t, string name, bool value)
        {
            PropertyInfo p = AccessTools.Property(t, name);
            if (p != null) p.SetValue(null, value, null);
        }

        // ---- the enemy mutex ----

        /// <summary>WTTG2+'s lock name for a lock of ours that belongs to no enemy.</summary>
        const string OwnLock = "DEVTOOLS";

        static readonly FieldInfo VanillaState = Plus ? null : AccessTools.Field(typeof(EnemyManager), "State");
        static readonly AccessTools.FieldRef<ENEMY_STATE> VanillaStateRef =
            VanillaState != null ? AccessTools.StaticFieldRefAccess<ENEMY_STATE>(VanillaState) : null;
        static readonly Func<ENEMY_STATE, bool> HasState = Bind<Func<ENEMY_STATE, bool>>(Find(EnemyStateType, "HasEnemyState"));
        static readonly Action<ENEMY_STATE> AddState = Bind<Action<ENEMY_STATE>>(Find(EnemyStateType, "AddEnemyState"));
        static readonly Action<ENEMY_STATE> RemoveState = Bind<Action<ENEMY_STATE>>(Find(EnemyStateType, "RemoveEnemyState"));
        static readonly Func<bool> StateLocked = Bind<Func<bool>>(Find(EnemyStateType, "IsEnemyStateLocked"));
        static readonly MethodInfo LockState = Find(EnemyStateType, "LockEnemyState");
        static readonly MethodInfo UnlockState = Find(EnemyStateType, "UnlockEnemyState");
        static readonly ENEMY_STATE[] PlusStates = Plus ? ReadPlusStates() : new ENEMY_STATE[0];

        /// <summary>The enemies WTTG2+ can hold, the original game's first (IDLE and LOCKED are not in its table).</summary>
        static ENEMY_STATE[] ReadPlusStates()
        {
            var l = new List<ENEMY_STATE>();
            foreach (ENEMY_STATE s in Enum.GetValues(typeof(ENEMY_STATE)))
                if (s != ENEMY_STATE.IDLE && s != ENEMY_STATE.LOCKED) l.Add(s);
            return l.ToArray();
        }

        /// <summary>
        /// The game's enemy state. WTTG2+ can hold several enemies: the first one is read, and a write replaces only that one, so
        /// setting IDLE after our own visit does not end another enemy's.
        /// </summary>
        public static ENEMY_STATE EnemyState
        {
            get
            {
                if (!Plus) return VanillaStateRef();
                foreach (ENEMY_STATE s in PlusStates) if (HasState(s)) return s;
                return StateLocked() ? ENEMY_STATE.LOCKED : ENEMY_STATE.IDLE;
            }
            set
            {
                if (!Plus)
                {
                    VanillaStateRef() = value;
                    return;
                }
                ENEMY_STATE now = EnemyState;
                if (now == value) return;
                if (now == ENEMY_STATE.LOCKED) UnlockState.Invoke(null, new[] { Occasion(OwnLock) });
                else if (now != ENEMY_STATE.IDLE) RemoveState(now);
                if (value == ENEMY_STATE.LOCKED) LockState.Invoke(null, new[] { Occasion(OwnLock) });
                else if (value != ENEMY_STATE.IDLE) AddState(value);
            }
        }

        // ---- the power lock-out ----

        static readonly Func<bool> PowerLocked = Bind<Func<bool>>(Find(PowerStateType, "IsLocked"));
        static readonly MethodInfo LockPower = Find(PowerStateType, "AddPowerStateLock");
        static readonly MethodInfo UnlockPower = Find(PowerStateType, "RemovePowerStateLock");

        /// <summary>The power cannot be switched (an enemy's visit). False without a world.</summary>
        public static bool PowerLockedOut
        {
            get
            {
                if (Plus) return PowerLocked();
                PowerBehaviour pb = EnvironmentManager.PowerBehaviour;
                return pb != null && pb.LockedOut;
            }
        }

        /// <summary>
        /// Locks the power or gives it back for <paramref name="who"/>. WTTG2+ keeps one lock per enemy and its own code removes
        /// the enemy's lock when the visit ends, so the lock must carry the right name; IDLE is a lock of ours.
        /// </summary>
        public static void SetPowerLockedOut(bool locked, ENEMY_STATE who)
        {
            if (Plus)
            {
                object occasion = Occasion(who == ENEMY_STATE.IDLE || who == ENEMY_STATE.LOCKED ? OwnLock : who.ToString());
                (locked ? LockPower : UnlockPower).Invoke(null, new[] { occasion });
                return;
            }
            PowerBehaviour pb = EnvironmentManager.PowerBehaviour;
            if (pb != null) pb.LockedOut = locked;
        }

        static object Occasion(string name) { return Enum.Parse(Game.GetType("STATE_LOCK_OCCASION"), name); }

        // ---- the shop ----

        static readonly Func<HARDWARE_PRODUCTS, int> VanillaCount = Plus ? null
            : Bind<Func<HARDWARE_PRODUCTS, int>>(AccessTools.Method(typeof(InventoryManager), "GetProductCount", new[] { typeof(HARDWARE_PRODUCTS) }));
        static readonly Func<int> WifiBoostLevel = Bind<Func<int>>(Plus
            ? Getter(typeof(InventoryManager), "WifiDongleLevel") : Find(typeof(InventoryManager), "GetWifiBoostLevel"));

        /// <summary>How many of a shop item the hacker has picked up.</summary>
        public static int ProductCount(HARDWARE_PRODUCTS id)
        {
            if (!Plus) return VanillaCount(id);
            ProductsManager pm = GameManager.ManagerSlinger != null ? GameManager.ManagerSlinger.ProductsManager : null;
            if (pm == null) return 0;
            foreach (ShadowMarketProductDefinition def in pm.ShadowMarketProducts)
                if (def != null && def.productID == id) return def.productCurrentInventoryCount;
            return 0;
        }

        /// <summary>The bars the wifi dongle adds (0-2).</summary>
        public static int WifiBoost { get { return WifiBoostLevel(); } }

        // ---- police ----

        static readonly AccessTools.FieldRef<PoliceManager, bool> PoliceThreats = Plus ? null
            : AccessTools.FieldRefAccess<PoliceManager, bool>("threatsActive");

        /// <summary>The police trace counts down. WTTG2+ has no such flag: its trace runs from the first minute.</summary>
        public static bool PoliceTraceRuns(PoliceManager pm) { return Plus || PoliceThreats(pm); }

        /// <summary>
        /// The night's threats have begun, as far as the police know (1337 mode sets their flag without the StageManager's).
        /// WTTG2+ has no such flag; the event the world raised tells it.
        /// </summary>
        public static bool PoliceThreatsBegun(PoliceManager pm) { return Plus ? GameBridge.ThreatsActivatedInWorld : PoliceThreats(pm); }

        // ---- the title menu ----

        /// <summary>The title menu goes away and takes no more clicks.</summary>
        public static void DismissTitleMenu()
        {
            Type t = Plus ? PlusMenuType : typeof(TitleMainMenuHook);
            var menu = AccessTools.Field(t, "Ins").GetValue(null) as UnityEngine.Object;
            if (menu != null) AccessTools.Method(t, Plus ? "DismissMenu" : "Dismiss").Invoke(menu, null);
        }

        // ---- lookup (null when missing: the hook audit reports it) ----

        static MethodInfo Find(Type t, string name) { return t != null ? AccessTools.Method(t, name) : null; }

        static MethodInfo Getter(Type t, string property) { return t != null ? AccessTools.PropertyGetter(t, property) : null; }

        static T Bind<T>(MethodInfo m) where T : class
        {
            return m != null ? Delegate.CreateDelegate(typeof(T), m, false) as T : null;
        }
    }
}
