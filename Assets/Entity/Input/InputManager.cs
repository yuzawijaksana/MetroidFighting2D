// ============================================================
// InputManager â€” Penghubung input: mengambil RawInputHandler di GameObject yang sama.
// Dipakai/dihubungkan ke: RawInputHandler (dipanggil GetComponent di file ini).
// ============================================================
using UnityEngine;

public class InputManager : MonoBehaviour
{
    private RawInputHandler rawInputHandler;

    private void Start()
    {
        rawInputHandler = GetComponent<RawInputHandler>();
        if (rawInputHandler == null)
        {
            Debug.LogError("RawInputHandler not found on InputManager.");
        }
    }
}
