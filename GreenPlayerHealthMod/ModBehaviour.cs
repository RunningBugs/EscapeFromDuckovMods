using Duckov.UI;
using UnityEngine;
using UnityEngine.UI;

namespace GreenPlayerHealthMod
{
    public sealed class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private Health boundHealth;
        private HealthBar boundBar;
        private Image fill;
        private Color previous;
        private float nextLookup;

        private void OnEnable()
        {
            Health.OnRequestHealthBar += OnRequest;
            nextLookup = 0f;
        }

        private void OnDisable()
        {
            Health.OnRequestHealthBar -= OnRequest;
            ReleaseTint();
        }

        private void OnRequest(Health health)
        {
            if (health != null && health.IsMainCharacterHealth) nextLookup = 0f;
        }

        private static bool Green(Color color) =>
            color.r == 0f && color.g == 1f && color.b == 0f;

        private void ReleaseTint()
        {
            // A pooled bar may already have been reassigned to an enemy.
            if (boundBar != null && boundHealth != null && boundBar.target == boundHealth &&
                fill != null && Green(fill.color))
            {
                previous.a = fill.color.a;
                fill.color = previous;
            }
            boundBar = null;
            boundHealth = null;
            fill = null;
        }

        private void LateUpdate()
        {
            if (!LevelManager.LevelInited)
            {
                if (boundHealth != null || fill != null) ReleaseTint();
                return;
            }
            var player = CharacterMainControl.Main;
            var health = player != null ? player.Health : null;
            if (health == null || boundHealth != health || boundBar == null ||
                boundBar.target != health || !boundBar.isActiveAndEnabled || fill == null)
            {
                if (boundBar != null || fill != null || boundHealth != null) ReleaseTint();
                if (health == null || Time.unscaledTime < nextLookup) return;
                nextLookup = Time.unscaledTime + 0.25f;
                var manager = HealthBarManager.Instance;
                if (manager == null) return;
                var bar = manager.GetActiveHealthBar(health);
                if (bar == null || !bar.isActiveAndEnabled || bar.target != health || bar.fill == null) return;
                boundBar = bar;
                boundHealth = health;
                fill = bar.fill;
                previous = fill.color;
            }

            // HealthBar.Refresh rewrites the gradient on damage. Leave the damage
            // trail, icons, and transparency entirely under the game's control.
            Color current = fill.color;
            if (!Green(current))
            {
                previous = current;
                fill.color = new Color(0f, 1f, 0f, current.a);
            }
        }
    }
}
