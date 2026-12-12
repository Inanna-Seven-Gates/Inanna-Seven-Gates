using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>Grava o checkpoint ao entrar em uma fase (cenas cujo nome começa com P e um número).</summary>
public class GameLoader : MonoBehaviour
{
    [SerializeField] private string checkpointScenePattern = @"^P\d";

    private void Start()
    {
        string cena = gameObject.scene.name;
        if (Regex.IsMatch(cena, checkpointScenePattern))
            SaveSystem.SaveCheckpoint(cena);
    }
}
