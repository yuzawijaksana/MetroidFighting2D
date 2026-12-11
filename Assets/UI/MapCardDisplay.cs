// ============================================================
// MapCardDisplay — Menampilkan nama dan gambar map dari sebuah MapCard
//               ke komponen Text dan Image pada prefab kartu UI.
// Dipakai/dihubungkan ke: MapCard (ScriptableObject), MapSelection
//               (spawn kartu & memanggil Refresh()), prefab kartu map di scene.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class MapCardDisplay : MonoBehaviour
{
    public MapCard mapCard;
    public Text mapNameText;
    public Image mapImage;

    void Start()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (mapCard != null)
        {
            if (mapNameText != null) mapNameText.text = mapCard.mapName;
            if (mapImage != null) mapImage.sprite = mapCard.mapSprite;
        }
    }
}
