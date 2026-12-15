using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Claw
{
    /// <summary>Scene handoff for the menu. Opening Prologue on its own has no registered listener.</summary>
    public sealed class ShopLaunch : MonoBehaviour
    {
        public const string BootScene = "Boot", PrologueScene = "Prologue", ShopScene = "Shop";
        const string CashPreference = "Shop.CollectCashAutomatically";
        const string LastSlotPreference = "Shop.LastSlot";

        public static string SaveRoot { get; set; }
        public static string Root => SaveRoot ?? Application.persistentDataPath;
        public static int LastSlot => SaveRoot == null ? PlayerPrefs.GetInt(LastSlotPreference, 0) : 0;
        public static bool CollectCashAutomatically { get; set; } = true;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public static DayScript NextShopScript { get; set; }

        internal static DayScript TakeShopScript()
        {
            var script = NextShopScript;
            NextShopScript = null;
            return script;
        }
#endif
        internal static Arrival PendingArrival { get; private set; }
        internal sealed class Arrival
        {
            public SaveTree tree;
            public string nodeId;
            public GameState state;
            public bool replaceSlot;
        }

        SaveTree _prologueTree;
        bool _replaceSlot;
        PrologueDirector _prologue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            PendingArrival = null;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            NextShopScript = null;
#endif
            SaveRoot = null;
            CollectCashAutomatically = PlayerPrefs.GetInt(CashPreference, 1) != 0;
        }

        public static void SetCashCollectionPreference(bool automatic)
        {
            CollectCashAutomatically = automatic;
            PlayerPrefs.SetInt(CashPreference, automatic ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static void RememberSlot(SaveTree tree)
        {
            if (tree == null || SaveRoot != null || LastSlot == tree.Slot) return;
            PlayerPrefs.SetInt(LastSlotPreference, tree.Slot);
            PlayerPrefs.Save();
        }

        public static void Begin(SaveTree tree, bool replaceSlot)
        {
            PrologueDirector.ResetProgress();
            var flow = new GameObject("Prologue Handoff").AddComponent<ShopLaunch>();
            DontDestroyOnLoad(flow.gameObject);
            flow._prologueTree = tree;
            flow._replaceSlot = replaceSlot;
            SceneManager.sceneLoaded += flow.PrologueLoaded;
            SceneManager.LoadScene(PrologueScene);
        }

        void PrologueLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_prologue != null) _prologue.PrologueCompleted -= EnterFirstMorning;
            if (scene.name != PrologueScene)
            {
                Destroy(gameObject);
                return;
            }
            _prologue = FindAnyObjectByType<PrologueDirector>();
            if (_prologue != null) _prologue.PrologueCompleted += EnterFirstMorning;
        }

        void EnterFirstMorning()
        {
            SceneManager.sceneLoaded -= PrologueLoaded;
            PendingArrival = new Arrival
            {
                tree = _prologueTree, replaceSlot = _replaceSlot,
                state = GameState.NewGame(BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0))
            };
            SceneManager.LoadScene(ShopScene);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= PrologueLoaded;
            if (_prologue != null) _prologue.PrologueCompleted -= EnterFirstMorning;
        }

        public static bool Continue(SaveTree tree, string nodeId, out SaveEntry fallback)
        {
            if (!tree.TryRead(nodeId, out var state, out fallback)) return false;
            PendingArrival = new Arrival { tree = tree, state = state, nodeId = nodeId };
            SceneManager.LoadScene(ShopScene);
            return true;
        }

        internal static Arrival TakeArrival()
        {
            var arrival = PendingArrival;
            PendingArrival = null;
            return arrival;
        }
    }
}
