// ============================================================
// MapCard — ScriptableObject data map: nama, gambar preview, dan root map.
// Dipakai/dihubungkan ke: MapCardDisplay, MapSelection.
// Catatan: dibuat via menu Create > ScriptableObjects > MapCard.
// ============================================================
using UnityEngine;

[System.Serializable]
[CreateAssetMenu(fileName = "MapCard", menuName = "ScriptableObjects/MapCard")]
public class MapCard : ScriptableObject
{
    public string mapName;
    public Sprite mapSprite;
    public GameObject mapRoot; // root GameObject map di scene (opsional — buat nanti)
}
