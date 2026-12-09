// ============================================================
// CharacterSelection — Layar pemilihan karakter dua pemain: navigasi kartu (A/D dan
//               panah), konfirmasi (Space/Numpad0), lalu mulai pertandingan (Enter).
// Dipakai/dihubungkan ke: MainMenu panel/grid, GameStarter (data terpilih + StartGame),
//               CardDisplay, CharacterIngameGridUI, Keyboard (Input System langsung).
// Catatan: alur scene MainMenu -> CharacterSelection -> gameplay -> VictoryScreen.
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class CharacterSelection : MonoBehaviour
{
    public List<CharacterCard> characterCards;
    public GameObject characterCardPrefab;
    public GameObject player1Indicator;
    public GameObject player2Indicator;
    public GameObject mainMenuPanel; // Assign GameObject panel MainMenu Anda
    public GameObject mainMenuGrid; // Assign GameObject grid MainMenu Anda
    public GameObject characterSelectionPanel; // (opsional, jika diperlukan)
    public GameObject countdownTextObject; // Assign UI Text untuk countdown (opsional)
    public GameStarter gameStarter; // Assign ini di inspector
    public GameObject readyIndicator; // Assign di inspector, ditampilkan saat kedua pemain siap

    [Header("Join UI (Assign di Inspector)")]
    [Tooltip("Teks status pemain 1 (mis. 'P1: TEKAN TOMBOL' -> 'P1 SIAP!').")]
    [SerializeField] private Text player1JoinText;
    [Tooltip("Teks status pemain 2 (mis. 'P2: TEKAN TOMBOL' -> 'P2 SIAP!').")]
    [SerializeField] private Text player2JoinText;
    [Tooltip("Teks bantuan cara konfirmasi (mis. 'P1: A/D + Space | P2: Panah + Numpad0').")]
    [SerializeField] private Text joinHintText;

    [Header("Debug Binding Inspector (OnGUI)")]
    [Tooltip("Tampilkan tabel binding di layar (Game view) saat Play.")]
    public bool showBindingDebugGUI = true;

    private GameInputs uiInputs;
    private int player1Index = 0;
    private int player2Index = 0;
    private bool player1Confirmed = false;
    private bool player2Confirmed = false;

    // Debounce navigasi (keyboard/stick sama-sama menghasilkan nilai kontinu)
    private float navCooldown = 0.25f;
    private float player1NavTimer = 0f;
    private float player2NavTimer = 0f;

    // Gamepad yang di-bind tiap pemain (-1 = keyboard)
    private int player1GamepadId = -1;
    private int player2GamepadId = -1;

    // Slot keyboard tiap pemain: 0 = WASD/Space, 1 = Arrow/Numpad0 (di-set via ApplyBinding)
    private int player1KeyboardSlot = 0;
    private int player2KeyboardSlot = 1;

    // Data karakter terpilih untuk memulai pertandingan.
    private GameObject selectedPlayer1Prefab;
    private GameObject selectedPlayer2Prefab;
    private List<GameObject> spawnedCards = new List<GameObject>();
    private Vector2 player1TargetAnchoredPos;
    private Vector2 player2TargetAnchoredPos;
    public float indicatorMoveSpeed = 10f;

    // Start dipanggil sekali sebelum eksekusi pertama Update setelah MonoBehaviour dibuat
    void Start()
    {
        foreach (CharacterCard card in characterCards)
        {
            spawnCharacterCard(card);
        }
        // Pastikan indikator di-parent-kan ke grid (transform ini)
        if (player1Indicator != null)
        {
            player1Indicator.transform.SetParent(transform, false);
            player1Indicator.transform.SetSiblingIndex(0); // Teratas hierarki (di belakang konten grid)
        }
        if (player2Indicator != null)
        {
            player2Indicator.transform.SetParent(transform, false);
            player2Indicator.transform.SetAsLastSibling(); // Terbawah hierarki (di atas konten grid)
        }

        // Set teks status join awal
        UpdateJoinTexts();

        StartCoroutine(MoveIndicatorsNextFrame());
    }

    void OnEnable()
    {
        // Bersihkan data GameStarter saat CharacterSelection diakses
        if (gameStarter != null)
        {
            gameStarter.ClearGameState();
        }
        ResetSelection(); // Reset state pilihan lokal

        // Aktifkan map UI untuk navigasi selection (keyboard + gamepad)
        if (uiInputs == null) uiInputs = new GameInputs();
        uiInputs.UI.Enable();
    }

    void OnDisable()
    {
        if (uiInputs != null) uiInputs.UI.Disable();
    }

    private System.Collections.IEnumerator MoveIndicatorsNextFrame()
    {
        yield return new WaitForEndOfFrame();
        HighlightSelections();
        // Langsung set indikator ke anchored position yang benar saat mulai
        if (player1Indicator != null)
            player1Indicator.GetComponent<RectTransform>().anchoredPosition = player1TargetAnchoredPos;
        if (player2Indicator != null)
            player2Indicator.GetComponent<RectTransform>().anchoredPosition = player2TargetAnchoredPos;
    }

    void Update()
    {
        if (uiInputs == null) return;

        // Fase pilih karakter (binding dilakukan oleh ControlBindCanvas sebelum panel ini aktif)
        HandleCharacterSelectPhase();

        // Gerakkan indikator secara halus (anchoredPosition)
        if (player1Indicator != null)
        {
            var rect = player1Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = Vector2.Lerp(
                rect.anchoredPosition,
                player1TargetAnchoredPos,
                Time.deltaTime * indicatorMoveSpeed
            );
        }
        if (player2Indicator != null)
        {
            var rect = player2Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = Vector2.Lerp(
                rect.anchoredPosition,
                player2TargetAnchoredPos,
                Time.deltaTime * indicatorMoveSpeed
            );
        }

        // Tampilkan/sembunyikan indikator siap berdasarkan konfirmasi kedua pemain
        if (readyIndicator != null)
            readyIndicator.SetActive(player1Confirmed && player2Confirmed);
    }

    // Terima hasil binding device dari ControlBindCanvas.
    public void ApplyBinding(int p1GamepadId, int p1KeyboardSlot, int p2GamepadId, int p2KeyboardSlot)
    {
        this.player1GamepadId = p1GamepadId;
        this.player1KeyboardSlot = p1KeyboardSlot;
        this.player2GamepadId = p2GamepadId;
        this.player2KeyboardSlot = p2KeyboardSlot;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== CharacterSelection — Binding diterima dari ControlBindCanvas ===");
        sb.AppendLine("+---------+----------------------+---------------------------+");
        sb.AppendLine("| Pemain  | Device               | gamepadId / keyboardSlot  |");
        sb.AppendLine("+---------+----------------------+---------------------------+");
        sb.AppendLine($"| P1      | {(p1GamepadId >= 0 ? "Gamepad" : "Keyboard"),-20} | {(p1GamepadId >= 0 ? $"gamepadId={p1GamepadId}" : $"keyboardSlot={p1KeyboardSlot}"),-25} |");
        sb.AppendLine($"| P2      | {(p2GamepadId >= 0 ? "Gamepad" : "Keyboard"),-20} | {(p2GamepadId >= 0 ? $"gamepadId={p2GamepadId}" : $"keyboardSlot={p2KeyboardSlot}"),-25} |");
        sb.AppendLine("+---------+----------------------+---------------------------+");
        Debug.Log(sb.ToString());
    }

    // Tabel binding di layar (OnGUI) — live saat layar selection aktif.
    private void OnGUI()
    {
        if (!showBindingDebugGUI || !Application.isPlaying) return;
        if (characterSelectionPanel != null && !characterSelectionPanel.activeSelf) return;

        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontSize = 12;

        float x = 10f, y = 140f, w = 520f;
        GUI.Box(new Rect(x, y, w, 100f), "");

        GUI.Label(new Rect(x + 10, y + 8, w - 20, 20), "=== CharacterSelection — Binding & Pilihan (live) ===", label);

        string p1Device = player1GamepadId >= 0 ? $"Gamepad#{player1GamepadId}" : $"Keyboard slot {player1KeyboardSlot}";
        string p2Device = player2GamepadId >= 0 ? $"Gamepad#{player2GamepadId}" : $"Keyboard slot {player2KeyboardSlot}";
        string p1Card = (player1Index >= 0 && player1Index < characterCards.Count && characterCards[player1Index] != null) ? characterCards[player1Index].name : "-";
        string p2Card = (player2Index >= 0 && player2Index < characterCards.Count && characterCards[player2Index] != null) ? characterCards[player2Index].name : "-";

        GUI.Label(new Rect(x + 10, y + 30, 250, 20), $"P1: {p1Device} [{(player1Confirmed ? "SIAP" : "-")}]", label);
        GUI.Label(new Rect(x + 10, y + 50, 250, 20), $"P2: {p2Device} [{(player2Confirmed ? "SIAP" : "-")}]", label);
        GUI.Label(new Rect(x + 260, y + 30, 250, 20), $"P1 pilih: {p1Card}", label);
        GUI.Label(new Rect(x + 260, y + 50, 250, 20), $"P2 pilih: {p2Card}", label);
        GUI.Label(new Rect(x + 10, y + 70, w - 20, 20), $"Indeks: P1={player1Index}, P2={player2Index} dari {characterCards.Count} kartu", label);
    }

    // ===== FASE: PILIH KARAKTER =====
    private void HandleCharacterSelectPhase()
    {
        // Timer debounce navigasi
        player1NavTimer -= Time.unscaledDeltaTime;
        player2NavTimer -= Time.unscaledDeltaTime;

        // ===== Input P1 (navigasi terkunci setelah konfirmasi) =====
        UpdatePlayerInput(
            playerIndex: 0,
            gamepadId: player1GamepadId,
            keyboardSlot: player1KeyboardSlot,
            navTimer: ref player1NavTimer,
            allowNavigate: !player1Confirmed, // Kunci navigasi saat sudah siap
            onNavigate: (dir) =>
            {
                player1Index = Mathf.Clamp(player1Index + dir, 0, characterCards.Count - 1);
                HighlightSelections();
            },
            onConfirm: TogglePlayer1Confirm,
            onCancel: () =>
            {
                if (player1Confirmed)
                {
                    player1Confirmed = false;
                    gameStarter.selectedPlayer1Card = null;
                    gameStarter.selectedPlayer1Prefab = null;
                    HighlightSelections();
                    UpdateJoinTexts();
                }
            });

        // ===== Input P2 (navigasi terkunci setelah konfirmasi) =====
        UpdatePlayerInput(
            playerIndex: 1,
            gamepadId: player2GamepadId,
            keyboardSlot: player2KeyboardSlot,
            navTimer: ref player2NavTimer,
            allowNavigate: !player2Confirmed, // Kunci navigasi saat sudah siap
            onNavigate: (dir) =>
            {
                player2Index = Mathf.Clamp(player2Index + dir, 0, characterCards.Count - 1);
                HighlightSelections();
            },
            onConfirm: TogglePlayer2Confirm,
            onCancel: () =>
            {
                if (player2Confirmed)
                {
                    player2Confirmed = false;
                    gameStarter.selectedPlayer2Card = null;
                    gameStarter.selectedPlayer2Prefab = null;
                    HighlightSelections();
                    UpdateJoinTexts();
                }
            });

        // Kembali ke menu utama (Escape / tombol B gamepad)
        if (uiInputs.UI.Cancel.WasPressedThisFrame())
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (mainMenuGrid != null) mainMenuGrid.SetActive(true);
            if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
        }

        // Mulai game jika keduanya konfirmasi + Start (Enter / NumpadEnter / Start gamepad)
        if (player1Confirmed && player2Confirmed && uiInputs.UI.StartMatch.WasPressedThisFrame())
        {
            if (gameStarter != null)
            {
                // Forward hasil binding device (dari ControlBindCanvas) ke GameStarter
                gameStarter.SetPlayerBinding(
                    player1GamepadId,
                    player1GamepadId >= 0 ? -1 : player1KeyboardSlot,
                    player2GamepadId,
                    player2GamepadId >= 0 ? -1 : player2KeyboardSlot);

                // Log tabel: semua data yang dikirim ke GameStarter saat mulai
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("=== CharacterSelection — StartGame: data dikirim ke GameStarter ===");
                sb.AppendLine("+---------+----------------------+--------------------------+---------------------------+");
                sb.AppendLine("| Pemain  | Device               | Karakter                 | Status Konfirmasi         |");
                sb.AppendLine("+---------+----------------------+--------------------------+---------------------------+");
                sb.AppendLine($"| P1      | {(player1GamepadId >= 0 ? $"Gamepad#{player1GamepadId}" : "Keyboard (K1)"),-20} | {(characterCards[player1Index] != null ? characterCards[player1Index].name : "-"),-24} | {(player1Confirmed ? "SIAP" : "-"),-25} |");
                sb.AppendLine($"| P2      | {(player2GamepadId >= 0 ? $"Gamepad#{player2GamepadId}" : "Keyboard (K2)"),-20} | {(characterCards[player2Index] != null ? characterCards[player2Index].name : "-"),-24} | {(player2Confirmed ? "SIAP" : "-"),-25} |");
                sb.AppendLine("+---------+----------------------+--------------------------+---------------------------+");
                Debug.Log(sb.ToString());

                gameStarter.selectedPlayer1Prefab = selectedPlayer1Prefab;
                gameStarter.selectedPlayer2Prefab = selectedPlayer2Prefab;

                gameStarter.SetSelectedData(
                    new List<GameObject> { selectedPlayer1Prefab, selectedPlayer2Prefab },
                    new List<string> { "Player 1", "Player 2" },
                    new List<CharacterCard> { characterCards[player1Index], characterCards[player2Index] }
                );

                gameStarter.StartGame();
            }
            if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        }
    }

    // Menangani input satu pemain dari keyboard slot-nya ATAU gamepad yang sudah dia klaim.
    // Pemain boleh switch: begitu gamepad dipencet & belum diklaim, gamepad jadi miliknya.
    // Menangani input satu pemain saat fase pilih karakter.
    // Sumber input: gamepad yang di-bind, atau keyboard slot (0 = WASD, 1 = Arrow).
    // allowNavigate = false mengunci navigasi (mis. pemain sudah konfirmasi).
    private void UpdatePlayerInput(
        int playerIndex,
        int gamepadId,
        int keyboardSlot,
        ref float navTimer,
        bool allowNavigate,
        System.Action<int> onNavigate,
        System.Action onConfirm,
        System.Action onCancel)
    {
        float navX = 0f;
        bool confirmPressed = false;
        bool cancelPressed = false;

        if (gamepadId < 0)
        {
            // Keyboard slot: 0 = WASD/Space (P1 style), 1 = Arrow/Numpad0 (P2 style)
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (keyboardSlot == 0)
                {
                    if (kb.aKey.wasPressedThisFrame) navX = -1f;
                    else if (kb.dKey.wasPressedThisFrame) navX = 1f;
                    confirmPressed = kb.spaceKey.wasPressedThisFrame;
                }
                else
                {
                    if (kb.leftArrowKey.wasPressedThisFrame) navX = -1f;
                    else if (kb.rightArrowKey.wasPressedThisFrame) navX = 1f;
                    confirmPressed = kb.numpad0Key.wasPressedThisFrame;
                }
                cancelPressed = kb.escapeKey.wasPressedThisFrame;
            }
        }
        else
        {
            // Gamepad yang di-bind pemain ini: navigasi stick/dpad, konfirmasi A, batal B
            Gamepad mine = GetGamepadById(gamepadId);
            if (mine != null)
            {
                float dpadX = 0f;
                if (mine.dpad.left.isPressed) dpadX = -1f;
                else if (mine.dpad.right.isPressed) dpadX = 1f;
                float stickX = mine.leftStick.x.ReadValue();
                navX = Mathf.Abs(stickX) > Mathf.Abs(dpadX) ? stickX : dpadX;
                confirmPressed = mine.buttonSouth.wasPressedThisFrame;
                cancelPressed = mine.buttonEast.wasPressedThisFrame;
            }
        }

        // Navigasi horizontal dengan debounce — terkunci kalau tidak diizinkan (sudah konfirmasi)
        if (allowNavigate && navTimer <= 0f && Mathf.Abs(navX) > 0.5f)
        {
            onNavigate(navX > 0f ? 1 : -1);
            navTimer = navCooldown;
        }

        if (confirmPressed) onConfirm();
        if (cancelPressed) onCancel();
    }

    private void TogglePlayer1Confirm()
    {
        if (!player1Confirmed)
        {
            player1Confirmed = true;
            selectedPlayer1Prefab = characterCards[player1Index].characterPrefab;
            if (gameStarter != null)
            {
                gameStarter.selectedPlayer1Card = characterCards[player1Index];
                gameStarter.selectedPlayer1Prefab = selectedPlayer1Prefab;
                gameStarter.ApplySelectedCardVisuals();
            }
        }
        else
        {
            player1Confirmed = false;
            if (gameStarter != null)
            {
                gameStarter.selectedPlayer1Card = null;
                gameStarter.selectedPlayer1Prefab = null;
            }
        }
        HighlightSelections();
        UpdateJoinTexts();
    }

    private void TogglePlayer2Confirm()
    {
        if (!player2Confirmed)
        {
            player2Confirmed = true;
            selectedPlayer2Prefab = characterCards[player2Index].characterPrefab;
            if (gameStarter != null)
            {
                gameStarter.selectedPlayer2Card = characterCards[player2Index];
                gameStarter.selectedPlayer2Prefab = selectedPlayer2Prefab;
                gameStarter.ApplySelectedCardVisuals();
            }
        }
        else
        {
            player2Confirmed = false;
            if (gameStarter != null)
            {
                gameStarter.selectedPlayer2Card = null;
                gameStarter.selectedPlayer2Prefab = null;
            }
        }
        HighlightSelections();
        UpdateJoinTexts();
    }

    private Gamepad GetGamepadById(int deviceId)
    {
        foreach (var gp in Gamepad.all)
        {
            if (gp.deviceId == deviceId) return gp;
        }
        return null;
    }

    // Deskripsi device yang di-bind pemain: "[Xbox Controller] Stick/Dpad + A" atau "Keyboard (WASD): A/D + Space"
    private string GetDeviceControlHint(int playerIndex)
    {
        if (playerIndex == 0)
        {
            if (player1GamepadId >= 0)
            {
                Gamepad gp = GetGamepadById(player1GamepadId);
                return gp != null ? $"[{gp.displayName}] Stick/Dpad + A" : "[Gamepad] Stick/Dpad + A";
            }
            return player1KeyboardSlot == 0 ? "Keyboard: A/D + Space" : "Keyboard: Panah + Numpad0";
        }
        else
        {
            if (player2GamepadId >= 0)
            {
                Gamepad gp = GetGamepadById(player2GamepadId);
                return gp != null ? $"[{gp.displayName}] Stick/Dpad + A" : "[Gamepad] Stick/Dpad + A";
            }
            return player2KeyboardSlot == 0 ? "Keyboard: A/D + Space" : "Keyboard: Panah + Numpad0";
        }
    }

    // Perbarui teks status join: menampilkan device yang di-bind + status siap.
    private void UpdateJoinTexts()
    {
        if (player1JoinText != null)
        {
            string p1Controls = GetDeviceControlHint(0);
            player1JoinText.text = player1Confirmed ? "P1 SIAP!" : $"P1: {p1Controls}";
            player1JoinText.fontStyle = player1Confirmed ? FontStyle.Bold : FontStyle.Normal;
            player1JoinText.color = player1Confirmed ? Color.green : Color.black;
        }
        if (player2JoinText != null)
        {
            string p2Controls = GetDeviceControlHint(1);
            player2JoinText.text = player2Confirmed ? "P2 SIAP!" : $"P2: {p2Controls}";
            player2JoinText.fontStyle = player2Confirmed ? FontStyle.Bold : FontStyle.Normal;
            player2JoinText.color = player2Confirmed ? Color.green : Color.black;
        }
        if (joinHintText != null)
        {
            // Petunjuk umum: siapa pakai apa + instruksi mulai
            string startHint = (player1Confirmed && player2Confirmed) ? "  Tekan ENTER untuk mulai!" : "";
            string hint = $"P1: {GetDeviceControlHint(0)}  |  P2: {GetDeviceControlHint(1)}{startHint}";
            joinHintText.text = hint;
            joinHintText.color = Color.black;
        }
    }

    private void spawnCharacterCard(CharacterCard card)
    {
        GameObject characterCard = Instantiate(characterCardPrefab, transform);
        spawnedCards.Add(characterCard);

        Transform nameTransform = characterCard.transform.Find("Name");
        Transform artworkTransform = characterCard.transform.Find("Mask/Artwork");

        if (nameTransform == null)
        {
            Debug.LogError("Name child not found on characterCardPrefab.");
            return;
        }
        if (artworkTransform == null)
        {
            Debug.LogError("Artwork child not found on characterCardPrefab.");
            return;
        }

        Text characterName = nameTransform.GetComponent<Text>();
        Image artwork = artworkTransform.GetComponent<Image>();

        if (characterName == null)
        {
            Debug.LogError("Text component not found on Name child.");
            return;
        }
        if (artwork == null)
        {
            Debug.LogError("Image component not found on Artwork child.");
            return;
        }

        characterName.text = card.characterName;
        artwork.sprite = card.characterSprite; // Pastikan sprite sudah di-assign

        // Set properti characterCard pada CardDisplay
        CardDisplay display = characterCard.GetComponent<CardDisplay>();
        if (display != null)
        {
            display.characterCard = card;
            display.Refresh(); // Refresh tampilan kartu agar sprite diperbarui
        }
    }

    private void HighlightSelections()
    {
        // Set anchored position tujuan untuk pergerakan halus
        if (player1Indicator != null && player1Index >= 0 && player1Index < spawnedCards.Count)
        {
            var cardRect = spawnedCards[player1Index].GetComponent<RectTransform>();
            player1TargetAnchoredPos = cardRect.anchoredPosition + new Vector2(0, 70); // Di atas kartu
        }
        if (player2Indicator != null && player2Index >= 0 && player2Index < spawnedCards.Count)
        {
            var cardRect = spawnedCards[player2Index].GetComponent<RectTransform>();
            player2TargetAnchoredPos = cardRect.anchoredPosition + new Vector2(0, -70); // Di bawah kartu
        }

        // Tebalkan teks label indikator (bukan panahnya) saat terkunci
        var p1Label = player1Indicator != null ? player1Indicator.transform.Find("Label")?.GetComponent<Text>() : null;
        if (p1Label != null)
            p1Label.fontStyle = player1Confirmed ? FontStyle.Bold : FontStyle.Normal;

        var p2Label = player2Indicator != null ? player2Indicator.transform.Find("Label")?.GetComponent<Text>() : null;
        if (p2Label != null)
            p2Label.fontStyle = player2Confirmed ? FontStyle.Bold : FontStyle.Normal;
    }

    public void ResetSelection()
    {
        // Reset indeks pilihan dan status konfirmasi
        player1Index = 0;
        player2Index = 0;
        player1Confirmed = false;
        player2Confirmed = false;
        selectedPlayer1Prefab = null;
        selectedPlayer2Prefab = null;

        // Reset indikator ke posisi awal
        HighlightSelections();
        if (player1Indicator != null)
        {
            var rect = player1Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = player1TargetAnchoredPos;
        }
        if (player2Indicator != null)
        {
            var rect = player2Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = player2TargetAnchoredPos;
        }

        // Hapus semua GameObject pemain dari playersParent
        if (gameStarter.playersParent != null)
        {
            foreach (Transform child in gameStarter.playersParent.transform)
            {
                Destroy(child.gameObject);
            }
        }

        // Hapus semua child dari grid IngameUI
        if (gameStarter.ingameGridUI != null)
        {
            Transform gridTransform = gameStarter.ingameGridUI.transform;
            foreach (Transform child in gridTransform)
            {
                Destroy(child.gameObject);
            }
        }
    }

    public void ResetEverything()
    {
        // Reset indeks pilihan dan status konfirmasi
        player1Index = 0;
        player2Index = 0;
        player1Confirmed = false;
        player2Confirmed = false;
        selectedPlayer1Prefab = null;
        selectedPlayer2Prefab = null;

        // Reset indikator ke posisi awal
        HighlightSelections();
        if (player1Indicator != null)
        {
            var rect = player1Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = player1TargetAnchoredPos;
        }
        if (player2Indicator != null)
        {
            var rect = player2Indicator.GetComponent<RectTransform>();
            rect.anchoredPosition = player2TargetAnchoredPos;
        }

        // Hapus semua GameObject pemain dari playersParent
        if (gameStarter.playersParent != null)
        {
            foreach (Transform child in gameStarter.playersParent.transform)
            {
                Destroy(child.gameObject);
            }
        }

        // Hapus semua child dari grid IngameUI
        if (gameStarter.ingameGridUI != null)
        {
            Transform gridTransform = gameStarter.ingameGridUI.transform;
            foreach (Transform child in gridTransform)
            {
                Destroy(child.gameObject);
            }
        }

        // Bersihkan riwayat di GameStarter
        gameStarter.ClearGameState();
    }
}
