using System;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Encapsulates data for a single map marker.
    /// Used by BaseMapLayer to track markers created for characters.
    /// </summary>
    public class MarkerData
    {
        /// <summary>
        /// The character this marker represents.
        /// </summary>
        public CharacterMainControl Character;

        // Keep the original map binding on cosmetic and team refreshes.
        internal string ZoneId;

        /// <summary>
        /// The GameObject containing the marker POI.
        /// </summary>
        public UnityEngine.GameObject MarkerObject;

        /// <summary>
        /// The SimplePointOfInterest component on the marker.
        /// </summary>
        public Duckov.MiniMaps.SimplePointOfInterest Poi;

        /// <summary>
        /// Display name of the character (may be empty if names are hidden).
        /// </summary>
        public string DisplayName;

        /// <summary>
        /// Whether the character is within active range (e.g., 100 units).
        /// </summary>
        public bool IsActive;

        /// <summary>
        /// Last color applied to the marker (to avoid redundant updates).
        /// </summary>
        public UnityEngine.Color LastAppliedColor;

        /// <summary>
        /// Last known team of the character (for detecting team changes).
        /// </summary>
        public Teams LastKnownTeam;

        /// <summary>
        /// Handler for team change events (stored to allow unsubscription).
        /// </summary>
        public Action<Teams> TeamChangedHandler;

        /// <summary>
        /// Whether the character had a pre-existing POI component.
        /// </summary>
        public bool HasPreexistingPoi;
    }
}
