// ============================================================
// SafeZone — Trigger collider zona aman: menonaktifkan kontrol player
// (SetControllable) dan/atau membekukan Rigidbody2D selama di dalam zona, dipulihkan saat keluar.
// Dipakai/dihubungkan ke: PlayerController, Rigidbody2D player (opsional filter tag "Player").
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class SafeZone : MonoBehaviour
{
    [Tooltip("Jika true, memanggil SetControllable(false) pada PlayerController player saat berada di dalam zona.")]
    public bool disableControl = true;

    [Tooltip("Jika true, membekukan Rigidbody2D player selama berada di dalam zona (dipulihkan saat keluar).")]
    public bool freezeMovement = true;

    [Tooltip("Hanya bereaksi terhadap objek dengan tag ini saat diaktifkan.")]
    public bool useTagFilter = false;
    public string playerTag = "Player";

    // Simpan state Rigidbody2D sebelumnya agar bisa dipulihkan saat keluar
    private readonly Dictionary<int, RigidbodyConstraints2D> savedConstraints = new Dictionary<int, RigidbodyConstraints2D>();
    private readonly Dictionary<int, bool> savedSimulated = new Dictionary<int, bool>();

    private void OnValidate()
    {
        var col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
        {
            // Disarankan memakai trigger; jangan dipaksa-edit saat edit-time, tapi set ke true demi kemudahan
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (useTagFilter && other.tag != playerTag) return;

        var pc = other.GetComponent<PlayerController>()
                 ?? other.GetComponentInParent<PlayerController>()
                 ?? other.GetComponentInChildren<PlayerController>();

        if (pc != null)
        {
            if (disableControl) pc.SetControllable(false);

            if (freezeMovement)
            {
                var rb = other.GetComponent<Rigidbody2D>() ?? other.GetComponentInParent<Rigidbody2D>() ?? other.GetComponentInChildren<Rigidbody2D>();
                if (rb != null)
                {
                    int id = rb.GetInstanceID();
                    if (!savedConstraints.ContainsKey(id)) savedConstraints[id] = rb.constraints;
                    if (!savedSimulated.ContainsKey(id)) savedSimulated[id] = rb.simulated;

                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                    rb.constraints = RigidbodyConstraints2D.FreezeAll;
                    rb.simulated = false;
                }
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (useTagFilter && other.tag != playerTag) return;

        var pc = other.GetComponent<PlayerController>()
                 ?? other.GetComponentInParent<PlayerController>()
                 ?? other.GetComponentInChildren<PlayerController>();

        if (pc != null)
        {
            if (disableControl) pc.SetControllable(true);

            if (freezeMovement)
            {
                var rb = other.GetComponent<Rigidbody2D>() ?? other.GetComponentInParent<Rigidbody2D>() ?? other.GetComponentInChildren<Rigidbody2D>();
                if (rb != null)
                {
                    int id = rb.GetInstanceID();
                    if (savedConstraints.ContainsKey(id)) rb.constraints = savedConstraints[id];
                    if (savedSimulated.ContainsKey(id)) rb.simulated = savedSimulated[id];

                    savedConstraints.Remove(id);
                    savedSimulated.Remove(id);
                }
            }
        }
    }
}
