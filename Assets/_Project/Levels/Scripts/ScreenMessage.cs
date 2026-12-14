using System.Collections;
using Inanna.UI;
using TMPro;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Aviso curto no meio da tela (ex.: "O santuário se abriu"). Qualquer gatilho chama <see cref="Show"/>,
    /// inclusive por UnityEvent. O canvas é criado na primeira vez que precisa.
    /// </summary>
    public class ScreenMessage : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] float visibleSeconds = 3f;
        [SerializeField, Min(0f)] float fadeSeconds = 0.6f;
        [SerializeField, Min(1f)] float fontSize = 46f;
        [Tooltip("Altura do texto na tela (0 = embaixo, 1 = em cima).")]
        [SerializeField, Range(0f, 1f)] float screenHeight = 0.72f;
        [Tooltip("Som de quando o aviso aparece.")]
        [SerializeField] Inanna.Audio.SoundEffect sound = new Inanna.Audio.SoundEffect();

        const float TextPadding = 12f;

        Canvas _canvas;
        TextMeshProUGUI _text;
        UnityEngine.UI.Image _band;
        Coroutine _showing;

        public void Show(string message)
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(message)) return;
            EnsureCanvas();
            if (_showing != null) StopCoroutine(_showing);
            _showing = StartCoroutine(ShowRoutine(message));
            sound.Play2D();
        }

        IEnumerator ShowRoutine(string message)
        {
            _text.text = message;
            FitBand(message);
            _canvas.enabled = true;
            SetAlpha(1f);
            yield return new WaitForSeconds(visibleSeconds);

            for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
            {
                SetAlpha(1f - t / fadeSeconds);
                yield return null;
            }
            Hide();
        }

        // Corrotina morre com o objeto desligado: não deixa o aviso preso na tela.
        void OnDisable() => Hide();

        void OnDestroy()
        {
            if (_canvas) Destroy(_canvas.gameObject);
        }

        void Hide()
        {
            _showing = null;
            if (_canvas) _canvas.enabled = false;
        }

        // A faixa cresce com o texto: avisos longos quebram em várias linhas.
        void FitBand(string message)
        {
            var band = (RectTransform)_band.transform;
            float width = band.sizeDelta.x;
            float height = _text.GetPreferredValues(message, width - 2f * TextPadding, 0f).y + 2f * TextPadding;
            band.sizeDelta = new Vector2(width, Mathf.Max(fontSize * 2f, height));
        }

        void SetAlpha(float alpha)
        {
            var color = _text.color;
            color.a = alpha;
            _text.color = color;
            var bandColor = UIFactory.Panel;
            bandColor.a *= alpha;
            _band.color = bandColor;
        }

        void EnsureCanvas()
        {
            if (_canvas) return;
            _canvas = UIFactory.CreateCanvas("ScreenMessage", 100);
            // Faixa escura atrás do texto: o dourado some em cima de piso claro.
            var band = UIFactory.Rect("Faixa", _canvas.transform, new Vector2(0.5f, screenHeight), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, fontSize * 2f));
            _band = UIFactory.Image(band, UIFactory.Panel);
            var rect = UIFactory.Stretch("Texto", band, TextPadding);
            _text = UIFactory.Text(rect, "", fontSize, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        }
    }
}
