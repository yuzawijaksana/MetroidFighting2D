// ============================================================
// DeadzoneHandler â€” Zona di luar arena (trigger). Dua mode:
// 1. Switch Map On Fall (dicentang): pemain jatuh -> pindah ke variant berikutnya
//    via GameStarter.SwitchToNextVariant (fallback: teleport lokal).
// 2. Teleport lokal (mode lama): pemain di-teleport halus ke teleportPosition.
// Pemain yang nyawanya habis saat jatuh -> GameStarter.OnPlayerDeath (layar kemenangan).
// Dipakai/dihubungkan ke: PlayerController (HandleRespawning/SetControllable/Grounded),
// Damageable.ResetHealth, GameStarter (ganti map), GameStarter.OnPlayerDeath.
// Setup: taruh di GameObject Deadzone tiap map, pastikan Collider2D-nya Is Trigger.
// ============================================================
using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Collider2D))]
public class DeadzoneHandler : MonoBehaviour
{
    [Header("Mode")]
    [Tooltip("TRUE: pemain jatuh -> pindah ke map berikutnya (butuh MapsController di scene). " +
             "FALSE: pemain jatuh -> teleport halus ke teleportPosition (mode lama).")]
    [SerializeField] private bool switchMapOnFall = true;

    [Header("Mode Teleport Lokal (jika switch map nonaktif)")]
    [SerializeField] private Vector3 teleportPosition = Vector3.zero;
    [SerializeField] private float teleportDuration = 2f;

    // Flag anti pemicu ganda (deadzone bisa disentuh beberapa frame berturut-turut)
    private bool isProcessing;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isProcessing) return;

        // Deadzone hanya peduli pemain
        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null) return;

        Debug.Log($"[DeadzoneHandler] {player.name} jatuh ke deadzone '{gameObject.name}'.");

        if (switchMapOnFall)
        {
            StartCoroutine(MapSwitchRoutine(player));
        }
        else
        {
            StartCoroutine(TeleportRoutine(player));
        }
    }

    // ===== MODE 1: JATUH -> GANTI MAP =====
    private IEnumerator MapSwitchRoutine(PlayerController player)
    {
        isProcessing = true;

        // Kunci kontrol selama proses pindah map
        player.SetControllable(false);

        // Hati habis -> eliminasi (ring-out), tidak ikut pindah map
        var damageable = player.GetComponentInChildren<Damageable>();
        damageable?.LoseHeart(); // penalti jatuh: PEMAIN YANG JATUH kehilangan 1 hati (pemain lain aman)
        if (damageable == null || damageable.maxHearts <= 0)
        {
            HandleDeath(player);
            isProcessing = false;
            yield break;
        }

        if (GameStarter.Instance != null)
        {
            GameStarter.Instance.SwitchToNextVariant();
            // Sisanya (fade, teleport, reset HP, buka kontrol) ditangani GameStarter (SwitchMapRoutine)
        }
        else
        {
            // Fallback: MapsController belum terpasang -> teleport lokal + warning agar terlihat
            Debug.LogWarning("[DeadzoneHandler] Switch Map On Fall aktif tapi MapsController tidak ada di scene. " +
                             "Fallback ke teleport lokal.");
            yield return TeleportRoutine(player);
        }

        isProcessing = false;
    }

    // ===== MODE 2: TELEPORT LOKAL (perilaku lama) =====
    private IEnumerator TeleportRoutine(PlayerController player)
    {
        isProcessing = true;

        var damageable = player.GetComponentInChildren<Damageable>();
        if (damageable != null)
        {
            damageable.LoseHeart(); // penalti jatuh: kehilangan 1 hati
            damageable.ResetHealth();

            // Nyawa habis -> serahkan ke GameStarter (layar kemenangan lawan)
            if (damageable.maxHearts <= 0)
            {
                HandleDeath(player);
                isProcessing = false;
                yield break;
            }
        }

        player.HandleRespawning(true);
        player.SetControllable(false);

        // Teleport halus dari posisi jatuh ke titik spawn
        Vector3 startPosition = player.transform.position;
        float elapsedTime = 0f;

        while (elapsedTime < teleportDuration)
        {
            if (player == null) yield break; // Pemain hancur di tengah jalan
            player.transform.position = Vector3.Lerp(startPosition, teleportPosition, elapsedTime / teleportDuration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        player.transform.position = teleportPosition;

        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, -2f); // Jatuh perlahan

        // Tunggu menyentuh tanah sebelum kontrol dikembalikan
        while (player != null && !player.Grounded())
        {
            yield return null;
        }

        if (player != null)
        {
            player.HandleRespawning(false);
            player.SetControllable(true);
        }

        isProcessing = false;
    }

    // Nyawa habis: sembunyikan pemain lalu panggil GameStarter (layar kemenangan)
    private void HandleDeath(PlayerController player)
    {
        Debug.Log($"[DeadzoneHandler] {player.name} kehabisan nyawa saat jatuh.");
        player.gameObject.SetActive(false);
        StartCoroutine(DeathDelay(player.gameObject, 0.75f));
    }

    private IEnumerator DeathDelay(GameObject playerObj, float delay)
    {
        yield return new WaitForSeconds(delay);
        GameStarter.Instance?.OnPlayerDeath(playerObj);
    }
}
