using UnityEngine;
using Inanna.Player;

public static class SaveSystem
{
    private const string ChaveCena = "save_cena";
    private const string ChaveX = "save_x";
    private const string ChaveY = "save_y";
    private const string ChaveZ = "save_z";
    private const string ChaveFrascos = "save_frascos";
    private const string ChaveRestos = "save_restos";

    public static bool HasSave()
    {
        return PlayerPrefs.HasKey(ChaveCena);
    }

    /// <summary>Salva cena, posição e as poções atuais (frascos e restos).</summary>
    public static void SaveGame(string cena, Vector3 posicao)
    {
        PlayerPrefs.SetString(ChaveCena, cena);
        PlayerPrefs.SetFloat(ChaveX, posicao.x);
        PlayerPrefs.SetFloat(ChaveY, posicao.y);
        PlayerPrefs.SetFloat(ChaveZ, posicao.z);
        PlayerPrefs.SetInt(ChaveFrascos, PlayerSession.Flasks);
        PlayerPrefs.SetInt(ChaveRestos, PlayerSession.Remnants);
        PlayerPrefs.Save();
    }

    public static string LoadScene()
    {
        return PlayerPrefs.GetString(ChaveCena);
    }

    public static Vector3 LoadPosition()
    {
        return new Vector3(
            PlayerPrefs.GetFloat(ChaveX),
            PlayerPrefs.GetFloat(ChaveY),
            PlayerPrefs.GetFloat(ChaveZ));
    }

    public static bool HasPotionData()
    {
        return PlayerPrefs.HasKey(ChaveFrascos) || PlayerPrefs.HasKey(ChaveRestos);
    }

    public static int LoadFlasks()
    {
        return PlayerPrefs.GetInt(ChaveFrascos, 0);
    }

    public static int LoadRemnants()
    {
        return PlayerPrefs.GetInt(ChaveRestos, 0);
    }

    /// <summary>Apaga só as chaves do save.</summary>
    public static void DeleteSave()
    {
        PlayerPrefs.DeleteKey(ChaveCena);
        PlayerPrefs.DeleteKey(ChaveX);
        PlayerPrefs.DeleteKey(ChaveY);
        PlayerPrefs.DeleteKey(ChaveZ);
        PlayerPrefs.DeleteKey(ChaveFrascos);
        PlayerPrefs.DeleteKey(ChaveRestos);
        PlayerPrefs.Save();
    }
}