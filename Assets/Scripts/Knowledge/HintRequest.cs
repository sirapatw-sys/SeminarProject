namespace MysteryGame.Knowledge
{
    /// <summary>
    /// An explicit request for a hint of one tier (the hint button), as
    /// opposed to a typed message that merely sounds like asking for help.
    /// Message is what the player last said, used only to pick the topic.
    /// </summary>
    public sealed class HintRequest
    {
        public HintTier Tier;
        public string Message = string.Empty;
    }
}
