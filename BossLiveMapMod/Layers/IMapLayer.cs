namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Interface for map layers that track and display information on the minimap.
    /// Each layer is responsible for a specific type of tracking (e.g., bosses, enemies, high-value loot).
    /// </summary>
    public interface IMapLayer
    {
        /// <summary>
        /// Display name of the layer (e.g., "Boss Tracking", "High Value Loot").
        /// </summary>
        string LayerName { get; }

        /// <summary>
        /// Whether this layer is currently enabled. Controlled by ModConfig.
        /// </summary>
        bool IsEnabled { get; }

        /// <summary>
        /// Priority of the layer. Higher values indicate higher priority.
        /// </summary>
        int Priority { get; }

        /// <summary>
        /// Initialize the layer with shared context.
        /// Called once when the mod is enabled.
        /// </summary>
        /// <param name="context">Shared context including player reference, config, etc.</param>
        void Initialize(LayerContext context);

        /// <summary>
        /// Called when the map is opened by the player.
        /// Layers can perform setup specific to map display (e.g., showing markers).
        /// </summary>
        void OnMapOpened();

        /// <summary>
        /// Called when the map is closed by the player.
        /// Layers can perform cleanup (e.g., hiding markers, but not destroying them).
        /// </summary>
        void OnMapClosed();

        /// <summary>
        /// Update the layer. Called each frame when the map is active.
        /// </summary>
        /// <param name="deltaTime">Time since last frame.</param>
        void Update(float deltaTime);

        /// <summary>
        /// Clean up the layer. Called when the mod is disabled.
        /// Layers should unsubscribe from events and destroy all created objects.
        /// </summary>
        void Destroy();
    }
}
