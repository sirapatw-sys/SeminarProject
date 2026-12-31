using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;

namespace MysteryGame.Tests
{
    /// <summary>Story v2 phase 3: tokens, the simulated shop and the hint button's scope.</summary>
    public class HintWalletTests : GameStateFixture
    {
        [TearDown]
        public void ResetStatics()
        {
            HintStore.Current = null;
            HintRequestScope.End();
        }

        [Test]
        public void NewGameStartsWithTokensOnce()
        {
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens));
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens), "not granted again");
            State.ResetState();
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens), "a new game starts over");
        }

        [Test]
        public void SpendingNeverGoesBelowZero()
        {
            Assert.That(HintWallet.TrySpend(State, 2), Is.True);
            Assert.That(HintWallet.TrySpend(State, 5), Is.False);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(1));
            Assert.That(HintWallet.TrySpend(State, 0), Is.True, "free tiers always go through");
            Assert.That(HintWallet.CanAfford(State, 1), Is.True);
            Assert.That(HintWallet.CanAfford(State, 2), Is.False);
        }

        [Test]
        public void RewardsBeforeTheWalletStartsStillAddUp()
        {
            new ActionCommand { type = ActionType.GrantHintTokens, targetId = "room01_complete", amount = 2 }.Execute(State);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens + 2));
        }

        [Test]
        public void BuyingAddsTokensAndAShopHistoryLine()
        {
            var pack = HintStore.Current.Packs.First(p => p.Tokens == 5);
            bool? ok = null;
            HintStore.Buy(State, pack, (success, message) => ok = success);
            Assert.That(ok, Is.True);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens + 5));
            Assert.That(State.GetJournal().Any(e => e.Id == "shop.1" && e.Text.Contains("โหมดทดลอง")), Is.True);
            Assert.That(HintStore.Current.IsSimulated, Is.True);
        }

        [Test]
        public void DeclinedPurchaseAddsNothing()
        {
            var store = new MockHintStore { FailNext = true };
            HintStore.Current = store;
            bool? ok = null;
            HintStore.Buy(State, store.Packs[0], (success, message) => ok = success);
            Assert.That(ok, Is.False);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(HintWallet.DefaultStartingTokens));
            Assert.That(State.GetJournal().Any(e => e.Id.StartsWith("shop.")), Is.False);
        }

        [Test]
        public void ScopeMakesEveryRebuildUseTheButtonRequest()
        {
            State.SetCurrentScene("Room01");
            State.SetRelationship("Alice", 50);
            HintRequestScope.Begin("Alice", new HintRequest { Tier = HintTier.Link });
            var context = NpcKnowledgeContextBuilder.BuildForMessage("Alice", "Room01", State, "(ขอคำใบ้: บอกว่าอะไรต่อกัน)");
            Assert.That(context.RequestedTier, Is.EqualTo(HintTier.Link));
            Assert.That(context.PlayerAskedForHint, Is.True);

            var other = NpcKnowledgeContextBuilder.BuildForMessage("Sena", "Room01", State, "สวัสดี");
            Assert.That(other.RequestedTier, Is.Null, "the scope belongs to one NPC");
            HintRequestScope.End();
            Assert.That(NpcKnowledgeContextBuilder.BuildForMessage("Alice", "Room01", State, "สวัสดี").RequestedTier, Is.Null);
        }

        [Test]
        public void SituationLinesCarryNoHintContent()
        {
            State.SetCurrentScene("Room01");
            State.SetRelationship("Alice", 80);
            State.SetFlag("found_note");   // the drawer step is open
            State.AddCounter(CounterIds.Attempts("open_drawer"), 2);
            var context = NpcKnowledgeContextBuilder.Build("Alice", "Room01", State, true,
                new HintRequest { Tier = HintTier.Method, Message = "ลิ้นชัก" });
            string lines = AiDialogueGenerator.HintSituationLines(context);
            Assert.That(lines, Does.Contain("2 ครั้ง"));
            Assert.That(lines, Does.Not.Contain("4592"));
            foreach (string term in context.Room.gameplayTerms)
                Assert.That(lines, Does.Not.Contain(term), "no object names in the tone notes: " + term);
        }
    }
}
