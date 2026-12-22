using UnityEngine;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Layer that tracks friendly (same-team) characters.
    /// </summary>
    public class FriendlyLayer : BaseMapLayer
    {
        public override string LayerName => "Friendly Tracking";

        public override bool IsEnabled => ModConfig.ShowMarkers;
        public override int Priority => 10;

        protected override bool ShouldTrackCharacter(CharacterMainControl character)
        {
            if (character == null)
                return false;

            // Don't track the main player character
            if (character == _context.MainCharacter)
                return false;

            // Don't track bosses (handled by BossLayer)
            if (LayerContext.IsBoss(character))
                return false;

            // Only track same-team characters
            var relation = GetTeamRelation(character);
            return relation == TeamRelation.SameTeam;
        }

        protected override Color GetMarkerColor(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerColor(CharacterRole.NonBoss, TeamRelation.SameTeam);
        }

        protected override Sprite GetMarkerIcon(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerIcon(CharacterRole.NonBoss, TeamRelation.SameTeam);
        }
    }
}
