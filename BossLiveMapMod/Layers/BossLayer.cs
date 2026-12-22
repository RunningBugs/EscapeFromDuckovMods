using Duckov.MiniMaps;
using UnityEngine;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Layer that tracks boss characters and displays markers on the map.
    /// Use the same flag that the game uses for kill statistics.
    /// </summary>
    public class BossLayer : BaseMapLayer
    {
        public override string LayerName => "Boss Tracking";

        public override bool IsEnabled => ModConfig.ShowMarkers;
        public override int Priority => 100;

        protected override bool ShouldTrackCharacter(CharacterMainControl character)
        {
            return LayerContext.IsBoss(character);
        }

        protected override Color GetMarkerColor(CharacterMainControl character)
        {
            var relation = GetTeamRelation(character);
            return MarkerVisuals.GetMarkerColor(CharacterRole.Boss, relation);
        }

        protected override Sprite GetMarkerIcon(CharacterMainControl character)
        {
            var relation = GetTeamRelation(character);
            return MarkerVisuals.GetMarkerIcon(CharacterRole.Boss, relation);
        }
    }
}
