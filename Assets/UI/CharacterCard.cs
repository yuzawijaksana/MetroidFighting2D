// ============================================================
// CharacterCard — ScriptableObject data karakter: nama, sprite, dan prefab karakter.
// Dipakai/dihubungkan ke: CardDisplay, CharacterSelection, GameStarter,
//               CharacterIngameGridUI/CellUI, VictoryScreenUI.
// Catatan: dibuat via menu Create > ScriptableObjects > CharacterCard (Bear, Bird, dll).
// ============================================================
using UnityEngine;

[System.Serializable]
[CreateAssetMenu(fileName = "CharacterCard", menuName = "ScriptableObjects/CharacterCard")]
public class CharacterCard : ScriptableObject
{
    public string characterName;
    public Sprite characterSprite;
    public GameObject characterPrefab;


}
