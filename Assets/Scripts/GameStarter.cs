// ============================================================
// GameStarter â€” Singleton. Memulai match PVP: loading â†’ map aktif â†’ spawn pemain
// (dengan binding device) â†’ HUD â†’ countdown â†’ kontrol aktif â†’ layar kemenangan.
// Dipakai/dihubungkan ke: ControlBindCanvas (SetPlayerBinding), CharacterSelection
// (SetSelectedData/ApplySelectedCardVisuals), PlayerController, Damageable,
// CharacterIngameGridUI/CellUI, MapsController (GetActiveCameraBounds/
// DeactivateAllMaps), SimpleFightCamera (SetBounds), PlayerIndicator
// (UpdateTargets), VictoryScreenUI (OnPlayerDeath).
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using Unity.Cinemachine;

public class GameStarter : MonoBehaviour
{
    public static GameStarter Instance { get; private set; }

    #region Inspector Settings

    [Header("Screen Flow — urutan layar saat scene dibuka")]
    [Tooltip("GameObject yang aktif SAAT SCENE DIBUKA (mis. ControlBindCanvas). Semua GameObject lain di daftar di bawah akan dimatikan.")]
    [SerializeField] private GameObject startingScreen;
    [Tooltip("GameObject lain yang DIMATIKAN saat scene dibuka (CharacterSelection, MapSelection, Loading, dll).")]
    [SerializeField] private List<GameObject> screensToDisable = new List<GameObject>();

    [Header("Scene References")]
    public CharacterIngameGridUI ingameGridUI; // Grid HUD in-game
    public GameObject playersParent; // Parent object untuk player yang di-spawn
    public TargetGroupManager targetGroupManager; // (Opsional — kamera custom tidak wajib pakai ini)
    public GameObject loadingScreen; // Canvas overlay loading
    public Slider loadingSlider; // Progress bar loading
    public TMP_Text loadingText; // Teks status loading
    public GameObject countdownTextObject; // Teks countdown 3-2-1-GO! (diaktifkan/dimatikan script)
    public VictoryScreenUI victoryScreenUI; // Layar pemenang
    [SerializeField] private CinemachineConfiner2D cinemachineConfiner; // Opsional — kalau masih ada di scene

    [Header("Loading")]
    [SerializeField] private float loadingScreenDuration = 5f;

    [Header("HUD References")]
    public Image player1Portrait;
    public Image player2Portrait;
    public TMP_Text player1NameText;
    public TMP_Text player2NameText;
    public TMP_Text player1LabelText;
    public TMP_Text player2LabelText;
    public TMP_Text tipsLabelText;

    [Header("Camera")]
    [SerializeField, Tooltip("Zoom awal kamera gameplay (SimpleFightCamera menyesuaikan otomatis setelahnya).")]
    private float gameplayCameraSize = 4f;
    [SerializeField] private Camera gameplayCamera; // Opsional — auto-detect Camera.main

    [Header("Selection Payload — dikirim dari CharacterSelection")]
    public CharacterCard selectedPlayer1Card;
    public CharacterCard selectedPlayer2Card;
    [HideInInspector] public GameObject selectedPlayer1Prefab;
    [HideInInspector] public GameObject selectedPlayer2Prefab;

    [Header("Debug")]
    [Tooltip("Tampilkan tabel binding di layar (Game view) saat Play.")]
    public bool showBindingDebugGUI = true;

    [Header("Map (fallback — biarkan kosong jika pakai MapsController)")]
    [Tooltip("KOSONGKAN jika pakai MapsController — map aktif di-set dari Maps list saat match dimulai. Isi hanya untuk test tanpa MapsController.")]
    [FormerlySerializedAs("mapArena")]
    public GameObject mapArena;
    [FormerlySerializedAs("cameraBounds")]
    [SerializeField] private Collider2D cameraBound;
    [SerializeField] private Vector3 player1SpawnPosition = new Vector3(-3, 2, 0);
    [SerializeField] private Vector3 player2SpawnPosition = new Vector3(3, 2, 0);

    #endregion

    #region Internal State

    private List<GameObject> selectedPrefabs = new List<GameObject>();
    private List<string> selectedLabels = new List<string>();
    private List<CharacterCard> selectedCards = new List<CharacterCard>();
    private List<GameObject> spawnedPlayers = new List<GameObject>();
    private List<Vector3> spawnPositions = new List<Vector3>();

    // Binding device per pemain: gamepadId >= 0 = pakai gamepad itu; -1 = keyboard.
    // keyboardSlot hanya relevan saat gamepadId = -1: 0 = WASD/Space, 1 = Arrow/Numpad0.
    private int player1BoundGamepadId = -1;
    private int player2BoundGamepadId = -1;
    private int player1BoundKeyboardSlot = 0;
    private int player2BoundKeyboardSlot = 1;

    #endregion

    #region Public Accessors

    // Spawn standar (dipakai MapsController sebagai spawn default saat ganti map)
    public Vector3 Player1SpawnPosition => player1SpawnPosition;
    public Vector3 Player2SpawnPosition => player2SpawnPosition;

    // Index pemain berdasarkan urutan spawn (0 = P1, 1 = P2); -1 jika bukan pemain yang di-spawn.
    public int GetPlayerIndex(GameObject playerObj)
    {
        if (playerObj == null) return -1;
        return spawnedPlayers.IndexOf(playerObj);
    }

    // Daftar pemain yang sedang di-spawn (dipakai MapsController untuk teleport saat ganti map).
    public List<GameObject> GetSpawnedPlayers()
    {
        return spawnedPlayers;
    }

    // Terapkan camera bounds baru ke kamera (dipakai saat ganti map).
    public void ApplyCameraBounds(Collider2D newBounds)
    {
        if (newBounds == null)
        {
            Debug.LogWarning("GameStarter: Camera bounds baru kosong.");
            return;
        }

        cameraBound = newBounds;

        // Kamera custom (SimpleFightCamera) - clamp manual tanpa Cinemachine
        var fightCam = FindFirstObjectByType<SimpleFightCamera>();
        if (fightCam != null) fightCam.SetBounds(newBounds);

        // Confiner lama (opsional, kalau masih ada di scene)
        if (cinemachineConfiner != null)
        {
            cinemachineConfiner.BoundingShape2D = newBounds;
            cinemachineConfiner.InvalidateBoundingShapeCache();
        }

        Debug.Log($"GameStarter: Camera bounds diganti ke {newBounds.name}");
    }

    #endregion

    #region Lifecycle

    private void Awake()
    {
        Instance = this;
        // Matikan semua map root di frame pertama Play — biar gak keliatan
        // numpuk di background menu. Di editor tetap bebas dibiarkan aktif.
        DeactivateAllMaps();
    }

    private void Start()
    {
        // 1. Setup layar: yang nyala hanya startingScreen, sisanya mati
        foreach (var screen in screensToDisable)
        {
            if (screen != null) screen.SetActive(false);
        }
        if (startingScreen != null) startingScreen.SetActive(true);

        // 2. Saat scene dibuka (masih di layar bind), SEMUA map mati dulu.
        //    Map baru diaktifkan saat match dimulai (InitializeMap).
        DisableAllMaps();
        DeactivateAllMaps();
    }

    #endregion

    #region Match Flow

    public void StartGame()
    {
        if (!ValidateMap()) return;
        StartCoroutine(StartMatchRoutine("Preparing arena...", loadingScreenDuration));
    }

    public void Rematch()
    {
        StartCoroutine(StartMatchRoutine("Rematch...", loadingScreenDuration));
    }

    private IEnumerator StartMatchRoutine(string loadingMessage, float delayBeforeSetup)
    {
        // 1. Loading tampil + langsung sembunyikan map & karakter lama
        //    (biar background loading benar-benar bersih)
        ShowLoading(true, 0.15f, loadingMessage);
        ResetGameState();

        yield return new WaitForSeconds(delayBeforeSetup);

        // 2. Semua setup jalan SAAT layar loading menutupi layar
        InitializeMap();
        InitializeSpawnPositions();
        InitializePlayers();
        InitializeUI();
        LinkPlayersToUI();
        UpdateTargetGroup();
        UpdateSelectedPlayerVisuals();

        // 3. Loading hilang -> countdown 3-2-1-GO! -> kontrol aktif
        StartCountdownAndEnableControls();

        ShowLoading(false, 1f, "Fight!");
    }

    private void ResetGameState()
    {
        spawnedPlayers.Clear();

        // Hancurkan semua player
        foreach (Transform child in playersParent.transform)
        {
            if (child != null)
                Destroy(child.gameObject);
        }

        // Bersihkan semua elemen HUD di CharacterIngameGridUI + sembunyikan parent
        if (ingameGridUI != null)
        {
            foreach (Transform child in ingameGridUI.transform)
            {
                if (child != null)
                    Destroy(child.gameObject);
            }
            ingameGridUI.transform.parent.gameObject.SetActive(false);
        }

        // Nonaktifkan semua map
        DisableAllMaps();
    }

    private bool ValidateMap()
    {
        // Map valid jika: mapArena terisi (mode test manual) ATAU ada data group map
        if (mapArena == null && MapGroups == null)
        {
            Debug.LogWarning("GameStarter: Map Object kosong dan Map Groups belum diisi. Game will not start.");
            return false;
        }
        return true;
    }

    private void DisableAllMaps()
    {
        if (mapArena != null)
        {
            mapArena.SetActive(false);
        }
    }

    private void InitializeMap()
    {
        // Aktifkan variant pertama dari group yang dipilih di Map Selection.
        // MapArena hanya fallback untuk test manual tanpa data group.
        SetStartingGroup(selectedMapGroupIndex);
        ActivateStartingMap();

        // Fallback test manual tanpa data group: pakai mapArena
        if (MapGroups == null && mapArena != null)
        {
            mapArena.SetActive(true);
        }

        // Ambil bounds dari variant yang sedang aktif
        Collider2D activeBounds = GetActiveCameraBounds();

        // Fallback: pakai slot cameraBounds lama di GameStarter
        if (activeBounds == null) activeBounds = cameraBound;

        if (activeBounds != null)
        {
            ApplyCameraBounds(activeBounds);
        }
        else
        {
            Debug.LogWarning("GameStarter: Camera bounds tidak ditemukan (baik dari MapsController maupun slot lama).");
        }

        SetupGameplayCamera();
    }

    // Zoom awal kamera gameplay â€” setelah ini SimpleFightCamera yang menyesuaikan otomatis.
    private void SetupGameplayCamera()
    {
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        if (gameplayCamera != null)
        {
            gameplayCamera.orthographicSize = gameplayCameraSize;
        }
    }

    private void InitializeSpawnPositions()
    {
        spawnPositions = new List<Vector3>
        {
            player1SpawnPosition,
            player2SpawnPosition
        };
    }

    private void InitializePlayers()
    {
        var playerPrefabs = new List<GameObject> { selectedPlayer1Prefab, selectedPlayer2Prefab };
        var playerHearts = new Dictionary<int, int>();

        for (int i = 0; i < playerPrefabs.Count; i++)
        {
            var playerObj = Instantiate(playerPrefabs[i], spawnPositions[i], Quaternion.identity, playersParent.transform);
            spawnedPlayers.Add(playerObj);

            var controller = playerObj.GetComponent<PlayerController>();
            if (controller != null)
            {
                // Terapkan hasil binding device (dari ControlBindCanvas via SetPlayerBinding):
                // gamepad -> pasangkan gamepad itu; keyboard -> pakai keyboard slot hasil binding
                int boundGamepadId = i == 0 ? player1BoundGamepadId : player2BoundGamepadId;
                int boundKeyboardSlot = i == 0 ? player1BoundKeyboardSlot : player2BoundKeyboardSlot;
                if (boundGamepadId >= 0)
                {
                    controller.controlScheme = ControlScheme.None; // Input via gamepad, bukan keyboard scheme
                    controller.BindGamepadDevice(boundGamepadId);
                }
                else
                {
                    // Keyboard: scheme mengikuti slot hasil binding (slot 0 = Keyboard1, slot 1 = Keyboard2)
                    controller.controlScheme = boundKeyboardSlot == 0 ? ControlScheme.Keyboard1 : ControlScheme.Keyboard2;
                }

                controller.SetControllable(false); // Nonaktifkan kontrol selama inisialisasi
                if (i == 1)
                {
                    playerObj.transform.localScale = new Vector3(-Mathf.Abs(playerObj.transform.localScale.x), playerObj.transform.localScale.y, playerObj.transform.localScale.z);
                    controller.isFacingRight = false;
                }
            }

            var dmg = playerObj.GetComponentInChildren<Damageable>();
            if (dmg != null)
            {
                dmg.maxHearts = 3; // Reset hearts ke nilai default
                dmg.currentHealth = 0; // Reset health
                playerHearts[i] = dmg.maxHearts; // Simpan hearts untuk update grid
            }
            else
            {
                Debug.LogError($"Damageable component not found on player {i + 1}. Ensure it is attached to the player prefab.");
            }
        }

        // Update UI melalui grid
        if (ingameGridUI != null)
        {
            ingameGridUI.UpdateAllHearts(playerHearts);
        }
        else
        {
            Debug.LogError("IngameGridUI is not assigned.");
        }

        LogAppliedBindingTable();
    }

    #endregion

    #region UI Setup

    private void InitializeUI()
    {
        if (ingameGridUI == null || ingameGridUI.transform.parent == null)
        {
            Debug.LogError("IngameGridUI or its parent is not assigned.");
            return;
        }

        if (selectedPlayer1Card == null || selectedPlayer2Card == null)
        {
            Debug.LogError("Player cards are not assigned.");
            return;
        }

        // Aktifkan kembali parent dari ingameGridUI
        ingameGridUI.transform.parent.gameObject.SetActive(true);

        // Buat ulang elemen UI
        ingameGridUI.SetCards(new List<(CharacterCard, string)>
        {
            (selectedPlayer1Card, "P1"),
            (selectedPlayer2Card, "P2")
        });
    }

    private void LinkPlayersToUI()
    {
        // Hubungkan komponen Damageable tiap player ke sel UI yang sesuai
        for (int i = 0; i < spawnedPlayers.Count; i++)
        {
            var playerObj = spawnedPlayers[i];
            var damageable = playerObj.GetComponentInChildren<Damageable>();
            var cellUI = GetCellUIForPlayer(i);

            if (damageable != null && cellUI != null)
            {
                damageable.cellUI = cellUI;
                cellUI.UpdateMaskColor(damageable);
            }
            else
            {
                Debug.LogError($"LinkPlayersToUI: gagal hubungkan player {i + 1} ke sel UI (damageable={damageable != null}, cellUI={cellUI != null})");
            }
        }
    }

    private CharacterIngameCellUI GetCellUIForPlayer(int playerIndex)
    {
        if (ingameGridUI == null || playerIndex < 0 || playerIndex >= ingameGridUI.transform.childCount)
            return null;

        var cellTransform = ingameGridUI.transform.GetChild(playerIndex);
        return cellTransform?.GetComponent<CharacterIngameCellUI>();
    }

    private void UpdateTargetGroup()
    {
        if (targetGroupManager != null)
        {
            targetGroupManager.UpdateTargets();
        }

        // Perbarui PlayerIndicator (onscreen di atas player + offscreen tepi layar)
        var playerIndicator = FindFirstObjectByType<PlayerIndicator>();
        if (playerIndicator != null)
        {
            playerIndicator.UpdateTargets();
        }
    }

    private void StartCountdownAndEnableControls()
    {
        StartCoroutine(CountdownCoroutine(() =>
        {
            foreach (var playerObj in spawnedPlayers)
            {
                var controller = playerObj.GetComponent<PlayerController>();
                controller?.SetControllable(true);
            }
        }));
    }

    private IEnumerator CountdownCoroutine(System.Action onCountdownComplete)
    {
        // Tampilkan teks countdown di GameObject (3, 2, 1, GO!)
        TMP_Text countdownText = null;
        if (countdownTextObject != null)
        {
            countdownText = countdownTextObject.GetComponent<TMP_Text>();
            if (countdownText == null) countdownText = countdownTextObject.GetComponentInChildren<TMP_Text>();
            countdownTextObject.SetActive(true);
        }

        int countdown = 3;
        while (countdown > 0)
        {
            if (countdownText != null) countdownText.text = countdown.ToString();
            countdown--;
            yield return new WaitForSeconds(1f);
        }

        if (countdownText != null) countdownText.text = "GO!";

        onCountdownComplete?.Invoke();

        // Sembunyikan teks countdown setelah 1 detik
        if (countdownTextObject != null)
        {
            yield return new WaitForSeconds(1f);
            countdownTextObject.SetActive(false);
        }
    }

    #endregion

    #region Player Visuals & Victory

    private void UpdateSelectedPlayerVisuals()
    {
        ApplyPlayerVisual(0, selectedPlayer1Card, "P1", player1Portrait, player1NameText, player1LabelText);
        ApplyPlayerVisual(1, selectedPlayer2Card, "P2", player2Portrait, player2NameText, player2LabelText);
    }

    public void ApplySelectedCardVisuals()
    {
        ApplyPlayerVisual(0, selectedPlayer1Card, "P1", player1Portrait, player1NameText, player1LabelText);
        ApplyPlayerVisual(1, selectedPlayer2Card, "P2", player2Portrait, player2NameText, player2LabelText);
    }

    private void ApplyPlayerVisual(int index, CharacterCard card, string label, Image portraitImage, TMP_Text nameText, TMP_Text labelText)
    {
        if (card == null) return;

        if (portraitImage != null && card.characterSprite != null)
            portraitImage.sprite = card.characterSprite;

        if (nameText != null)
            nameText.text = card.characterName;

        if (labelText != null)
            labelText.text = label;
    }

    public void SetTip(string tipText)
    {
        if (tipsLabelText != null)
            tipsLabelText.text = tipText;
    }

    public void OnPlayerDeath(GameObject deadPlayer)
    {
        if (spawnedPlayers.Contains(deadPlayer))
            spawnedPlayers.Remove(deadPlayer);

        // Cek kemenangan: tersisa 1 pemain = pemenang
        if (spawnedPlayers.Count == 1)
        {
            GameObject winnerObj = spawnedPlayers[0];
            string winnerLabel = winnerObj.name;
            CharacterCard winnerCard = null;

            // Cocokkan nama object pemenang dengan prefab terpilih
            int idx = -1;
            for (int i = 0; i < selectedPrefabs.Count; i++)
            {
                string prefabName = selectedPrefabs[i].name.Replace("(Clone)", "").Trim();
                string winnerObjName = winnerObj.name.Replace("(Clone)", "").Trim();
                if (winnerObjName.Contains(prefabName) || prefabName.Contains(winnerObjName))
                {
                    idx = i;
                    break;
                }
            }
            if (idx >= 0 && idx < selectedCards.Count)
            {
                winnerCard = selectedCards[idx];
                winnerLabel = selectedLabels[idx];
            }

            if (victoryScreenUI != null)
                victoryScreenUI.Show(winnerLabel, winnerCard);
        }
    }

    #endregion

    #region Data Payload (dari CharacterSelection)

    public void SetSelectedData(List<GameObject> prefabs, List<string> labels, List<CharacterCard> cards)
    {
        selectedPrefabs = prefabs;
        selectedLabels = labels;
        selectedCards = cards;
    }

    public void ClearGameState()
    {
        selectedPrefabs.Clear();
        selectedLabels.Clear();
        selectedCards.Clear();
        spawnedPlayers.Clear();
    }

    #endregion

    #region Binding Device (dari ControlBindCanvas)

    // ===== Map selection (di-set MapSelection sebelum StartGame) =====
    [Header("Map Selection")]
    [Tooltip("Index map group terpilih — di-set oleh MapSelection.Confirm.")]
    [SerializeField] private int selectedMapGroupIndex;

    // Pilihan map group hasil layar MapSelection
    // (kalau kedua pemain beda pilihan, yang dipakai = pilihan P2).
    public void SetSelectedMapGroup(int groupIndex)
    {
        selectedMapGroupIndex = groupIndex;
        Debug.Log($"[GameStarter] Map group terpilih: index {groupIndex}");
    }

    // Index map group terpilih (0 = group pertama). Bisa dibaca MapsController/sistem lain.
    public int SelectedMapGroupIndex => selectedMapGroupIndex;

    // ===== Sistem cycle map (ex-MapsController, disatuin ke sini) =====
    [Header("Map Cycle (pindah variant saat pemain jatuh)")]
    [Tooltip("Fade hitam saat pindah variant (opsional).")]
    [SerializeField] private FadeTransition mapFadeTransition;
    [SerializeField] private float mapSwitchDelay = 0.2f;
    private int activeGroupIndex = -1;
    private int activeVariantIndex = -1;
    private bool isSwitchingMap = false;
    private MapSelection mapDataSource;

    // Sumber data group: komponen MapSelection (objek scene, boleh nonaktif)
    private List<MapSelection.MapGroup> MapGroups
    {
        get
        {
            if (mapDataSource == null)
                mapDataSource = FindFirstObjectByType<MapSelection>(FindObjectsInactive.Include);
            return mapDataSource != null ? mapDataSource.mapGroups : null;
        }
    }

    private MapSelection.MapVariant GetActiveVariant()
    {
        var groups = MapGroups;
        if (groups == null || activeGroupIndex < 0 || activeGroupIndex >= groups.Count) return null;
        var variants = groups[activeGroupIndex].variants;
        if (activeVariantIndex < 0 || activeVariantIndex >= variants.Count) return null;
        return variants[activeVariantIndex];
    }

    // Bounds kamera dari variant yang sedang aktif
    public Collider2D GetActiveCameraBounds()
    {
        var v = GetActiveVariant();
        return v != null ? v.cameraBounds : null;
    }

    // Aktifkan variant tertentu, matikan semua map lain
    private void ActivateVariant(int groupIndex, int variantIndex)
    {
        var groups = MapGroups;
        if (groups == null) return;
        var variants = groups[groupIndex].variants;
        if (variants == null || variants.Count == 0)
        {
            Debug.LogWarning($"[GameStarter] ActivateVariant: group {groupIndex} gak punya variant.");
            return;
        }
        var targetRoot = variants[Mathf.Clamp(variantIndex, 0, variants.Count - 1)].mapRoot;
        string nama = targetRoot != null ? targetRoot.name : "(null)";

        // Nyalakan target, matikan SEMUA mapRoot lain.
        // Bandingkan by REFERENCE — satu map boleh dipakai di lebih dari satu group,
        // jadi gak boleh matiin per (group, variant) seperti logika lama.
        foreach (var g in groups)
        {
            foreach (var v in g.variants)
            {
                if (v.mapRoot == null) continue;
                v.mapRoot.SetActive(v.mapRoot == targetRoot);
            }
        }
        if (targetRoot == null)
            Debug.LogWarning($"[GameStarter] ActivateVariant: mapRoot group {groupIndex} variant {variantIndex} kosong.");
        activeGroupIndex = groupIndex;
        activeVariantIndex = variantIndex;

        if (targetRoot != null)
        {
            Debug.Log($"[GameStarter] '{targetRoot.name}' SETELAH SetActive(true): " +
                      $"activeSelf={targetRoot.activeSelf}, activeInHierarchy={targetRoot.activeInHierarchy}, " +
                      $"parent={(targetRoot.transform.parent != null ? targetRoot.transform.parent.name : "(root)")}");
        }
    }

    // Matikan semua map root
    public void DeactivateAllMaps()
    {
        var groups = MapGroups;
        if (groups != null)
        {
            foreach (var g in groups)
                foreach (var v in g.variants)
                    if (v.mapRoot != null) v.mapRoot.SetActive(false);
        }
        activeGroupIndex = -1;
        activeVariantIndex = -1;
    }

    // Kunci group untuk match baru (index = urutan kartu di Map Selection)
    public void SetStartingGroup(int groupIndex)
    {
        var groups = MapGroups;
        if (groups == null || groupIndex < 0 || groupIndex >= groups.Count)
        {
            Debug.LogWarning($"[GameStarter] SetStartingGroup GAGAL: index={groupIndex}, groups={(groups == null ? "NULL" : groups.Count.ToString())}");
            return;
        }
        activeGroupIndex = groupIndex;
        activeVariantIndex = 0;
    }

    // Aktifkan variant pertama group terkunci (dipanggil InitializeMap)
    public void ActivateStartingMap()
    {
        if (activeGroupIndex < 0) return;
        ActivateVariant(activeGroupIndex, Mathf.Max(0, activeVariantIndex));
    }

    // Dipanggil DeadzoneHandler saat pemain jatuh: cycle ke variant berikutnya
    public void SwitchToNextVariant()
    {
        var groups = MapGroups;
        if (groups == null || activeGroupIndex < 0 || activeGroupIndex >= groups.Count) return;
        var variants = groups[activeGroupIndex].variants;
        if (variants == null || variants.Count == 0 || isSwitchingMap) return;
        int next = (activeVariantIndex + 1) % variants.Count;
        StartCoroutine(SwitchMapRoutine(next));
    }

    private IEnumerator SwitchMapRoutine(int variantIndex)
    {
        isSwitchingMap = true;

        if (mapFadeTransition != null)
        {
            bool fadeDone = false;
            mapFadeTransition.FadeOut(() => fadeDone = true);
            while (!fadeDone) yield return null;
        }
        else
        {
            yield return new WaitForSeconds(mapSwitchDelay);
        }
        if (mapSwitchDelay > 0f) yield return new WaitForSeconds(mapSwitchDelay);

        ActivateVariant(activeGroupIndex, variantIndex);
        TeleportPlayersToVariant(GetActiveVariant());
        ApplyCameraBounds(GetActiveCameraBounds());

        if (mapFadeTransition != null)
        {
            bool fadeDone = false;
            mapFadeTransition.FadeIn(() => fadeDone = true);
            while (!fadeDone) yield return null;
        }

        isSwitchingMap = false;
    }

    // Teleport pemain ke spawn variant + reset HP + buka kontrol
    private void TeleportPlayersToVariant(MapSelection.MapVariant target)
    {
        if (target == null) return;
        var players = GetSpawnedPlayers();
        if (players == null || players.Count == 0)
        {
            Debug.LogWarning("[GameStarter] Ganti map: tidak ada pemain yang di-spawn.");
            return;
        }

        Vector3[] spawns = { target.player1Spawn, target.player2Spawn };
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null) continue;
            var controller = player.GetComponent<PlayerController>();
            var rb = player.GetComponent<Rigidbody2D>();
            var damageable = player.GetComponentInChildren<Damageable>();
            if (damageable != null) damageable.ResetHealth();
            player.transform.position = spawns[i % spawns.Length];
            if (rb != null) rb.linearVelocity = Vector2.zero;
            if (controller != null)
            {
                controller.HandleRespawning(false);
                controller.SetControllable(true);
            }
        }
    }

    // Binding per pemain: gamepadId >= 0 = pakai gamepad itu; -1 = keyboard.
    // keyboardSlot hanya relevan saat gamepadId = -1: 0 = WASD/Space, 1 = Arrow/Numpad0.

    public void SetPlayerBinding(int p1GamepadId, int p1KeyboardSlot, int p2GamepadId, int p2KeyboardSlot)
    {
        player1BoundGamepadId = p1GamepadId;
        player1BoundKeyboardSlot = p1KeyboardSlot;
        player2BoundGamepadId = p2GamepadId;
        player2BoundKeyboardSlot = p2KeyboardSlot;
        LogBindingTable("SetPlayerBinding (diterima dari CharacterSelection)");
    }

    private void ShowLoading(bool isVisible, float progressValue = 0f, string message = "Loading...")
    {
        if (loadingScreen != null)
            loadingScreen.SetActive(isVisible);

        if (loadingSlider != null)
            loadingSlider.value = Mathf.Clamp01(progressValue);

        if (loadingText != null)
            loadingText.text = message;
    }

    // Log tabel: hasil penerapan binding ke tiap PlayerController saat spawn.
    private void LogAppliedBindingTable()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== GameStarter â€” InitializePlayers: binding diterapkan ===");
        sb.AppendLine("+---------+--------------------------+---------------------------+---------------------------+");
        sb.AppendLine("| Pemain  | controlScheme            | Gamepad ter-bind?         | isControllable            |");
        sb.AppendLine("+---------+--------------------------+---------------------------+---------------------------+");
        for (int i = 0; i < spawnedPlayers.Count; i++)
        {
            var controller = spawnedPlayers[i] != null ? spawnedPlayers[i].GetComponent<PlayerController>() : null;
            if (controller != null)
            {
                int boundId = i == 0 ? player1BoundGamepadId : player2BoundGamepadId;
                string gamepadBound = boundId >= 0 ? $"Ya (#{boundId})" : "Tidak";
                sb.AppendLine($"| P{i + 1,-6} | {controller.controlScheme.ToString(),-24} | {gamepadBound,-25} | {controller.isControllable,-25} |");
            }
            else
            {
                sb.AppendLine($"| P{i + 1,-6} | (controller tidak ada)   | -                         | -                         |");
            }
        }
        sb.AppendLine("+---------+--------------------------+---------------------------+---------------------------+");
        Debug.Log(sb.ToString());
    }

    #endregion

    #region Debug (OnGUI + Log Tabel)

    // Tabel binding di layar (OnGUI) â€” biar keliatan langsung tanpa buka Console.
    private void OnGUI()
    {
        if (!showBindingDebugGUI || !Application.isPlaying) return;

        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontSize = 12;

        float x = 10f, y = 10f, w = 520f;
        GUI.Box(new Rect(x, y, w, 120f), "");

        GUI.Label(new Rect(x + 10, y + 8, w - 20, 20), "=== GameStarter â€” Binding Device ===", label);
        GUI.Label(new Rect(x + 10, y + 30, 250, 20), $"P1: {DeviceName(player1BoundGamepadId)} ({IdLabel(player1BoundGamepadId)})", label);
        GUI.Label(new Rect(x + 10, y + 50, 250, 20), $"P2: {DeviceName(player2BoundGamepadId)} ({IdLabel(player2BoundGamepadId)})", label);
        GUI.Label(new Rect(x + 260, y + 30, 250, 20), $"P1 prefab: {(selectedPlayer1Prefab != null ? selectedPlayer1Prefab.name : "-")}", label);
        GUI.Label(new Rect(x + 260, y + 50, 250, 20), $"P2 prefab: {(selectedPlayer2Prefab != null ? selectedPlayer2Prefab.name : "-")}", label);
        GUI.Label(new Rect(x + 10, y + 70, w - 20, 20), $"Status input: P1 = {(player1BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard1)")}, P2 = {(player2BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard2)")}", label);
        GUI.Label(new Rect(x + 10, y + 90, w - 20, 20), $"Pemain spawn: {spawnedPlayers.Count} | isControllable: {string.Join(", ", spawnedPlayers.ConvertAll(p => p != null && p.GetComponent<PlayerController>() != null ? p.GetComponent<PlayerController>().isControllable.ToString() : "-"))}", label);
    }

    // Log berbentuk tabel: semua data penting yang dibawa dari script sebelumnya.
    private void LogBindingTable(string context)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== GameStarter â€” {context} ===");
        sb.AppendLine("+---------+----------------------+------------------------+---------------------------+");
        sb.AppendLine("| Pemain  | Device               | Gamepad ID             | Status Input              |");
        sb.AppendLine("+---------+----------------------+------------------------+---------------------------+");
        sb.AppendLine($"| P1      | {DeviceName(player1BoundGamepadId),-20} | {IdLabel(player1BoundGamepadId),-22} | {(player1BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard1)"),-25} |");
        sb.AppendLine($"| P2      | {DeviceName(player2BoundGamepadId),-20} | {IdLabel(player2BoundGamepadId),-22} | {(player2BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard2)"),-25} |");
        sb.AppendLine("+---------+----------------------+------------------------+---------------------------+");
        sb.AppendLine($"Data lain: P1 prefab = {(selectedPlayer1Prefab != null ? selectedPlayer1Prefab.name : "-")}, P2 prefab = {(selectedPlayer2Prefab != null ? selectedPlayer2Prefab.name : "-")}");
        sb.AppendLine($"          P1 card = {(selectedPlayer1Card != null ? selectedPlayer1Card.name : "-")}, P2 card = {(selectedPlayer2Card != null ? selectedPlayer2Card.name : "-")}");
        Debug.Log(sb.ToString());
    }

    private static string DeviceName(int gamepadId)
    {
        if (gamepadId < 0) return "Keyboard";
        foreach (var gp in UnityEngine.InputSystem.Gamepad.all)
        {
            if (gp.deviceId == gamepadId) return gp.displayName;
        }
        return "Gamepad (tak dikenal)";
    }

    private static string IdLabel(int gamepadId)
    {
        return gamepadId >= 0 ? $"#{gamepadId}" : "- (keyboard)";
    }

    #endregion
}
