using System.Text.RegularExpressions;
using UnityEngine;
using Inanna.CameraSystem;

/// <summary>
/// Grava o checkpoint ao entrar em uma fase (cenas cujo nome começa com P e um número).
/// Se a fase foi recarregada a partir de um checkpoint do meio dela, leva a Inanna até lá em vez de gravar de novo.
/// </summary>
public class GameLoader : MonoBehaviour
{
    [SerializeField] private string checkpointScenePattern = @"^P\d";

    private bool resumed;

    private void Awake()
    {
        if (!SaveSystem.TryTakePendingSpawn(gameObject.scene.name, out Vector3 posicao)) return;
        resumed = true;
        CharacterController controller = GetComponent<CharacterController>();
        if (controller) controller.enabled = false;
        transform.position = posicao;
        if (controller) controller.enabled = true;
        Physics.SyncTransforms();
    }

    private void Start()
    {
        if (resumed)
        {
            foreach (IsometricCameraFollow follow in FindObjectsByType<IsometricCameraFollow>(FindObjectsSortMode.None))
                follow.SnapToTarget();
            return;
        }
        string cena = gameObject.scene.name;
        if (Regex.IsMatch(cena, checkpointScenePattern))
            SaveSystem.SaveCheckpoint(cena);
    }
}
