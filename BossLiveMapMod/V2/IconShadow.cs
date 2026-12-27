using UnityEngine;
using UnityEngine.UI;
using TrueShadow = LeTai.TrueShadow.TrueShadow;

namespace BossLiveMapMod.V2
{
    // The classic point-of-interest prefab has a centred black TrueShadow.
    // Reuse the game's renderer, sizing the blur to the actual map glyph.
    // A pooled icon creates at most one effect, only after explicit opt-in.
    internal struct IconShadow
    {
        private TrueShadow effect;

        internal void Apply(Image image, bool show)
        {
            if (!show || !image.enabled || image.sprite == null || image.color.a <= 0f)
            {
                Hide();
                return;
            }
            if (effect == null)
            {
                effect = image.gameObject.AddComponent<TrueShadow>();
                effect.IgnoreExternalActive = true;
                effect.UseCasterAlpha = true;
                effect.Color = Color.black;
                effect.OffsetDistance = 0f;
                effect.Spread = .683f;
                effect.ColorBleedMode = LeTai.TrueShadow.ColorBleedMode.Black;
            }
            effect.Size = image.rectTransform.rect.width;
            if (!effect.enabled) effect.enabled = true;
        }

        internal void Hide()
        {
            if (effect != null && effect.enabled) effect.enabled = false;
        }
    }
}
