// ============================================================
// FallMapSwitcher — Saat pemain jatuh (masuk deadzone), ganti ke map lain:
// fade hitam -> nonaktifkan map sekarang -> aktifkan map tujuan ->
// pemain spawn di spawn point map tujuan -> kamera bounds ikut map tujuan.
// Dipakai/dihubungkan ke: GameStarter (SwitchToMap/OnMapSwitched),
// FadeTransition (fade layar), PlayerController (HandleRespawning/SetControllable),
// Damageable (ResetHealth), Cinemachine Confiner (bounds diambil dari MapConfig).
// Setup: taruh script ini di GameStarter (satu instance), assign list map di Inspector.
// ============================================================
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FallMapSwitcher : MonoBehaviour
{
    [System.Serializable]
    public class MapConfig
    {
        [Tooltip("GameObject root map (aktif/nonaktif saat dipakai).")]
        public GameObject mapRoot;
        [Tooltip("Collider2D penanda batas kamera milik map ini (untuk Cinemachine Confiner).")]
        public Collider2D cameraBounds;
        [Tooltip("Posisi spawn pemain 1 saat map ini aktif.")]
        public Vector3 player1Spawn = new Vector3(-3f, 2f, 0f);
        [Tooltip("Posisi spawn pemain 2 saat map ini aktif.")]
        public Vector3 player2Spawn = new Vector3(3f, 2f, 0f);
    }

    [Header("Daftar Map (assign di Inspector)")]
    [Tooltip("Semua map yang tersedia. Urutan bebas; map pertama = map awal match.")]
    [SerializeField] private List<MapConfig> maps = new List<MapConfig>();

    [Header("Referensi (Assign di Inspector)")]
    [Tooltip("GameStarter di scene (untuk akses kamera confiner & spawned players).")]
    [SerializeField] private GameStarter gameStarter;
    [Tooltip("FadeTransition untuk efek fade saat ganti map.")]
    [SerializeField] private FadeTransition fadeTransition;

    [Header("Pengaturan")]
    [Tooltip("Jeda setelah fade sebelum map baru ditampilkan (detik).")]
    [SerializeField] private float switchDelay = 0.2f;

    private int currentMapIndex = -1;
    private bool isSwitching = false;
    public static FallMapSwitcher Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        // Aktifkan map pertama sebagai map awal
        if (maps.Count > 0)
        {
            ActivateMapOnly(0);
        }
    }

    // Dipanggil DeadzoneHandler saat pemain jatuh -> pindah ke map BERIKUTNYA (berurutan).
    public void SwitchToNextMap()
    {
        if (maps.Count == 0) return;
        int next = (currentMapIndex + 1) % maps.Count;
        SwitchToMap(next);
    }

    // Pindah ke map tertentu berdasarkan indeks di list.
    public void SwitchToMap(int mapIndex)
    {
        if (isSwitching || mapIndex < 0 || mapIndex >= maps.Count || mapIndex == currentMapIndex) return;
        StartCoroutine(SwitchMapRoutine(mapIndex));
    }

    private IEnumerator SwitchMapRoutine(int targetIndex)
    {
        isSwitching = true;

        // 1. Fade hitam (kalau ada FadeTransition)
        if (fadeTransition != null)
        {
            bool fadeDone = false;
            fadeTransition.FadeOut(() => fadeDone = true);
            while (!fadeDone) yield return null;
        }
        else
        {
            yield return new WaitForSeconds(switchDelay);
        }

        if (switchDelay > 0f) yield return new WaitForSeconds(switchDelay);

        // 2. Nonaktifkan map lama, aktifkan map baru
        Debug.Log($"[FallMapSwitcher] SwitchMapRoutine: pindah ke index {targetIndex} ({maps[targetIndex].mapRoot?.name})");
        ActivateMapOnly(targetIndex);

        // 3. Teleport semua pemain ke spawn point map baru & reset state
        TeleportPlayersToMap(maps[targetIndex]);

        // 4. Update camera bounds ke map baru (via GameStarter)
        if (gameStarter != null)
        {
            gameStarter.ApplyCameraBounds(maps[targetIndex].cameraBounds);
        }

        // 5. Fade in kembali
        if (fadeTransition != null)
        {
            bool fadeDone = false;
            fadeTransition.FadeIn(() => fadeDone = true);
            while (!fadeDone) yield return null;
        }

        isSwitching = false;
    }

    // Nonaktifkan semua map kecuali target.
    private void ActivateMapOnly(int targetIndex)
    {
        for (int i = 0; i < maps.Count; i++)
        {
            if (maps[i].mapRoot == null)
            {
                Debug.LogWarning($"[FallMapSwitcher] Map[{i}].mapRoot KOSONG di Inspector!");
                continue;
            }
            maps[i].mapRoot.SetActive(i == targetIndex);
            Debug.Log($"[FallMapSwitcher] {maps[i].mapRoot.name}.SetActive({i == targetIndex})");
        }
        currentMapIndex = targetIndex;
    }

    // Bounds camera dari map yang sedang aktif (dipakai GameStarter saat match start).
    public Collider2D GetActiveCameraBounds()
    {
        if (currentMapIndex < 0 || currentMapIndex >= maps.Count) return null;
        return maps[currentMapIndex].cameraBounds;
    }

    // Pindahkan semua pemain yang masih hidup ke spawn point map tujuan.
    // Spawn (0,0,0) = pakai spawn standar GameStarter, biar konsisten dengan spawn pertama.
    private void TeleportPlayersToMap(MapConfig target)
    {
        var players = gameStarter != null ? gameStarter.GetSpawnedPlayers() : null;
        if (players == null || players.Count == 0)
        {
            Debug.LogWarning("[FallMapSwitcher] Tidak ada pemain yang di-spawn.");
            return;
        }

        Vector3[] spawns =
        {
            target.player1Spawn == Vector3.zero ? gameStarter.Player1SpawnPosition : target.player1Spawn,
            target.player2Spawn == Vector3.zero ? gameStarter.Player2SpawnPosition : target.player2Spawn
        };
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null) continue;

            var controller = player.GetComponent<PlayerController>();
            var rb = player.GetComponent<Rigidbody2D>();
            var damageable = player.GetComponentInChildren<Damageable>();

            // Reset nyawa agar match tetap seimbang setelah pindah map
            if (damageable != null) damageable.ResetHealth();

            // Teleport langsung (tanpa lerp — layar sedang fade hitam)
            player.transform.position = spawns[i % spawns.Length];
            if (rb != null) rb.linearVelocity = Vector2.zero;

            // Pastikan kontrol kembali (pemain tidak dalam respawn state)
            if (controller != null)
            {
                controller.HandleRespawning(false);
                controller.SetControllable(true);
            }
        }
    }
}
