using UnityEngine;
using UnityEngine.InputSystem;
public class GameLoader : MonoBehaviour
{
    [SerializeField] private Transform player; 

    private void Start()
    {
        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) player = go.transform;
        }

        if (player == null)
        {
            Debug.LogWarning("GameLoader: Player (tag Player) não encontrado.", this);
            return;
        }

        if (SaveSystem.HasSave() && SaveSystem.LoadScene() == gameObject.scene.name)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false; 

            player.position = SaveSystem.LoadPosition();

            if (cc != null) cc.enabled = true;
        }
    }

    public void SaveGame()
    {
        if (player == null) return;
        SaveSystem.SaveGame(gameObject.scene.name, player.position);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f5Key.wasPressedThisFrame) SaveGame();
    }
}