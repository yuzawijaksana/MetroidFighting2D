// ============================================================
// SimpleFightCamera â€” Kamera gameplay custom TANPA Cinemachine:
// follow titik tengah kedua pemain (tag "Player") + zoom dinamis mengikuti
// jarak pemain + clamp posisi ke bounds map aktif (dari MapsController).
// Dipakai/dihubungkan ke: Main Camera (add component ini di sana),
// MapsController/GameStarter.ApplyCameraBounds -> SetBounds(Collider2D),
// TargetGroupManager tidak lagi diperlukan untuk kamera.
// Setup: Add Component ke Main Camera, slot bounds auto terisi saat match
// (via GameStarter.ApplyCameraBounds), atau drag manual untuk test cepat.
// ============================================================
using UnityEngine;

public class SimpleFightCamera : MonoBehaviour
{
    [Header("Targets (auto-detect via tag Player)")]
    [SerializeField] private string playerTag = "Player";

    [Header("Zoom")]
    [SerializeField, Tooltip("Zoom minimal (pemain berdekatan).")]
    private float minOrthoSize = 4f;
    [SerializeField, Tooltip("Zoom maksimal (pemain terpisah jauh).")]
    private float maxOrthoSize = 12f;
    [SerializeField, Tooltip("Ruang kosong di sekeliling pemain sebelum zoom out (unit).")]
    private float viewPadding = 3f;

    [Header("Pergerakan")]
    [SerializeField, Tooltip("Kehalusan ikut pemain (besar = cepat).")]
    private float followDamping = 6f;
    [SerializeField, Tooltip("Kehalusan zoom (besar = cepat).")]
    private float zoomDamping = 5f;

    [Header("Bounds (auto dari MapsController, boleh drag manual untuk test)")]
    [SerializeField] private Collider2D currentBounds;
    [SerializeField, Tooltip("Margin dari tepi bounds (unit).")]
    private float edgePadding = 0.5f;

    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        cam.orthographic = true; // Kamera fight 2D pasti ortho
    }

    // Dipanggil GameStarter.ApplyCameraBounds / MapsController saat ganti map.
    public void SetBounds(Collider2D newBounds)
    {
        currentBounds = newBounds;
    }

    private void LateUpdate()
    {
        Transform p1 = null;
        Transform p2 = null;

        // Ambil dua pemain pertama berdasarkan tag
        var players = GameObject.FindGameObjectsWithTag(playerTag);
        foreach (var p in players)
        {
            if (p1 == null) { p1 = p.transform; continue; }
            if (p2 == null) { p2 = p.transform; break; }
        }

        // Fallback: tanpa 2 pemain, kamera diam (bounds tetap di-clamp)
        Vector3 targetPos = transform.position;
        float targetSize = minOrthoSize;

        if (p1 != null && p2 != null)
        {
            // 1. Posisi: titik tengah kedua pemain
            Vector3 mid = (p1.position + p2.position) / 2f;
            targetPos = new Vector3(mid.x, mid.y, transform.position.z);

            // 2. Zoom: muat kedua pemain + padding, dibatasi min-max
            float distance = Vector2.Distance(p1.position, p2.position);
            float needed = (distance + viewPadding * 2f) / cam.aspect; // dibagi aspect: jarak horizontal butuh ortho lebih kecil
            targetSize = Mathf.Clamp(needed, minOrthoSize, maxOrthoSize);

            // Zoom juga tidak boleh melebihi bounds map (viewport harus muat di dalam bounds)
            if (currentBounds != null)
            {
                Bounds b = currentBounds.bounds;
                float maxByHeight = (b.size.y - edgePadding * 2f) / 2f;
                float maxByWidth = ((b.size.x - edgePadding * 2f) / 2f) / cam.aspect;
                targetSize = Mathf.Clamp(targetSize, minOrthoSize, Mathf.Min(maxOrthoSize, Mathf.Min(maxByHeight, maxByWidth)));
            }
        }

        // 3. Gerak halus menuju target
        transform.position = Vector3.Lerp(transform.position, targetPos, followDamping * Time.deltaTime);
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetSize, zoomDamping * Time.deltaTime);

        // 4. Clamp ke bounds map aktif (SELALU paling akhir â€” kamera tidak mungkin keluar)
        ClampToBounds();
    }

    private void ClampToBounds()
    {
        if (currentBounds == null || cam == null) return;

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        Bounds area = currentBounds.bounds;
        area.Expand(-edgePadding * 2f);

        float x = transform.position.x;
        float y = transform.position.y;

        // Viewport muat -> clamp ke tepi dalam bounds; lebih besar -> kunci tengah
        if (halfWidth * 2f <= area.size.x)
            x = Mathf.Clamp(x, area.min.x + halfWidth, area.max.x - halfWidth);
        else
            x = area.center.x;

        if (halfHeight * 2f <= area.size.y)
            y = Mathf.Clamp(y, area.min.y + halfHeight, area.max.y - halfHeight);
        else
            y = area.center.y;

        transform.position = new Vector3(x, y, transform.position.z);
    }
}
