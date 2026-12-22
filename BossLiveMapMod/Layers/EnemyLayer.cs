using UnityEngine;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Layer that tracks hostile (enemy) non-boss characters.
    /// </summary>
    public class EnemyLayer : BaseMapLayer
    {
        public override string LayerName => "Enemy Tracking";

        public override bool IsEnabled => ModConfig.ShowMarkers && ModConfig.ShowAllEnemies;
        public override int Priority => 50;

        protected override bool ShouldTrackCharacter(CharacterMainControl character) =>
            IsEligibleEnemy(character) && !_context.HasHighValueLoot(character);

        protected bool IsEligibleEnemy(CharacterMainControl character)
        {
            if (character == null)
                return false;

            // Don't track bosses (handled by BossLayer)
            if (LayerContext.IsBoss(character))
                return false;

            // Only track hostile characters
            var relation = GetTeamRelation(character);
            if (relation != TeamRelation.Hostile)
                return false;

            // Check "Nearby Only" filter
            if (ModConfig.ShowNearbyOnly && !IsCharacterNearby(character))
                return false;

            return true;
        }

        protected override Color GetMarkerColor(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerColor(CharacterRole.NonBoss, TeamRelation.Hostile);
        }

        protected override Sprite GetMarkerIcon(CharacterMainControl character)
        {
            return MarkerVisuals.GetMarkerIcon(CharacterRole.NonBoss, TeamRelation.Hostile);
        }

        /// <summary>
        /// Check if character is within "nearby" range (100 units).
        /// </summary>
        private bool IsCharacterNearby(CharacterMainControl character)
        {
            if (character == null || _context.MainCharacter == null)
                return false;

            try
            {
                float distance = Vector3.Distance(character.transform.position, _context.MainCharacter.transform.position);
                return distance <= 100f;
            }
            catch
            {
                return false;
            }
        }
    }
}
