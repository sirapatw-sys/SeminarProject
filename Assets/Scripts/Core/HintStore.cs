using System;
using System.Collections.Generic;

namespace MysteryGame.Core
{
    /// <summary>A token pack on sale. Prices are shown only; the mock store charges nothing.</summary>
    public sealed class HintPack
    {
        public string PackId;
        public int Tokens;
        public int PriceBaht;
    }

    /// <summary>
    /// Where token packs are bought. The game only talks to this interface,
    /// so a real store (e.g. Unity IAP's fake store) can replace the mock
    /// later without touching the shop screen.
    /// </summary>
    public interface IHintStore
    {
        bool IsSimulated { get; }
        IReadOnlyList<HintPack> Packs { get; }

        /// <summary>Calls done(success, message) once. Tokens are added by HintStore.Buy, not here.</summary>
        void Purchase(HintPack pack, Action<bool, string> done);
    }

    /// <summary>A pretend store: every purchase succeeds, no money changes hands.</summary>
    public sealed class MockHintStore : IHintStore
    {
        private static readonly HintPack[] AllPacks =
        {
            new HintPack { PackId = "tokens_5", Tokens = 5, PriceBaht = 29 },
            new HintPack { PackId = "tokens_15", Tokens = 15, PriceBaht = 79 },
            new HintPack { PackId = "tokens_40", Tokens = 40, PriceBaht = 179 },
        };

        /// <summary>Tests set this to see a declined purchase.</summary>
        public bool FailNext;

        public bool IsSimulated { get { return true; } }
        public IReadOnlyList<HintPack> Packs { get { return AllPacks; } }

        public void Purchase(HintPack pack, Action<bool, string> done)
        {
            if (FailNext || pack == null)
            {
                FailNext = false;
                done?.Invoke(false, "การซื้อไม่สำเร็จ (จำลอง) ยังไม่ได้รับ token");
                return;
            }

            done?.Invoke(true, "ได้รับ " + pack.Tokens + " token (โหมดทดลอง ไม่มีการตัดเงินจริง)");
        }
    }

    /// <summary>The store in use and the one way a purchase becomes tokens.</summary>
    public static class HintStore
    {
        private static IHintStore current;

        public static IHintStore Current
        {
            get { return current ?? (current = new MockHintStore()); }
            set { current = value; }
        }

        /// <summary>
        /// Buys a pack; on success adds its tokens and a line to the journal's
        /// shop history. done(success, message) is called once.
        /// </summary>
        public static void Buy(GameState state, HintPack pack, Action<bool, string> done)
        {
            if (state == null || pack == null || pack.Tokens <= 0)
            {
                done?.Invoke(false, "ซื้อแพ็กนี้ไม่ได้");
                return;
            }

            Current.Purchase(pack, (ok, message) =>
            {
                if (ok)
                {
                    HintWallet.Add(state, pack.Tokens);
                    state.AddCounter("shop.purchases", 1);
                    state.AddJournalEntry("shop." + state.GetCounter("shop.purchases"), "ประวัติร้านค้า",
                        "ซื้อ " + pack.Tokens + " token ราคา " + pack.PriceBaht + " บาท" +
                        (Current.IsSimulated ? " (โหมดทดลอง ไม่มีการตัดเงินจริง)" : string.Empty));
                }

                done?.Invoke(ok, message);
            });
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { current = null; }
    }
}
