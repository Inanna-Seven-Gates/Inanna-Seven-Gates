using UnityEngine;
using Inanna.Player;

/// <summary>
/// Checkpoint único: gravado no início de cada fase com a cena, os me's restantes e as poções.
/// Antes das lutas com o Neti ele é regravado com a posição da Inanna, para ela voltar direto à luta.
/// A vida não é salva, porque toda fase começa com a vida cheia.
/// </summary>
public static class SaveSystem
{
    private const string ChaveCena = "save_cena";
    private const string ChaveFrascos = "save_frascos";
    private const string ChaveRestos = "save_restos";
    private const string ChaveMes = "save_mes";
    private const string ChaveTemPosicao = "save_tem_posicao";
    private const string ChavePosX = "save_pos_x";
    private const string ChavePosY = "save_pos_y";
    private const string ChavePosZ = "save_pos_z";
    private static readonly string[] ChavesAntigas = { "save_x", "save_y", "save_z" };

    public static bool HasSave() => PlayerPrefs.HasKey(ChaveCena) && !string.IsNullOrEmpty(SavedScene);
    public static string SavedScene => PlayerPrefs.GetString(ChaveCena);

    private static string pendingSpawnScene;
    private static Vector3 pendingSpawn;

    public static void SaveCheckpoint(string cena) => Save(cena, null);

    /// <summary>Checkpoint no meio da fase: ao continuar, a Inanna reaparece em <paramref name="posicao"/>.</summary>
    public static void SaveCheckpoint(string cena, Vector3 posicao) => Save(cena, posicao);

    /// <summary>Entrega (uma vez) a posição do checkpoint se a cena carregada for a do save.</summary>
    public static bool TryTakePendingSpawn(string cena, out Vector3 posicao)
    {
        posicao = pendingSpawn;
        if (pendingSpawnScene == null || pendingSpawnScene != cena) return false;
        pendingSpawnScene = null;
        return true;
    }

    private static void Save(string cena, Vector3? posicao)
    {
        PlayerPrefs.SetString(ChaveCena, cena);
        PlayerPrefs.SetInt(ChaveFrascos, PlayerSession.Flasks);
        PlayerPrefs.SetInt(ChaveRestos, PlayerSession.Remnants);
        PlayerPrefs.SetInt(ChaveMes, PlayerSession.RemainingMesMask);
        PlayerPrefs.SetInt(ChaveTemPosicao, posicao.HasValue ? 1 : 0);
        if (posicao.HasValue)
        {
            PlayerPrefs.SetFloat(ChavePosX, posicao.Value.x);
            PlayerPrefs.SetFloat(ChavePosY, posicao.Value.y);
            PlayerPrefs.SetFloat(ChavePosZ, posicao.Value.z);
        }
        foreach (string chave in ChavesAntigas) PlayerPrefs.DeleteKey(chave);
        PlayerPrefs.Save();
    }

    /// <summary>Restaura em PlayerSession o estado do checkpoint. Retorna false se não houver save.</summary>
    public static bool LoadIntoSession()
    {
        if (!HasSave()) return false;
        PlayerSession.Reset();
        PlayerSession.InitializeMes(PlayerPrefs.GetInt(ChaveMes, PlayerSession.AllMesMask));
        PlayerSession.Flasks = PlayerPrefs.GetInt(ChaveFrascos, 0);
        PlayerSession.Remnants = PlayerPrefs.GetInt(ChaveRestos, 0);
        PlayerSession.Selected = PotionType.None;
        PlayerSession.Initialized = true;
        pendingSpawnScene = null;
        if (PlayerPrefs.GetInt(ChaveTemPosicao, 0) == 1)
        {
            pendingSpawnScene = SavedScene;
            pendingSpawn = new Vector3(PlayerPrefs.GetFloat(ChavePosX), PlayerPrefs.GetFloat(ChavePosY),
                PlayerPrefs.GetFloat(ChavePosZ));
        }
        return true;
    }

    public static void DeleteSave()
    {
        PlayerPrefs.DeleteKey(ChaveCena);
        PlayerPrefs.DeleteKey(ChaveFrascos);
        PlayerPrefs.DeleteKey(ChaveRestos);
        PlayerPrefs.DeleteKey(ChaveMes);
        PlayerPrefs.DeleteKey(ChaveTemPosicao);
        PlayerPrefs.DeleteKey(ChavePosX);
        PlayerPrefs.DeleteKey(ChavePosY);
        PlayerPrefs.DeleteKey(ChavePosZ);
        pendingSpawnScene = null;
        foreach (string chave in ChavesAntigas) PlayerPrefs.DeleteKey(chave);
        PlayerPrefs.Save();
    }
}
