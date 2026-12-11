// ============================================================
// VictoryScreenUI — Layar kemenangan: menampilkan nama dan artwork pemenang, lalu
//               rematch (Enter) atau kembali ke CharacterSelection (Space).
// Dipakai/dihubungkan ke: GameStarter.Instance (hapus pemain/UI, Rematch, data terpilih),
//               CharacterSelection panel, CharacterCard (sprite pemenang).
// ============================================================
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class VictoryScreenUI : MonoBehaviour
{
    [SerializeField] private Text victoryLabel;
    [SerializeField] private Image artworkImage; // Assign ini di inspector
    [SerializeField] private GameObject characterSelection; // Referensikan GameObject-nya secara langsung

    private void Update()
    {
        if (!gameObject.activeSelf || Keyboard.current == null) return;

        // Rematch dengan Enter
        if (Keyboard.current.enterKey.wasPressedThisFrame)
        {
            OnRematch();
        }
        // Pilih karakter dengan Space
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            OnCharacterSelect();
        }
        // Mundur ke Main Menu dengan Escape
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            BackToMainMenu();
        }
    }

    // Esc -> langsung ke Main Menu (lewat panel MainMenu milik CharacterSelection)
    public void BackToMainMenu()
    {
        GameObject menuPanel = null;
        var cs = FindFirstObjectByType<CharacterSelection>(FindObjectsInactive.Include);
        if (cs != null) menuPanel = cs.mainMenuPanel;

        if (GameStarter.Instance != null) GameStarter.Instance.DeactivateAllMaps();
        gameObject.SetActive(false);
        if (menuPanel != null) menuPanel.SetActive(true);
        else Debug.LogWarning("[VictoryScreenUI] MainMenu panel tidak ditemukan.");
    }

    // Tampilkan nama dan artwork pemenang
    public void Show(string winnerName, CharacterCard winnerCard = null)
    {
        victoryLabel.text = winnerName + " wins!";
        if (artworkImage != null && winnerCard != null && winnerCard.characterSprite != null)
            artworkImage.sprite = winnerCard.characterSprite;

        // Hapus karakter dan UI dalam game
        if (GameStarter.Instance != null)
        {
            // Hancurkan semua pemain
            foreach (Transform child in GameStarter.Instance.playersParent.transform)
            {
                if (child != null)
                    Destroy(child.gameObject);
            }

            // Bersihkan UI dalam game
            if (GameStarter.Instance.ingameGridUI != null)
            {
                foreach (Transform child in GameStarter.Instance.ingameGridUI.transform)
                {
                    if (child != null)
                        Destroy(child.gameObject);
                }
                GameStarter.Instance.ingameGridUI.transform.parent.gameObject.SetActive(false);
            }
        }

        gameObject.SetActive(true);
    }

    private void OnRematch()
    {
        // Tambahkan kembali UI dalam game
        if (GameStarter.Instance != null)
        {
            if (GameStarter.Instance.ingameGridUI != null)
            {
                GameStarter.Instance.ingameGridUI.transform.parent.gameObject.SetActive(true);
            }
        }

        GameStarter.Instance.Rematch();
        gameObject.SetActive(false);
    }

    private void OnCharacterSelect()
    {
        // Aktifkan CharacterSelection jika di-assign
        if (characterSelection != null)
        {
            characterSelection.SetActive(true);
        }

        // Bersihkan referensi di GameStarter
        if (GameStarter.Instance != null)
        {
            GameStarter.Instance.selectedPlayer1Card = null;
            GameStarter.Instance.selectedPlayer2Card = null;
            GameStarter.Instance.selectedPlayer1Prefab = null;
            GameStarter.Instance.selectedPlayer2Prefab = null;
        }

        gameObject.SetActive(false);
    }
}