using System;

namespace BossLiveMapMod
{
    /// <summary>
    /// Static event system for character lifecycle notifications.
    /// Allows layers to react to character spawns and destructions without polling.
    /// </summary>
    public static class CharacterLifecycleEvents
    {
        /// <summary>
        /// Fired when a new character is spawned in the game world.
        /// This event is raised by CharacterSpawnMonitor when it detects a new character
        /// in any CharacterSpawnerRoot's createdCharacters list.
        /// </summary>
        public static event Action<CharacterMainControl> OnCharacterSpawned;

        /// <summary>
        /// Fired when a character is destroyed (dies or GameObject is destroyed).
        /// This event is raised when Health.OnDead is triggered or when a character
        /// GameObject is no longer valid.
        /// </summary>
        public static event Action<CharacterMainControl> OnCharacterDestroyed;

        /// <summary>
        /// Notify all subscribers that a character has spawned.
        /// Called by CharacterSpawnMonitor.
        /// </summary>
        internal static void NotifyCharacterSpawned(CharacterMainControl character)
        {
            if (ReferenceEquals(character, null))
                return;

            try
            {
                OnCharacterSpawned?.Invoke(character);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[BossLiveMapMod] Error in OnCharacterSpawned event: {ex}");
            }
        }

        /// <summary>
        /// Notify all subscribers that a character has been destroyed.
        /// Called by CharacterSpawnMonitor.
        /// </summary>
        internal static void NotifyCharacterDestroyed(CharacterMainControl character)
        {
            if (ReferenceEquals(character, null))
                return;

            try
            {
                OnCharacterDestroyed?.Invoke(character);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[BossLiveMapMod] Error in OnCharacterDestroyed event: {ex}");
            }
        }

        /// <summary>
        /// Clear all event subscriptions. Called when mod is disabled.
        /// </summary>
        internal static void ClearAllSubscriptions()
        {
            OnCharacterSpawned = null;
            OnCharacterDestroyed = null;
        }
    }
}
