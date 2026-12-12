using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Inanna.Combat;

namespace Inanna.UI
{
    /// <summary>Barra de vida de chefe no topo da tela, com nome, título, rastro de dano e linha de dica.</summary>
    public class BossHealthBar : MonoBehaviour
    {
        const float Width = 760f;

        Health _health;
        Image _fill;
        Image _trail;
        TextMeshProUGUI _hint;
        CanvasGroup _group;
        float _trailHoldUntil;

        public static BossHealthBar Create(Health health, string bossName, string title)
        {
            Canvas canvas = UIFactory.CreateCanvas("BossHealthBar", 5);
            BossHealthBar bar = canvas.gameObject.AddComponent<BossHealthBar>();
            bar.Build(canvas.transform, bossName, title);
            bar.Bind(health);
            return bar;
        }

        void Build(Transform root, string bossName, string title)
        {
            _group = root.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            RectTransform frame = UIFactory.Rect("Frame", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(Width + 12f, 30f));
            UIFactory.Image(frame, new Color(0f, 0f, 0f, 0.75f));
            frame.gameObject.AddComponent<Outline>().effectColor = new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.6f);

            RectTransform trail = UIFactory.Stretch("Trail", frame, 6f);
            _trail = UIFactory.FilledImage(trail, new Color(0.95f, 0.85f, 0.6f, 0.85f), null, Image.FillMethod.Horizontal, 0);
            RectTransform fill = UIFactory.Stretch("Fill", frame, 6f);
            _fill = UIFactory.FilledImage(fill, new Color(0.62f, 0.12f, 0.2f, 1f), null, Image.FillMethod.Horizontal, 0);

            RectTransform nameRect = UIFactory.Rect("Name", frame, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(Width, 40f));
            UIFactory.Text(nameRect, bossName.ToUpperInvariant(), 30f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            RectTransform titleRect = UIFactory.Rect("Title", frame, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(Width, 28f));
            UIFactory.Text(titleRect, title, 20f, UIFactory.MutedText, TextAlignmentOptions.Center, FontStyles.Italic);

            RectTransform hintRect = UIFactory.Rect("Hint", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1100f, 60f));
            _hint = UIFactory.Text(hintRect, string.Empty, 26f, Color.white, TextAlignmentOptions.Center);
            _hint.gameObject.SetActive(false);
        }

        void Bind(Health health)
        {
            _health = health;
            if (!_health) return;
            _health.Changed += OnChanged;
            OnChanged(_health.Current, _health.Max);
            _trail.fillAmount = _fill.fillAmount;
        }

        void OnDestroy()
        {
            if (_health) _health.Changed -= OnChanged;
        }

        void OnChanged(float current, float max)
        {
            _fill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _trailHoldUntil = Time.time + 0.45f;
        }

        void Update()
        {
            if (_trail.fillAmount < _fill.fillAmount) _trail.fillAmount = _fill.fillAmount;
            else if (Time.time >= _trailHoldUntil)
                _trail.fillAmount = Mathf.MoveTowards(_trail.fillAmount, _fill.fillAmount, Time.deltaTime * 0.6f);
        }

        public void SetHint(string text)
        {
            if (!_hint) return;
            _hint.text = text ?? string.Empty;
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void FadeOutAndDestroy(float delay)
        {
            SetHint(null);
            StartCoroutine(FadeRoutine(delay));
        }

        IEnumerator FadeRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
            {
                _group.alpha = 1f - t;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
