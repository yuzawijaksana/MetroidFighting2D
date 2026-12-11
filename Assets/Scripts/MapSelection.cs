// ============================================================
// MapSelection — SALINAN CharacterSelection dengan sumber data beda:
// characterCards -> mapGroups (group map: nama + ikon + variants utk siklus jatuh),
// characterCardPrefab -> mapCardPrefab (MapCard.prefab).
// Alur sama persis: kartu di-spawn saat Start dari prefab + data MapCard,
// navigasi per pemain (A/D + Space | Panah + Numpad0 | gamepad), konfirmasi
// per pemain (tekan lagi = batal), kedua SIAP → Enter/Start → kirim pilihan
// map ke GameStarter (SetSelectedMapGroup) → StartGame.
// Cancel (Esc / B gamepad) -> balik ke layar CharacterSelection.
// Tidak bergantung pada MapsController — yang megang per-map-an script ini.
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MapSelection : MonoBehaviour
{
    [System.Serializable]
    public class MapVariant
    {
        [Tooltip("Root GameObject map di scene (biarkan nonaktif — script yang menyalakan).")]
        public GameObject mapRoot;
        [Tooltip("Collider2D batas kamera variant ini (mis. CompositeCollider2D tilemap).")]
        public Collider2D cameraBounds;
        public Vector3 player1Spawn = new Vector3(-3f, 2f, 0f);
        public Vector3 player2Spawn = new Vector3(3f, 2f, 0f);
    }

    [System.Serializable]
    public class MapGroup
    {
        [Tooltip("Nama group — tampil sebagai nama kartu di map selection.")]
        public string groupName;
        [Tooltip("Preview gambar kartu (opsional).")]
        public Sprite groupIcon;
        [Tooltip("Versi-versi map dalam group ini. Pemain jatuh = pindah ke variant berikutnya (cycle).")]
        public List<MapVariant> variants = new List<MapVariant>();
    }

    [Header("Group map (1 group = 1 kartu) — urutan = urutan kartu")]
    public List<MapGroup> mapGroups;
    public GameObject mapCardPrefab; // template tampilan kartu (child Name + Mask/Artwork)
    [Tooltip("OPSI B: kartu yang SUDAH ditaruh manual di grid (tanpa spawn). Dipakai kalau Map Card Prefab kosong.")]
    public GameObject player1Indicator;
    public GameObject player2Indicator;
    public GameObject characterSelectionPanel; // layar karakter — dibuka lagi saat Cancel
    [Tooltip("Panel/canvas ROOT layar map — ditutup saat match mulai, dibuka saat layar tampil. " +
             "Kosong = pakai objek tempat script nempel.")]
    public GameObject mapSelectionPanel;
    public GameStarter gameStarter; // SetPlayerBinding + SetSelectedMapGroup + StartGame
    public GameObject readyIndicator; // ditampilkan saat kedua pemain siap (opsional)

    [Header("Debug Binding Inspector (OnGUI)")]
    public bool showBindingDebugGUI = true;
    public float indicatorMoveSpeed = 10f;
    [Tooltip("Jarak indikator dari TEPI kartu (unit). Indikator selalu di atas kartu.")]
    [SerializeField] private float indicatorEdgeMargin = 20f;

    private GameInputs uiInputs;
    private int player1Index = 0;
    private int player2Index = 0;
    private bool player1Confirmed = false;
    private bool player2Confirmed = false;

    // Debounce navigasi (sama dengan CharacterSelection)
    private float navCooldown = 0.25f;
    private bool gachaRunning; // roulette 2 pilihan lagi jalan (input dikunci)
    private float player1NavTimer = 0f;
    private float player2NavTimer = 0f;

    // Gamepad yang di-bind tiap pemain (-1 = keyboard), slot keyboardnya
    // (diambil dari CharacterSelection saat layar ini dibuka — lihat OnEnable)
    private int player1GamepadId = -1;
    private int player2GamepadId = -1;
    private int player1KeyboardSlot = 0;
    private int player2KeyboardSlot = 1;

    // Group map terpilih
    private MapGroup selectedMap1;
    private MapGroup selectedMap2;
    private List<GameObject> spawnedCards = new List<GameObject>(); // kartu hasil spawn prefab
    private List<GameObject> activeCards = new List<GameObject>(); // kartu yang DIPAKAI (spawn ATAU manual)
    private Vector2 player1TargetAnchoredPos;
    private Vector2 player2TargetAnchoredPos;

    private void Start()
    {
        // Spawn 1 kartu per GROUP (pola spawnCharacterCard di CharacterSelection)
        foreach (MapGroup group in mapGroups)
        {
            spawnMapCard(group);
        }
        activeCards = new List<GameObject>(spawnedCards);

        // Indikator di-parent-kan ke layar ini (satu space koordinat dengan kartu)
        PrepareIndicator(player1Indicator, transform);
        PrepareIndicator(player2Indicator, transform);

        StartCoroutine(MoveIndicatorsNextFrame());
    }

    private void OnEnable()
    {
        // Binding device diambil dari layar karakter (siapa pakai apa)
        var charSelection = FindFirstObjectByType<CharacterSelection>(FindObjectsInactive.Include);
        if (charSelection != null)
        {
            charSelection.GetBindings(out player1GamepadId, out player1KeyboardSlot,
                                      out player2GamepadId, out player2KeyboardSlot);
        }

        // Indikator = instance PERMANEN di scene (assign di Inspector, tanpa clone/pinjam).
        // ignoreLayout supaya tidak diseret Grid Layout Group (kalau masih ada).
        PrepareIndicator(player1Indicator, transform);
        PrepareIndicator(player2Indicator, transform);

        ResetSelection();

        if (uiInputs == null) uiInputs = new GameInputs();
        uiInputs.UI.Enable();

        // Snap posisi indikator di akhir frame (pola sama dengan CharacterSelection)
        StartCoroutine(MoveIndicatorsNextFrame());
    }

    private void OnDisable()
    {
        if (uiInputs != null) uiInputs.UI.Disable();
    }

    // Siapkan indikator scene (PERMANEN, tanpa clone): satu parent dengan kartu
    // + kecualikan dari Grid Layout Group
    private void PrepareIndicator(GameObject slot, Transform parent)
    {
        if (slot == null) return;
        slot.transform.SetParent(parent, false);
        slot.transform.SetAsLastSibling();
        var layout = slot.GetComponent<LayoutElement>();
        if (layout == null) layout = slot.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;
        slot.SetActive(true);
    }

    private IEnumerator MoveIndicatorsNextFrame()
    {
        yield return new WaitForEndOfFrame();
        // Kartu belum di-spawn: skip (biar indikator gak muncul di tengah)
        if (activeCards.Count == 0 || player1Indicator == null) yield break;
        HighlightSelections();
        if (player1Indicator != null)
        {
            player1Indicator.GetComponent<RectTransform>().anchoredPosition = player1TargetAnchoredPos;
        }
        if (player2Indicator != null)
        {
            player2Indicator.GetComponent<RectTransform>().anchoredPosition = player2TargetAnchoredPos;
        }
    }

    private void Update()
    {
        if (uiInputs == null) return;

        // Tampilkan/sembunyikan indikator siap berdasarkan konfirmasi kedua pemain
        if (readyIndicator != null)
            readyIndicator.SetActive(player1Confirmed && player2Confirmed);

        HandleMapSelectPhase();

        // Gerakkan indikator secara halus (anchoredPosition) — pola CharacterSelection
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
    }

    // ===== FASE: PILIH MAP (pola HandleCharacterSelectPhase) =====
    private void HandleMapSelectPhase()
    {
        if (gachaRunning) return; // input dikunci selama roulette jalan

        player1NavTimer -= Time.unscaledDeltaTime;
        player2NavTimer -= Time.unscaledDeltaTime;

        // ===== Input P1 (navigasi terkunci setelah konfirmasi) =====
        UpdatePlayerInput(
            gamepadId: player1GamepadId,
            keyboardSlot: player1KeyboardSlot,
            navTimer: ref player1NavTimer,
            allowNavigate: !player1Confirmed,
            onNavigate: (dir) =>
            {
                player1Index = Mathf.Clamp(player1Index + dir, 0, activeCards.Count - 1);
                HighlightSelections();
            },
            onConfirm: TogglePlayer1Confirm,
            onCancel: () =>
            {
                if (player1Confirmed)
                {
                    player1Confirmed = false;
                    selectedMap1 = null;
                    HighlightSelections();
                }
            });

        // ===== Input P2 =====
        UpdatePlayerInput(
            gamepadId: player2GamepadId,
            keyboardSlot: player2KeyboardSlot,
            navTimer: ref player2NavTimer,
            allowNavigate: !player2Confirmed,
            onNavigate: (dir) =>
            {
                player2Index = Mathf.Clamp(player2Index + dir, 0, activeCards.Count - 1);
                HighlightSelections();
            },
            onConfirm: TogglePlayer2Confirm,
            onCancel: () =>
            {
                if (player2Confirmed)
                {
                    player2Confirmed = false;
                    selectedMap2 = null;
                    HighlightSelections();
                }
            });

        // Kembali ke layar CharacterSelection (pola Cancel di CharacterSelection)
        if (uiInputs.UI.Cancel.WasPressedThisFrame())
        {
            if (GameStarter.Instance != null) GameStarter.Instance.DeactivateAllMaps(); // matikan map sisa match
            if (characterSelectionPanel != null) characterSelectionPanel.SetActive(true);
            gameObject.SetActive(false);
            return;
        }

        // Mulai match: kedua SIAP + StartMatch (Enter / NumpadEnter / Start gamepad)
        if (player1Confirmed && player2Confirmed && uiInputs.UI.StartMatch.WasPressedThisFrame())
        {
            StartMatchWithSelectedMap();
            return;
        }

        // GACHA: kedua SIAP tapi pilih group BERBEDA -> roulette antara 2 pilihan,
        // pemenang random 50/50, lalu match mulai otomatis (tanpa Enter).
        if (player1Confirmed && player2Confirmed && player1Index != player2Index)
        {
            StartCoroutine(GachaRoutine(player1Index, player2Index));
        }
    }

    // Roulette: kedua indikator loncat-loncat diantara 2 kartu pilihan
    // (makin lama makin lambat), berhenti random di salah satunya.
    private IEnumerator GachaRoutine(int pilihanP1, int pilihanP2)
    {
        gachaRunning = true;
        Debug.Log($"[MapSelection] GACHA! P1: '{mapGroups[pilihanP1].groupName}' vs P2: '{mapGroups[pilihanP2].groupName}'");

        float delay = 0.08f;
        bool toggle = true;
        while (delay < 0.4f)
        {
            int show = toggle ? pilihanP1 : pilihanP2;
            player1Index = show;
            player2Index = show;
            HighlightSelections();
            yield return new WaitForSeconds(delay);
            toggle = !toggle;
            delay *= 1.3f;
        }

        int winner = Random.Range(0, 2) == 0 ? pilihanP1 : pilihanP2;
        player1Index = winner;
        player2Index = winner;
        HighlightSelections();
        Debug.Log($"[MapSelection] Gacha selesai: '{mapGroups[winner].groupName}' menang!");
        yield return new WaitForSeconds(0.7f); // jeda dramatis sebelum match

        gachaRunning = false;
        StartMatchWithSelectedMap(); // chosenIndex = player2Index = pemenang gacha
    }

    // Menangani input satu pemain — SALINAN dari CharacterSelection.UpdatePlayerInput.
    // Sumber input: gamepad yang di-bind, atau keyboard slot (0 = WASD/Space, 1 = Arrow/Numpad0).
    private void UpdatePlayerInput(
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

        // Navigasi horizontal dengan debounce — terkunci kalau sudah konfirmasi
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
            if (mapGroups != null && player1Index < mapGroups.Count) selectedMap1 = mapGroups[player1Index];
        }
        else
        {
            player1Confirmed = false;
            selectedMap1 = null;
        }
        HighlightSelections();
    }

    private void TogglePlayer2Confirm()
    {
        if (!player2Confirmed)
        {
            player2Confirmed = true;
            if (mapGroups != null && player2Index < mapGroups.Count) selectedMap2 = mapGroups[player2Index];
        }
        else
        {
            player2Confirmed = false;
            selectedMap2 = null;
        }
        HighlightSelections();
    }

    private Gamepad GetGamepadById(int deviceId)
    {
        foreach (var gp in Gamepad.all)
        {
            if (gp.deviceId == deviceId) return gp;
        }
        return null;
    }

    // Spawn kartu map — SALINAN dari spawnCharacterCard di CharacterSelection.
    // Prefab harus punya child "Name" (Text) dan "Mask/Artwork" (Image).
    private void spawnMapCard(MapGroup group)
    {
        GameObject mapCard = Instantiate(mapCardPrefab, transform);
        spawnedCards.Add(mapCard);

        Transform nameTransform = mapCard.transform.Find("Name");
        Transform artworkTransform = mapCard.transform.Find("Mask/Artwork");

        if (nameTransform == null)
        {
            Debug.LogError("Name child not found on mapCardPrefab.");
            return;
        }
        if (artworkTransform == null)
        {
            Debug.LogError("Artwork child not found on mapCardPrefab.");
            return;
        }

        Text mapName = nameTransform.GetComponent<Text>();
        Image artwork = artworkTransform.GetComponent<Image>();

        if (mapName == null)
        {
            Debug.LogError("Text component not found on Name child.");
            return;
        }
        if (artwork == null)
        {
            Debug.LogError("Image component not found on Artwork child.");
            return;
        }

        mapName.text = group.groupName;
        if (group.groupIcon != null) artwork.sprite = group.groupIcon;
    }

    // Identik dengan CharacterSelection.HighlightSelections — beda cuma sumber kartunya
    private void HighlightSelections()
    {
        if (activeCards.Count == 0) return;

        // Clamp indeks pemain ke jumlah kartu
        player1Index = Mathf.Clamp(player1Index, 0, activeCards.Count - 1);
        player2Index = Mathf.Clamp(player2Index, 0, activeCards.Count - 1);

        bool sameCard = player1Index == player2Index;

        // Set anchored position tujuan untuk pergerakan halus
        if (player1Indicator != null)
        {
            var cardRect = activeCards[player1Index].GetComponent<RectTransform>();
            var indRect = player1Indicator.GetComponent<RectTransform>();
            // Samakan anchor & pivot indikator dengan kartu — tanpa ini posisi meleset
            indRect.anchorMin = cardRect.anchorMin;
            indRect.anchorMax = cardRect.anchorMax;
            indRect.pivot = cardRect.pivot;

            float offset = cardRect.rect.height * 0.5f + indicatorEdgeMargin;
            float sideX = sameCard ? -cardRect.rect.width * 0.22f : 0f; // P1 geser kiri
            player1TargetAnchoredPos = cardRect.anchoredPosition + new Vector2(sideX, offset);

            // Tebalkan teks label indikator saat terkunci (pola sama dengan CharacterSelection)
            var p1Label = player1Indicator.transform.Find("Label")?.GetComponent<Text>();
            if (p1Label != null) p1Label.fontStyle = player1Confirmed ? FontStyle.Bold : FontStyle.Normal;
        }
        if (player2Indicator != null)
        {
            var cardRect = activeCards[player2Index].GetComponent<RectTransform>();
            var indRect = player2Indicator.GetComponent<RectTransform>();
            indRect.anchorMin = cardRect.anchorMin;
            indRect.anchorMax = cardRect.anchorMax;
            indRect.pivot = cardRect.pivot;

            float offset = cardRect.rect.height * 0.5f + indicatorEdgeMargin;
            // P2 juga di ATAS kartu; kalau kartunya sama dengan P1, geser kanan
            float sideX = sameCard ? cardRect.rect.width * 0.22f : 0f;
            player2TargetAnchoredPos = cardRect.anchoredPosition + new Vector2(sideX, offset);

            var p2Label = player2Indicator.transform.Find("Label")?.GetComponent<Text>();
            if (p2Label != null) p2Label.fontStyle = player2Confirmed ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    public void ResetSelection()
    {
        player1Index = 0;
        player2Index = 0;
        player1Confirmed = false;
        player2Confirmed = false;
        selectedMap1 = null;
        selectedMap2 = null;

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
    }

    // Kedua pemain SIAP + StartMatch: kirim data ke GameStarter lalu mulai match.
    // Jika kedua pemain memilih map BERBEDA, yang dipakai = pilihan P2 (pemain terakhir konfirmasi).
    private void StartMatchWithSelectedMap()
    {
        int chosenIndex = player2Index;

        if (gameStarter != null)
        {
            // Forward binding device (dari CharacterSelection) — pola sama dengan
            // CharacterSelection sebelum membuka layar ini
            gameStarter.SetPlayerBinding(
                player1GamepadId,
                player1GamepadId >= 0 ? -1 : player1KeyboardSlot,
                player2GamepadId,
                player2GamepadId >= 0 ? -1 : player2KeyboardSlot);

            // Kirim index map group terpilih, lalu mulai match
            gameStarter.SetSelectedMapGroup(chosenIndex);
            gameStarter.StartGame();
        }

        LogSelectionTable("ConfirmAndStart — data dikirim ke GameStarter");

        // Tutup SELURUH layar map (panel root), bukan cuma grid-nya
        if (mapSelectionPanel != null) mapSelectionPanel.SetActive(false);
        else gameObject.SetActive(false);
    }

    // Dipanggil CharacterSelection saat layar map mau dibuka
    public void Show()
    {
        if (mapSelectionPanel != null) mapSelectionPanel.SetActive(true);
        else gameObject.SetActive(true);
    }

    // ===== Tabel debug di layar (Game view) — format sama dengan CharacterSelection =====
    private void OnGUI()
    {
        if (!showBindingDebugGUI || !Application.isPlaying) return;
        if (!gameObject.activeSelf) return;
        if (mapGroups == null || mapGroups.Count == 0) return;

        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontSize = 12;

        float x = 10f, y = 250f, w = 560f;
        GUI.Box(new Rect(x, y, w, 100f), "");

        GUI.Label(new Rect(x + 10, y + 8, w - 20, 20), "=== MapSelection — Binding & Pilihan (live) ===", label);

        string p1Device = player1GamepadId >= 0 ? $"Gamepad#{player1GamepadId}" : $"Keyboard slot {player1KeyboardSlot}";
        string p2Device = player2GamepadId >= 0 ? $"Gamepad#{player2GamepadId}" : $"Keyboard slot {player2KeyboardSlot}";
        string p1Map = (mapGroups[player1Index] != null) ? mapGroups[player1Index].groupName : "-";
        string p2Map = (mapGroups[player2Index] != null) ? mapGroups[player2Index].groupName : "-";

        GUI.Label(new Rect(x + 10, y + 30, 250, 20), $"P1: {p1Device} [{(player1Confirmed ? "SIAP" : "-")}]", label);
        GUI.Label(new Rect(x + 10, y + 50, 250, 20), $"P2: {p2Device} [{(player2Confirmed ? "SIAP" : "-")}]", label);
        GUI.Label(new Rect(x + 260, y + 30, 250, 20), $"P1 pilih: {p1Map}", label);
        GUI.Label(new Rect(x + 260, y + 50, 250, 20), $"P2 pilih: {p2Map}", label);
        GUI.Label(new Rect(x + 10, y + 70, w - 20, 20),
            gachaRunning ? "GACHA!!!"
            : (player1Confirmed && player2Confirmed
                ? (player1Index == player2Index
                    ? "Kedua pemain SIAP — tekan ENTER untuk mulai!"
                    : "Pilihan BEDA — GACHA menentukan pemenangnya!")
                : $"Indeks: P1={player1Index}, P2={player2Index} dari {mapGroups.Count} map"), label);
    }

    // Tabel ke Console: data yang dikirim ke GameStarter saat mulai
    private void LogSelectionTable(string context)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== MapSelection — {context} ===");
        sb.AppendLine("+---------+----------------------+-----------------+------------------+");
        sb.AppendLine("| Pemain  | Device               | Map             | Status           |");
        sb.AppendLine("+---------+----------------------+-----------------+------------------+");
        string p1Device = player1GamepadId >= 0 ? $"Gamepad#{player1GamepadId}" : "Keyboard (K1)";
        string p2Device = player2GamepadId >= 0 ? $"Gamepad#{player2GamepadId}" : "Keyboard (K2)";
        string p1Map = (selectedMap1 != null) ? selectedMap1.groupName : "-";
        string p2Map = (selectedMap2 != null) ? selectedMap2.groupName : "-";
        sb.AppendLine($"| P1      | {p1Device,-20} | {p1Map,-15} | {(player1Confirmed ? "SIAP" : "-"),-16} |");
        sb.AppendLine($"| P2      | {p2Device,-20} | {p2Map,-15} | {(player2Confirmed ? "SIAP" : "-"),-16} |");
        sb.AppendLine("+---------+----------------------+-----------------+------------------+");
        Debug.Log(sb.ToString());
    }
}
