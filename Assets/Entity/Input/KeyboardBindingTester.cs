// ============================================================
// KeyboardBindingTester â€” Tester input keyboard (saat ini kosong, hanya mencari
// RawInputHandler di scene).
// Dipakai/dihubungkan ke: RawInputHandler (dipanggil FindFirstObjectByType di file ini).
// ============================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class KeyboardBindingTester : MonoBehaviour
{
    private RawInputHandler rawInputHandler;

    private void Start()
    {
        rawInputHandler = Object.FindFirstObjectByType<RawInputHandler>();
        if (rawInputHandler == null)
        {
            Debug.LogError("RawInputHandler not found in the scene.");
        }
    }

    private void Update()
    {
        // Hapus semua kode pengujian binding dan mapping, karena tidak lagi diperlukan
    }
}
