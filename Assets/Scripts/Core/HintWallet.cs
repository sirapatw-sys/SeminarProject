namespace MysteryGame.Core
{
    /// <summary>
    /// The player's hint tokens, kept in the save as a counter. A new game
    /// (or an old save with no wallet yet) starts with
    /// <see cref="GameDefinition.startingHintTokens"/>, granted once.
    /// </summary>
    public static class HintWallet
    {
        public const string StartedFlag = "hint_wallet.started";
        public const int DefaultStartingTokens = 3;

        public static int Balance(GameState state)
        {
            EnsureStarted(state);
            return state != null ? state.GetCounter(CounterIds.HintTokens) : 0;
        }

        public static bool CanAfford(GameState state, int amount)
        {
            return amount <= 0 || Balance(state) >= amount;
        }

        /// <summary>Takes tokens only when the whole amount is there. Zero always succeeds.</summary>
        public static bool TrySpend(GameState state, int amount)
        {
            if (state == null) return false;
            if (amount <= 0) return true;
            if (Balance(state) < amount) return false;
            state.AddCounter(CounterIds.HintTokens, -amount);
            return true;
        }

        /// <summary>Adds tokens from a purchase. Rewards that pay once use ActionType.GrantHintTokens.</summary>
        public static void Add(GameState state, int amount)
        {
            if (state == null || amount <= 0) return;
            EnsureStarted(state);
            state.AddCounter(CounterIds.HintTokens, amount);
        }

        private static void EnsureStarted(GameState state)
        {
            if (state == null || state.HasFlag(StartedFlag)) return;
            state.SetFlag(StartedFlag);
            GameDefinition game = GameDefinition.Current;
            int starting = game != null ? game.startingHintTokens : DefaultStartingTokens;
            if (starting > 0) state.AddCounter(CounterIds.HintTokens, starting);
        }
    }
}
