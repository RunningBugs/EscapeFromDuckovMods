using UnityEngine;

namespace BossLiveMapMod.Layers
{
    // Share the same team and distance filters as the ordinary enemy layer.
    // Each character receives one icon, even when carrying expensive loot.
    public class HighValueLootLayer : EnemyLayer
    {
        public override string LayerName => "High Value Loot Tracking";
        public override int Priority => 90;
        public override bool IsEnabled => base.IsEnabled && ModConfig.HighValueLootThreshold > 0;

        protected override bool ShouldTrackCharacter(CharacterMainControl character) =>
            IsEligibleEnemy(character) && _context.HasHighValueLoot(character);

        protected override Color GetMarkerColor(CharacterMainControl character) =>
            new Color(1f, 0.84f, 0f);

        protected override Sprite GetMarkerIcon(CharacterMainControl character)
        {
            var icons = Duckov.MiniMaps.MapMarkerManager.Icons;
            return icons != null && icons.Count > 7 ? icons[7] : base.GetMarkerIcon(character);
        }
    }
}
