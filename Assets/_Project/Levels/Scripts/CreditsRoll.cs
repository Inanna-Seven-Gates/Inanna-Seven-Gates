using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>Tela preta com os créditos subindo; no fim (ou com Esc/Enter) volta ao menu.</summary>
    public class CreditsRoll : MonoBehaviour
    {
        [SerializeField, TextArea(10, 40)] string text;
        [SerializeField, Min(0f)] float fadeSeconds = 2f;
        [SerializeField, Min(1f)] float scrollSeconds = 45f;
        [SerializeField] string menuScene = "MainMenu";
        [SerializeField] UnityEvent onStarted = new UnityEvent();

        bool _rolling;

        public void Roll()
        {
            if (_rolling) return;
            _rolling = true;
            onStarted.Invoke();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Canvas canvas = UIFactory.CreateCanvas("Creditos", 200);
            Image black = UIFactory.Image(UIFactory.Stretch("Fundo", canvas.transform), new Color(0f, 0f, 0f, 0f));

            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0f, 0f, 0f, t / fadeSeconds);
                yield return null;
            }
            black.color = Color.black;

            RectTransform block = UIFactory.Rect("Texto", canvas.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400f, 100f));
            TextMeshProUGUI label = UIFactory.Text(block, text, 34f, UIFactory.Gold, TextAlignmentOptions.Top);
            label.ForceMeshUpdate();
            block.sizeDelta = new Vector2(block.sizeDelta.x, label.preferredHeight);

            float end = 1080f + label.preferredHeight;
            for (float t = 0f; t < scrollSeconds; t += Time.unscaledDeltaTime)
            {
                block.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, end, t / scrollSeconds));
                if (SkipPressed()) break;
                yield return null;
            }

            SceneManager.LoadScene(menuScene);
        }

        static bool SkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
        }
    }
}
