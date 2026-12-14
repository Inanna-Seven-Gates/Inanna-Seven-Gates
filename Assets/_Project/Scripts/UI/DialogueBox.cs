using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Inanna.Player;

namespace Inanna.UI
{
    /// <summary>Fala de um diálogo: quem fala (vazio para narração) e o texto.</summary>
    [Serializable]
    public struct DialogueLine
    {
        public string Speaker;
        [TextArea(2, 5)] public string Text;

        public DialogueLine(string speaker, string text)
        {
            Speaker = speaker;
            Text = text;
        }
    }

    /// <summary>
    /// Caixa de diálogo na parte de baixo da tela. Pausa o jogo, escreve o texto aos poucos e, no fim,
    /// pode oferecer escolhas. E / Enter / Espaço avançam; setas ou WASD escolhem; Esc escolhe a última opção.
    /// </summary>
    public class DialogueBox : MonoBehaviour
    {
        const float CharactersPerSecond = 48f;

        static DialogueBox _current;

        IList<DialogueLine> _lines;
        string[] _choices;
        Action<int> _onFinished;
        int _index;
        float _visibleCharacters;
        int _choice;
        bool _showingChoices;
        int _openedFrame;

        TextMeshProUGUI _speaker, _text, _hint;
        readonly List<TextMeshProUGUI> _choiceLabels = new();
        readonly List<RectTransform> _choiceRows = new();
        Vector2 _lastMouse;
        bool _stickHeld;
        RectTransform _choiceRoot;

        public static bool IsOpen => _current;

        public static void Show(IList<DialogueLine> lines, string[] choices, Action<int> onFinished)
        {
            if (_current) Destroy(_current.gameObject);
            Canvas canvas = UIFactory.CreateCanvas("DialogueBox", 150);
            _current = canvas.gameObject.AddComponent<DialogueBox>();
            _current.Open(lines, choices, onFinished);
        }

        void Open(IList<DialogueLine> lines, string[] choices, Action<int> onFinished)
        {
            _lines = lines;
            _choices = choices ?? Array.Empty<string>();
            _onFinished = onFinished;
            _openedFrame = Time.frameCount;
            Build();
            PauseState.Pause(this);
            ShowLine(0);
        }

        void Build()
        {
            RectTransform shade = UIFactory.Stretch("Shade", transform);
            UIFactory.Image(shade, new Color(0f, 0f, 0f, 0.35f));

            RectTransform panel = UIFactory.Rect("Panel", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 60f), new Vector2(1300f, 250f));
            UIFactory.Image(panel, new Color(0.03f, 0.035f, 0.05f, 0.96f));
            Outline outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);

            _speaker = UIFactory.Text(UIFactory.Rect("Speaker", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -18f),
                new Vector2(600f, 36f)), "", 26f, UIFactory.Gold, TextAlignmentOptions.Left, FontStyles.Bold);
            _text = UIFactory.Text(UIFactory.Rect("Text", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -62f),
                new Vector2(1228f, 140f)), "", 25f, new Color(0.92f, 0.92f, 0.94f, 1f), TextAlignmentOptions.TopLeft);
            _text.lineSpacing = 8f;
            _hint = UIFactory.Text(UIFactory.Rect("Hint", panel, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 12f),
                new Vector2(500f, 28f)), "E  —  continuar", 17f, UIFactory.MutedText, TextAlignmentOptions.Right, FontStyles.Bold);

            _choiceRoot = UIFactory.Rect("Choices", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 18f),
                new Vector2(700f, 60f * Mathf.Max(1, _choices.Length)));
            for (int i = 0; i < _choices.Length; i++)
            {
                RectTransform row = UIFactory.Rect("Choice_" + i, _choiceRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -i * 60f), new Vector2(700f, 52f));
                UIFactory.Image(row, new Color(0.03f, 0.035f, 0.05f, 0.96f));
                _choiceRows.Add(row);
                _choiceLabels.Add(UIFactory.Text(UIFactory.Stretch("Label", row), _choices[i], 24f, Color.white,
                    TextAlignmentOptions.Center, FontStyles.Bold));
            }
            _choiceRoot.gameObject.SetActive(false);
        }

        void ShowLine(int index)
        {
            _index = index;
            DialogueLine line = _lines[index];
            _speaker.text = line.Speaker ?? "";
            _text.fontStyle = string.IsNullOrEmpty(line.Speaker) ? FontStyles.Italic : FontStyles.Normal;
            _text.text = line.Text ?? "";
            _text.maxVisibleCharacters = 0;
            _visibleCharacters = 0f;
        }

        void Update()
        {
            if (Time.frameCount == _openedFrame) return;
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool confirmKey = keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                                                   keyboard.spaceKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                              || gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonNorth.wasPressedThisFrame);

            if (_showingChoices)
            {
                UpdateChoices(keyboard, gamepad, confirmKey);
                return;
            }
            bool confirm = confirmKey || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

            int length = _text.text.Length;
            _visibleCharacters = Mathf.Min(length, _visibleCharacters + CharactersPerSecond * Time.unscaledDeltaTime);
            _text.maxVisibleCharacters = Mathf.FloorToInt(_visibleCharacters);
            if (!confirm) return;

            if (_text.maxVisibleCharacters < length)
            {
                _visibleCharacters = length;
                _text.maxVisibleCharacters = length;
            }
            else if (_index + 1 < _lines.Count) ShowLine(_index + 1);
            else if (_choices.Length > 0) OpenChoices();
            else Finish(-1);
        }

        void OpenChoices()
        {
            _showingChoices = true;
            _choice = 0;
            _choiceRoot.gameObject.SetActive(true);
            _hint.text = "Setas / WASD / mouse  —  escolher     E / clique  —  confirmar";
            if (Mouse.current != null) _lastMouse = Mouse.current.position.ReadValue();
            RefreshChoices();
        }

        void UpdateChoices(Keyboard keyboard, Gamepad gamepad, bool confirm)
        {
            int move = 0;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ||
                    keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) move = -1;
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ||
                    keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ||
                    keyboard.tabKey.wasPressedThisFrame) move = 1;
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Finish(_choices.Length - 1);
                    return;
                }
            }
            if (gamepad != null)
            {
                if (gamepad.dpad.up.wasPressedThisFrame) move = -1;
                if (gamepad.dpad.down.wasPressedThisFrame) move = 1;
                float stick = gamepad.leftStick.ReadValue().y;
                if (!_stickHeld && Mathf.Abs(stick) > 0.6f) move = stick > 0f ? -1 : 1;
                _stickHeld = Mathf.Abs(stick) > 0.4f;
                if (gamepad.buttonEast.wasPressedThisFrame)
                {
                    Finish(_choices.Length - 1);
                    return;
                }
            }
            if (move != 0)
            {
                _choice = (_choice + move + _choices.Length) % _choices.Length;
                RefreshChoices();
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 position = mouse.position.ReadValue();
                int hovered = ChoiceUnder(position);
                if (hovered >= 0 && hovered != _choice && (position - _lastMouse).sqrMagnitude > 1f)
                {
                    _choice = hovered;
                    RefreshChoices();
                }
                _lastMouse = position;
                if (mouse.leftButton.wasPressedThisFrame && hovered >= 0)
                {
                    Finish(hovered);
                    return;
                }
            }
            if (confirm) Finish(_choice);
        }

        int ChoiceUnder(Vector2 screenPoint)
        {
            for (int i = 0; i < _choiceRows.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(_choiceRows[i], screenPoint, null)) return i;
            return -1;
        }

        void RefreshChoices()
        {
            for (int i = 0; i < _choiceLabels.Count; i++)
            {
                bool selected = i == _choice;
                _choiceLabels[i].text = selected ? $"›  {_choices[i]}  ‹" : _choices[i];
                _choiceLabels[i].color = selected ? UIFactory.Gold : UIFactory.MutedText;
            }
        }

        void Finish(int choice)
        {
            Action<int> callback = _onFinished;
            _onFinished = null;
            PauseState.Resume(this);
            if (_current == this) _current = null;
            Destroy(gameObject);
            callback?.Invoke(choice);
        }

        void OnDestroy()
        {
            PauseState.Resume(this);
            if (_current == this) _current = null;
        }
    }
}
