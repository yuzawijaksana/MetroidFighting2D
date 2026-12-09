// ============================================================
// DeadzoneHandler — Zona di luar arena: reset nyawa (Damageable), teleport halus
// player ke posisi spawn, atau panggil kematian jika hearts habis.
// Dipakai/dihubungkan ke: PlayerController (HandleRespawning, SetControllable, Grounded),
// Damageable.ResetHealth, GameStarter.OnPlayerDeath.
// ============================================================
using UnityEngine;
using System.Collections;


public class DeadzoneHandler : MonoBehaviour
{
    [SerializeField] private Vector3 teleportPosition = Vector3.zero;

    // Menangani tabrakan dengan deadzone dan men-teleport player
    private void OnTriggerEnter2D(Collider2D collision)
    {
        Debug.Log($"Collision detected with: {collision.gameObject.name}");

        Damageable damageable = collision.GetComponentInChildren<Damageable>();
        if (damageable != null)
        {
            damageable.ResetHealth();

            // Jika hearts player habis, tangani kemenangan dan set tidak aktif
            if (damageable.maxHearts <= 0)
            {
                GameObject playerObj = collision.GetComponentInParent<PlayerController>()?.gameObject;
                if (playerObj != null)
                {
                    StartCoroutine(DeathDelay(playerObj, 0.75f));
                    return; // Jangan teleport player yang sudah mati
                }
            }

            PlayerController playerController = collision.GetComponentInParent<PlayerController>();
            Debug.Log($"Player hit the Deadzone. Teleporting to {teleportPosition} and resetting health.");
        }

        StartCoroutine(SmoothTeleport(collision));
    }

    private IEnumerator DeathDelay(GameObject playerObj, float delay)
    {
        playerObj.SetActive(false);
        yield return new WaitForSeconds(delay);
        GameStarter.Instance?.OnPlayerDeath(playerObj);
    }

    // Men-teleport player secara halus ke posisi yang ditentukan
    private IEnumerator SmoothTeleport(Collider2D collision)
    {
        // Simpan (cache) transform dan Rigidbody2D di awal
        var cachedTransform = collision != null ? collision.transform : null;
        var rb = collision != null ? collision.GetComponent<Rigidbody2D>() : null;
        var playerController = collision != null ? collision.GetComponentInParent<PlayerController>() : null;

        if (playerController != null) 
        {
            playerController.HandleRespawning(true); // Mulai respawning
            playerController.SetControllable(false); // Nonaktifkan kontrol selama teleport
        }
        Vector3 startPosition = cachedTransform != null ? cachedTransform.position : Vector3.zero;
        float elapsedTime = 0f;
        float duration = 2f;

        while (elapsedTime < duration)
        {
            if (cachedTransform == null)
                yield break; // Keluar jika objek telah dihancurkan

            cachedTransform.position = Vector3.Lerp(startPosition, teleportPosition, elapsedTime / duration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        if (cachedTransform != null)
            cachedTransform.position = teleportPosition;

        // Reset velocity vertikal untuk mensimulasikan jatuh perlahan
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -2f); // Velocity jatuh perlahan
        }

        // Tunggu sampai player menyentuh tanah
        if (playerController != null)
        {
            while (!playerController.Grounded())
            {
                yield return null; // Tunggu frame berikutnya
            }

            playerController.HandleRespawning(false); // Akhiri respawning
            playerController.SetControllable(true); // Aktifkan kembali kontrol
        }
    }
}