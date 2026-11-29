using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "GameJam/Menu Theme")]
public class GameUITheme : ScriptableObject
{
    public string gameTitle = "THE HOLLOW CROWN";
    public string firstScene = "Arjun_3";
    public TMP_FontAsset font;
    public Sprite background;
    public GameObject panelPrefab;
    public GameObject buttonPrefab;
    public GameObject sliderPrefab;
    public GameObject dropdownPrefab;
    public GameObject togglePrefab;
    public AudioClip menuMusic;
    public AudioClip forestMusic;
    public AudioClip iceMusic;
    public AudioClip fireMusic;
    public AudioClip menuHoverSfx, menuSelectSfx, gateTileSfx, arenaMusic;
}
