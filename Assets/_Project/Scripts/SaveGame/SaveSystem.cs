using UnityEngine;
using Inanna.Player;

/// <summary>
/// Checkpoint único: gravado no início de cada fase com a cena, os me's restantes e as poções.
/// A vida não é salva, porque toda fase começa com a vida cheia.
/// </summary>
public static class SaveSystem
{
    private const string ChaveCena = "save_cena";
    private const string ChaveFrascos = "save_frascos";
    private const string ChaveRestos = "save_restos";
    private const string ChaveMes = "save_mes";
    private static readonly string[] ChavesAntigas = { "save_x", "save_y", "save_z" };

    public static bool HasSave() => PlayerPrefs.HasKey(ChaveCena) && !string.IsNullOrEmpty(SavedScene);
    public static string SavedScene => PlayerPrefs.GetString(ChaveCena);

    public static void SaveCheckpoint(string cena)
    {
        PlayerPrefs.SetString(ChaveCena, cena);
        PlayerPrefs.SetInt(ChaveFrascos, PlayerSession.Flasks);
        PlayerPrefs.SetInt(ChaveRestos, PlayerSession.Remnants);
        PlayerPrefs.SetInt(ChaveMes, PlayerSession.RemainingMesMask);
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
        return true;
    }

    public static void DeleteSave()
    {
        PlayerPrefs.DeleteKey(ChaveCena);
        PlayerPrefs.DeleteKey(ChaveFrascos);
        PlayerPrefs.DeleteKey(ChaveRestos);
        PlayerPrefs.DeleteKey(ChaveMes);
        foreach (string chave in ChavesAntigas) PlayerPrefs.DeleteKey(chave);
        PlayerPrefs.Save();
    }
}
