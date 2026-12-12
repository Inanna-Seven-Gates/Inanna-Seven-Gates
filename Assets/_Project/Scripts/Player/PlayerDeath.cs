using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Inanna.Combat;
using Inanna.Player;
using Inanna.UI;

/// <summary>
/// Ao morrer, Inanna para e fica cinza. Depois de um instante aparece a tela "Você morreu." com o botão
/// Continuar, que recarrega a fase do zero a partir do último checkpoint.
/// </summary>
public class PlayerDeath : MonoBehaviour
{
    [SerializeField] private Health health;
    [SerializeField] private Animator animator;
    [SerializeField] private MonoBehaviour[] scriptsToDisable;

    [Header("Tela de morte")]
    [SerializeField] private float screenDelay = 1.2f;
    [SerializeField] private float fadeDuration = 0.5f;
    [SerializeField] private string message = "Você morreu.";
    [SerializeField] private string continueLabel = "Continuar";

    private bool hasDied;
    private Canvas screen;

    private void Awake()
    {
        if (health == null)
            health = GetComponent<Health>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (health != null)
            health.Died += Die;
    }

    private void OnDisable()
    {
        if (health != null)
            health.Died -= Die;
    }

    private void OnDestroy()
    {
        PauseState.Resume(this);
        if (screen != null)
            Destroy(screen.gameObject);
    }

    private void Die()
    {
        if (hasDied) return;
        hasDied = true;

        DisableGameplay();
        StartCoroutine(ShowScreen());
    }

    private void DisableGameplay()
    {
        Disable(GetComponent<PlayerInputReader>());
        Disable(GetComponent<PlayerMotor>());
        Disable(GetComponent<PlayerAim>());
        Disable(GetComponent<PlayerMelee>());
        Disable(GetComponent<GiharThrow>());
        Disable(GetComponent<PlayerDash>());
        Disable(GetComponent<PotionUser>());
        if (scriptsToDisable != null)
            foreach (MonoBehaviour script in scriptsToDisable)
                Disable(script);

        if (animator != null)
            animator.enabled = false;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        if (GetComponent<PlayerHitFeedback>() == null)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Color.gray);
            block.SetColor("_Color", Color.gray);
            foreach (Renderer body in PlayerBody.GetRenderers(transform))
                body.SetPropertyBlock(block);
        }
    }

    private static void Disable(Behaviour behaviour)
    {
        if (behaviour != null)
            behaviour.enabled = false;
    }

    private IEnumerator ShowScreen()
    {
        yield return new WaitForSecondsRealtime(screenDelay);

        screen = UIFactory.CreateCanvas("DeathScreen", 200);
        CanvasGroup group = screen.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        RectTransform root = UIFactory.Stretch("Background", screen.transform);
        UIFactory.Image(root, new Color(0f, 0f, 0f, 0.78f)).raycastTarget = true;
        UIFactory.Text(UIFactory.Rect("Message", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 70f), new Vector2(1200f, 140f)), message, 96f, new Color(0.82f, 0.16f, 0.14f, 1f),
            TextAlignmentOptions.Center, FontStyles.Bold);
        var button = UIFactory.Button(root, "BtnContinue", continueLabel, new Vector2(0.5f, 0.5f),
            new Vector2(0f, -90f), new Vector2(340f, 84f), Continue);

        UIFactory.EnsureEventSystem();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(button.gameObject);

        PauseState.Pause(this);
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeDuration));
            yield return null;
        }
        group.alpha = 1f;
    }

    private void Continue()
    {
        PauseState.Clear();
        if (SaveSystem.LoadIntoSession())
            SceneManager.LoadScene(SaveSystem.SavedScene);
        else
            SceneManager.LoadScene(gameObject.scene.name);
    }
}
