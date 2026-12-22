using UnityEngine;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Layer that tracks neutral characters.
    /// </summary>
    public class NeutralLayer : BaseMapLayer
    {
        public override string LayerName => "Neutral Tracking";

        public override bool IsEnabled => ModConfig.ShowMarkers;
        public override int Priority => 30;

        protected override bool ShouldTrackCharacter(CharacterMainControl character)
        {
            if (character == null)
                return false;

            // Don't track bosses (handled by BossLayer)
            if (LayerContext.IsBoss(character))
                return false;

            // Only track neutral characters
            var relation = GetTeamRelation(character);
            return relation == TeamRelation.Neutral;
        }

        protected override Color GetMarkerColor(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerColor(CharacterRole.NonBoss, TeamRelation.Neutral);
        }

        protected override Sprite GetMarkerIcon(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerIcon(CharacterRole.NonBoss, TeamRelation.Neutral);
        }
    }
}
