using MysteryGame.Core;
using NUnit.Framework;

namespace MysteryGame.Tests
{
    /// <summary>Story v2 phase 9: the F11 overlay shows what the hint selector sees.</summary>
    public class HintDebugOverlayTests : GameStateFixture
    {
        [Test]
        public void TheOverlayListsOpenStepsScoresAndTheOffer()
        {
            State.SetCurrentScene("Room01");
            State.SetRelationship("Alice", 50);
            string text = HintDebugOverlay.Describe(State, "Room01", "Alice", "นาฬิกามีอะไรไหม");
            Assert.That(text, Does.Contain("read_wall_clock"));
            Assert.That(text, Does.Contain("topic"));
            Assert.That(text, Does.Contain("token " + HintWallet.Balance(State)));
            Assert.That(text, Does.Contain("ให้ได้ถึงขั้น 2"));
            Assert.That(HintDebugOverlay.Describe(State, "Room02", "Sena", ""), Does.Contain("ไม่ให้คำใบ้"));
        }
    }
}
