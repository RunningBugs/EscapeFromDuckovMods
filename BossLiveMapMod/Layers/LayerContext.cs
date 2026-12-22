using System.Collections.Generic;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Shared context provided to all layers during initialization.
    /// Contains references to commonly needed game objects and configuration.
    /// </summary>
    public class LayerContext
    {
        /// <summary>
        /// Reference to the main player character.
        /// </summary>
        public CharacterMainControl MainCharacter { get; set; }

        private readonly Dictionary<CharacterMainControl, bool> loot = new Dictionary<CharacterMainControl, bool>();
        public void InvalidateLoot() => loot.Clear();

        public bool HasHighValueLoot(CharacterMainControl character)
        {
            int threshold = ModConfig.HighValueLootThreshold;
            if (threshold <= 0 || character == null) return false;
            if (loot.TryGetValue(character, out var cached)) return cached;

            var owner = character.CharacterItem;
            var inventory = owner != null ? owner.Inventory : null;
            long value = 0;
            if (inventory != null)
            {
                foreach (var item in inventory)
                {
                    if (item == null || item.Value <= 0) continue;
                    value += (long)item.Value * System.Math.Max(1, item.StackCount);
                    if (value >= threshold) break;
                }
            }
            return loot[character] = value >= threshold;
        }

        public static bool IsBoss(CharacterMainControl character) =>
            character != null && character.isBossCharacter;

        /// <summary>
        /// The player's current team.
        /// </summary>
        public Teams PlayerTeam { get; set; }

        /// <summary>
        /// Whether the map is currently open.
        /// </summary>
        public bool IsMapActive { get; set; }

        /// <summary>
        /// Reference to the spawn monitor.
        /// </summary>
        public BossLiveMapMod.CharacterSpawnMonitor SpawnMonitor { get; set; }

        /// <summary>
        /// Update the context with current player information.
        /// Should be called when the player character or team changes.
        /// </summary>
        public void RefreshPlayerInfo()
        {
            try
            {
                MainCharacter = CharacterMainControl.Main;
                if (MainCharacter == null)
                {
                    MainCharacter = LevelManager.Instance?.MainCharacter;
                }

                PlayerTeam = MainCharacter != null ? MainCharacter.Team : Teams.player;
            }
            catch
            {
                // Fallback to defaults if player info is unavailable
                MainCharacter = null;
                PlayerTeam = Teams.player;
            }
        }
    }
}
