// ============================================================
// GameStarter — Singleton. Memulai match PVP: spawn player, set mode kamera,
// atur HUD (CharacterIngameGridUI), target kamera, countdown, dan layar kemenangan.
// Dipakai/dihubungkan ke: CharacterSelection (SetSelectedData/CharacterCard),
// PlayerController, Damageable, CharacterIngameGridUI/CellUI, TargetGroupManager,
// OffscreenIndicator, VictoryScreenUI, CinemachineCamera/Confiner2D.
// Dipanggil juga oleh DeadzoneHandler (OnPlayerDeath).
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using Unity.Cinemachine;
// using YourProject.UI; // Uncomment dan ganti dengan namespace asli Anda jika CharacterIngameGridUI berada di namespace yang berbeda

public class GameStarter : MonoBehaviour
{
    public static GameStarter Instance { get; private set; }

    [Header("Map Configuration")]
    public GameObject mapObject; // Assign map PVP default Anda
    [SerializeField] private Collider2D cameraBounds; // Assign camera bounds untuk map
    [SerializeField] private Vector3 player1SpawnPosition = new Vector3(-3, 2, 0);
    [SerializeField] private Vector3 player2SpawnPosition = new Vector3(3, 2, 0);

    [Header("Inspector Setup - assign ini")]
    public CharacterIngameGridUI ingameGridUI; // Grid HUD in-game
    public GameObject playersParent; // Parent object untuk player yang di-spawn
    public TargetGroupManager targetGroupManager; // Group target kamera
    public GameObject loadingScreen; // Canvas overlay loading
    public Slider loadingSlider; // Progress bar loading
    public TMP_Text loadingText; // Teks status loading
    [SerializeField] private float loadingScreenDuration = 5f; // Berapa lama loading screen tampil sebelum match dimulai
    [SerializeField] private CinemachineCamera gameplayVirtualCamera; // Kamera follow aktif yang mengatur ukuran tampilan
    [SerializeField] private CinemachineGroupFraming gameplayFraming; // Komponen framing aktual yang dipakai oleh virtual camera saat ini
    [SerializeField] private Camera gameplayCamera; // Referensi kamera fallback
    public Image player1Portrait; // Gambar portrait P1 di HUD
    public Image player2Portrait; // Gambar portrait P2 di HUD
    public TMP_Text player1NameText; // Teks nama P1 di HUD
    public TMP_Text player2NameText; // Teks nama P2 di HUD
    public TMP_Text player1LabelText; // Teks label P1 seperti "P1"
    public TMP_Text player2LabelText; // Teks label P2 seperti "P2"
    public TMP_Text tipsLabelText; // Label teks tips di HUD
    public VictoryScreenUI victoryScreenUI; // Layar pemenang
    [SerializeField] private CinemachineConfiner2D cinemachineConfiner;

    [Header("Selection payload - sent from CharacterSelection")]
    public CharacterCard selectedPlayer1Card;
    public CharacterCard selectedPlayer2Card;

    [HideInInspector] public GameObject selectedPlayer1Prefab;
    [HideInInspector] public GameObject selectedPlayer2Prefab;

    [Header("Runtime / internal state - jangan assign manual")]
    public GameObject countdownTextObject;
    private List<GameObject> selectedPrefabs = new List<GameObject>();
    private List<string> selectedLabels = new List<string>();
    private List<CharacterCard> selectedCards = new List<CharacterCard>();
    private List<GameObject> spawnedPlayers = new List<GameObject>();
    private List<Vector3> spawnPositions = new List<Vector3>();

    // Index pemain berdasarkan urutan spawn (0 = P1, 1 = P2); -1 jika bukan pemain yang di-spawn.
    public int GetPlayerIndex(GameObject playerObj)
    {
        if (playerObj == null) return -1;
        return spawnedPlayers.IndexOf(playerObj);
    }

    [Header("Camera Modes")]
    [SerializeField] private float fixedCameraSize = 4f;
    [SerializeField] private float defaultCameraSize = 6f;
    [SerializeField] private float actionCameraSize = 5f;

    private enum CameraMode
    {
        Fixed,
        Default,
        Action
    }

    private CameraMode currentCameraMode = CameraMode.Default;
    private bool forceMatchCameraView = false;

    private void Awake()
    {
        Instance = this;
        ResolveGameplayCameraReferences();
        SetGameplayCameraMode(false);
    }

    private void Start()
    {
        ResolveGameplayCameraReferences();
        SetGameplayCameraMode(false);
    }

    private void ResolveGameplayCameraReferences()
    {
        if (gameplayCamera == null)
            gameplayCamera = Camera.main;

        if (gameplayVirtualCamera == null)
        {
            var foundCamera = GameObject.Find("CinemachineCamera");
            if (foundCamera != null)
                gameplayVirtualCamera = foundCamera.GetComponent<CinemachineCamera>();
        }

        if (gameplayVirtualCamera == null && gameplayCamera != null)
            gameplayVirtualCamera = gameplayCamera.GetComponent<CinemachineCamera>();

        if (gameplayVirtualCamera == null)
            gameplayVirtualCamera = FindFirstObjectByType<CinemachineCamera>();

        if (gameplayVirtualCamera != null && gameplayFraming == null)
            gameplayFraming = gameplayVirtualCamera.GetComponent<CinemachineGroupFraming>();

        if (gameplayVirtualCamera == null)
            Debug.LogWarning("GameStarter: Could not find the active Cinemachine camera. Assign CinemachineCamera manually in GameStarter.");
    }

    private void Update()
    {
        if (forceMatchCameraView)
        {
            ForceCameraToActionView();
        }

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.cKey.wasPressedThisFrame)
        {
            CycleCameraMode();
        }
    }

    public void StartGame()
    {
        // Validasi map sebelum memulai
        if (!ValidateMap())
        {
            return;
        }

        StartCoroutine(StartMatchRoutine("Preparing arena...", loadingScreenDuration));
    }

    public void Rematch()
    {
        StartCoroutine(StartMatchRoutine("Rematch...", loadingScreenDuration));
    }

    private IEnumerator StartMatchRoutine(string loadingMessage, float delayBeforeSetup)
    {
        ShowLoading(true, 0.15f, loadingMessage);
        yield return new WaitForSeconds(delayBeforeSetup);

        ResetGameState();
        InitializeMap();
        InitializeSpawnPositions();
        InitializePlayers();
        InitializeUI();
        LinkPlayersToUI(); // Hubungkan player ke sel UI masing-masing
        UpdateTargetGroup(); // Panggil metode yang dapat digunakan ulang
        UpdateSelectedPlayerVisuals();
        SetGameplayCameraMode(true);
        forceMatchCameraView = true;
        ForceCameraToActionView();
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

        // Bersihkan semua elemen UI di CharacterIngameGridUI
        if (ingameGridUI != null)
        {
            foreach (Transform child in ingameGridUI.transform)
            {
                if (child != null)
                    Destroy(child.gameObject);
            }
            ingameGridUI.transform.parent.gameObject.SetActive(false); // Sembunyikan parent UI
        }
        
        // Nonaktifkan semua map
        DisableAllMaps();
    }
    
    private bool ValidateMap()
    {
        if (mapObject == null)
        {
            Debug.LogWarning("GameStarter: Map Object is not assigned. Game will not start.");
            return false;
        }
        
        return true;
    }
    
    private void DisableAllMaps()
    {
        if (mapObject != null)
        {
            mapObject.SetActive(false);
        }
    }

    private void InitializeMap()
    {
        // Aktifkan map
        if (mapObject != null)
        {
            mapObject.SetActive(true);
        }
        
        // Set camera bounds
        if (cinemachineConfiner != null && cameraBounds != null)
        {
            cinemachineConfiner.BoundingShape2D = cameraBounds;
            cinemachineConfiner.InvalidateBoundingShapeCache();
            Debug.Log($"GameStarter: Camera bounds set to {cameraBounds.name}");
        }
        else if (cameraBounds == null)
        {
            Debug.LogWarning("GameStarter: Camera bounds not assigned.");
        }
        else if (cinemachineConfiner == null)
        {
            Debug.LogWarning("GameStarter: Cinemachine Confiner not assigned.");
        }

        ApplyCameraMode();
    }

    private void CycleCameraMode()
    {
        currentCameraMode = (CameraMode)(((int)currentCameraMode + 1) % 3);
        ApplyCameraMode();
    }

    private void ApplyCameraMode()
    {
        ResolveGameplayCameraReferences();

        float cameraSize = currentCameraMode switch
        {
            CameraMode.Fixed => fixedCameraSize,
            CameraMode.Action => actionCameraSize,
            _ => defaultCameraSize
        };

        if (gameplayVirtualCamera != null)
        {
            var lens = gameplayVirtualCamera.Lens;
            lens.OrthographicSize = cameraSize;
            gameplayVirtualCamera.Lens = lens;
        }

        if (gameplayCamera != null)
        {
            gameplayCamera.orthographicSize = cameraSize;
        }

        if (gameplayFraming != null)
        {
            gameplayFraming.FramingSize = cameraSize;
        }

        Debug.Log($"GameStarter: Camera mode set to {currentCameraMode} ({cameraSize}) | virtual={gameplayVirtualCamera?.name} | framing={gameplayFraming?.FramingSize}");
    }

    private void ForceCameraToActionView()
    {
        ResolveGameplayCameraReferences();
        currentCameraMode = CameraMode.Action;
        SetGameplayCameraMode(true);

        if (gameplayVirtualCamera != null)
        {
            var lens = gameplayVirtualCamera.Lens;
            lens.OrthographicSize = 4f;
            gameplayVirtualCamera.Lens = lens;
        }

        if (gameplayCamera != null)
        {
            gameplayCamera.orthographicSize = 4f;
        }

        if (gameplayFraming != null)
        {
            gameplayFraming.FramingSize = 4f;
        }

        Debug.Log("GameStarter: Forced gameplay camera zoom to 4 for match start.");
    }

    private void SetGameplayCameraMode(bool isGameplayCamera)
    {
        ResolveGameplayCameraReferences();

        if (gameplayFraming != null)
        {
            gameplayFraming.enabled = !isGameplayCamera;
        }

        if (gameplayVirtualCamera != null)
        {
            var lens = gameplayVirtualCamera.Lens;
            lens.OrthographicSize = isGameplayCamera ? 4f : 10f;
            gameplayVirtualCamera.Lens = lens;
        }

        Debug.Log($"GameStarter: Gameplay camera mode = {isGameplayCamera}");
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

    // Log tabel: hasil penerapan binding ke tiap PlayerController saat spawn.
    private void LogAppliedBindingTable()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== GameStarter — InitializePlayers: binding diterapkan ===");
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

    private void InitializeUI()
    {
        // Pastikan ingameGridUI valid
        if (ingameGridUI == null || ingameGridUI.transform.parent == null)
        {
            Debug.LogError("IngameGridUI or its parent is not assigned.");
            return;
        }

        // Pastikan kartu player valid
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

    private void UpdateSelectedPlayerVisuals()
    {
        // Data sumber berasal dari CharacterSelection melalui selectedPlayerXCard.
        // Slot UI tujuan adalah field portrait/name/label di atas.
        ApplyPlayerVisual(0, selectedPlayer1Card, "P1", player1Portrait, player1NameText, player1LabelText);
        ApplyPlayerVisual(1, selectedPlayer2Card, "P2", player2Portrait, player2NameText, player2LabelText);
    }

    private void ApplyPlayerVisual(int index, CharacterCard card, string label, Image portraitImage, TMP_Text nameText, TMP_Text labelText)
    {
        if (card == null)
            return;

        // CharacterSelection mengirim CharacterCard yang dipilih, dan kartu itu berisi:
        // - card.characterSprite -> sumber portrait
        // - card.characterName -> sumber nama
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

    public void ApplySelectedCardVisuals()
    {
        ApplyPlayerVisual(0, selectedPlayer1Card, "P1", player1Portrait, player1NameText, player1LabelText);
        ApplyPlayerVisual(1, selectedPlayer2Card, "P2", player2Portrait, player2NameText, player2LabelText);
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

    private void LinkPlayersToUI()
    {
        // Hubungkan komponen Damageable tiap player ke sel UI yang sesuai
        for (int i = 0; i < spawnedPlayers.Count; i++)
        {
            var playerObj = spawnedPlayers[i];
            var damageable = playerObj.GetComponentInChildren<Damageable>();
            
            if (damageable != null && ingameGridUI != null)
            {
                // Ambil sel UI untuk player ini (index i sesuai dengan player i)
                var cellUI = GetCellUIForPlayer(i);
                if (cellUI != null)
                {
                    damageable.cellUI = cellUI;
                    Debug.Log($"Linked player {i + 1} Damageable to UI cell");
                    
                    // Inisialisasi UI dengan health saat ini
                    cellUI.UpdateMaskColor(damageable);
                }
                else
                {
                    Debug.LogError($"Could not find UI cell for player {i + 1}");
                }
            }
            else
            {
                Debug.LogError($"Damageable component not found for player {i + 1}");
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
        // Perbarui TargetGroupManager
        if (targetGroupManager != null)
        {
            targetGroupManager.UpdateTargets();
        }

        // Perbarui OffscreenIndicator
        var offscreenIndicator = FindFirstObjectByType<OffscreenIndicator>();
        if (offscreenIndicator != null)
        {
            offscreenIndicator.UpdateTargets();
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
        int countdown = 3;
        while (countdown > 0)
        {
            Debug.Log(countdown);
            countdown--;
            yield return new WaitForSeconds(1f);
        }

        Debug.Log("Start!");
        onCountdownComplete?.Invoke();
    }

    private CharacterIngameCellUI FindCellUIForPlayer(int playerIndex)
    {
        var allCells = GameObject.FindObjectsByType<CharacterIngameCellUI>(FindObjectsSortMode.None);
        string label = playerIndex == 0 ? "P1" : "P2";
        return System.Array.Find(allCells, c => c.nameText != null && c.nameText.text.Trim() == label.Trim());
    }

    public void ClearGameState()
    {
        selectedPrefabs.Clear();
        selectedLabels.Clear();
        selectedCards.Clear();
        spawnedPlayers.Clear();
    }

    public void OnPlayerDeath(GameObject deadPlayer)
    {
        if (spawnedPlayers.Contains(deadPlayer))
            spawnedPlayers.Remove(deadPlayer);

        // Cek kemenangan
        if (spawnedPlayers.Count == 1)
        {
            // Cari label dan CharacterCard milik pemenang
            GameObject winnerObj = spawnedPlayers[0];
            string winnerLabel = winnerObj.name;
            CharacterCard winnerCard = null;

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

            // Tampilkan layar kemenangan
            if (victoryScreenUI != null)
                victoryScreenUI.Show(winnerLabel, winnerCard);
        }
    }

    public void SetSelectedData(List<GameObject> prefabs, List<string> labels, List<CharacterCard> cards)
    {
        selectedPrefabs = prefabs;
        selectedLabels = labels;
        selectedCards = cards;
    }

    // ===== Hasil binding device dari ControlBindCanvas =====

    // Binding device per pemain: gamepadId >= 0 = pakai gamepad itu; -1 = keyboard.
    // keyboardSlot hanya relevan saat gamepadId = -1: 0 = WASD/Space, 1 = Arrow/Numpad0.
    private int player1BoundGamepadId = -1;
    private int player2BoundGamepadId = -1;
    private int player1BoundKeyboardSlot = 0;
    private int player2BoundKeyboardSlot = 1;

    [Header("Debug Binding Inspector (OnGUI)")]
    [Tooltip("Tampilkan tabel binding di layar (Game view) saat Play.")]
    public bool showBindingDebugGUI = true;

    // Tabel binding di layar (OnGUI) — biar keliatan langsung tanpa buka Console.
    private void OnGUI()
    {
        if (!showBindingDebugGUI || !Application.isPlaying) return;

        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontSize = 12;

        float x = 10f, y = 10f, w = 520f;
        GUI.Box(new Rect(x, y, w, 120f), "");

        GUI.Label(new Rect(x + 10, y + 8, w - 20, 20), "=== GameStarter — Binding Device ===", label);
        GUI.Label(new Rect(x + 10, y + 30, 250, 20), $"P1: {DeviceName(player1BoundGamepadId)} ({IdLabel(player1BoundGamepadId)})", label);
        GUI.Label(new Rect(x + 10, y + 50, 250, 20), $"P2: {DeviceName(player2BoundGamepadId)} ({IdLabel(player2BoundGamepadId)})", label);
        GUI.Label(new Rect(x + 260, y + 30, 250, 20), $"P1 prefab: {(selectedPlayer1Prefab != null ? selectedPlayer1Prefab.name : "-")}", label);
        GUI.Label(new Rect(x + 260, y + 50, 250, 20), $"P2 prefab: {(selectedPlayer2Prefab != null ? selectedPlayer2Prefab.name : "-")}", label);
        GUI.Label(new Rect(x + 10, y + 70, w - 20, 20), $"Status input: P1 = {(player1BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard1)")}, P2 = {(player2BoundGamepadId >= 0 ? "Gamepad ter-bind" : "Keyboard (Keyboard2)")}", label);
        GUI.Label(new Rect(x + 10, y + 90, w - 20, 20), $"Pemain spawn: {spawnedPlayers.Count} | isControllable: {string.Join(", ", spawnedPlayers.ConvertAll(p => p != null && p.GetComponent<PlayerController>() != null ? p.GetComponent<PlayerController>().isControllable.ToString() : "-"))}", label);
    }

    public void SetPlayerBinding(int p1GamepadId, int p1KeyboardSlot, int p2GamepadId, int p2KeyboardSlot)
    {
        player1BoundGamepadId = p1GamepadId;
        player1BoundKeyboardSlot = p1KeyboardSlot;
        player2BoundGamepadId = p2GamepadId;
        player2BoundKeyboardSlot = p2KeyboardSlot;
        LogBindingTable("SetPlayerBinding (diterima dari CharacterSelection)");
    }

    // Log berbentuk tabel: semua data penting yang dibawa dari script sebelumnya.
    private void LogBindingTable(string context)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== GameStarter — {context} ===");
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
}
