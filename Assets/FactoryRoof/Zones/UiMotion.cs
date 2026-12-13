using UnityEngine;

namespace FactoryZones
{
    /// <summary>Slides and fades a panel in or out instead of switching it on or off.</summary>
    internal sealed class UiMotion : MonoBehaviour
    {
        private const float Seconds = 0.38f;

        private RectTransform rect;
        private CanvasGroup group;
        private Vector2 home;
        private Vector2 away;
        private float amount;
        private bool wanted;

        /// <param name="from">Where the panel comes in from, relative to where it rests.</param>
        public static UiMotion Add(RectTransform panel, Vector2 from)
        {
            var motion = panel.gameObject.AddComponent<UiMotion>();
            motion.rect = panel;
            motion.group = panel.gameObject.AddComponent<CanvasGroup>();
            motion.home = panel.anchoredPosition;
            motion.away = from;
            panel.gameObject.SetActive(false);
            return motion;
        }

        public void Show(bool show)
        {
            wanted = show;
            // A panel on its way out no longer takes clicks.
            group.blocksRaycasts = show;
            if (show && !gameObject.activeSelf)
            {
                amount = 0f;
                gameObject.SetActive(true);
                Apply();
            }
        }

        private void Update()
        {
            float target = wanted ? 1f : 0f;
            if (!Mathf.Approximately(amount, target))
            {
                amount = Mathf.MoveTowards(amount, target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Seconds);
                Apply();
            }

            if (!wanted && amount <= 0f) gameObject.SetActive(false);
        }

        private void Apply()
        {
            float eased = 1f - Mathf.Pow(1f - amount, 3f);
            group.alpha = eased;
            rect.anchoredPosition = home + away * (1f - eased);
        }
    }
}
