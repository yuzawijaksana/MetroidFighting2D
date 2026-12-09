// ============================================================
// CardDisplay — Menampilkan nama dan gambar karakter dari sebuah CharacterCard
//               ke komponen Text dan Image pada prefab kartu UI.
// Dipakai/dihubungkan ke: CharacterCard (ScriptableObject), CharacterSelection
//               (spawn kartu & memanggil Refresh()), prefab kartu karakter di scene.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class CardDisplay : MonoBehaviour
{
    public CharacterCard characterCard;
    public Text characterNameText;
    public Image characterImage;

    void Start()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (characterCard != null)
        {
            characterNameText.text = characterCard.characterName;
            characterImage.sprite = characterCard.characterSprite;
        }
    }
}
