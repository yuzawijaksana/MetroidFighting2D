// ============================================================
// CameraBoundsClamp â€” Alternatif CinemachineConfiner2D: membatasi posisi
// kamera secara manual SETELAH CinemachineBrain selesai menggerakkan kamera.
// Dipasang di GameObject yang sama dengan CinemachineBrain (kamera utama).
// Dipakai/dihubungkan ke: MapsController / GameStarter.ApplyCameraBounds ->
// SetBounds(Collider2D) saat ganti map; PolygonCollider2D CameraBounds tiap map.
// PENTING: DefaultExecutionOrder(99999) memastikan clamp jalan PALING AKHIR â€”
// setelah CinemachineBrain menulis posisi â€” jadi tidak ada yang menimpa hasil clamp.
// ============================================================
using UnityEngine;

[DefaultExecutionOrder(99999)]
public class CameraBoundsClamp : MonoBehaviour
{
    [Header("Bounds (Assign di Inspector)")]
    [Tooltip("Collider area (Polygon/Box) batas kamera. Diganti otomatis saat ganti map.")]
    [SerializeField] private Collider2D currentBounds;

    [Tooltip("Margin dari tepi bounds (unit).")]
    [SerializeField] private float edgePadding = 0.5f;

    private Camera cam;

    private void Start()
    {
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    // Ganti bounds saat pindah map (dipanggil MapsController / GameStarter).
    public void SetBounds(Collider2D newBounds)
    {
        currentBounds = newBounds;
    }

    // Jalan SETELAH CinemachineBrain menulis posisi kamera (execution order 99999)
    private void LateUpdate()
    {
        if (currentBounds == null || cam == null) return;

        // Half-size viewport kamera ortho (tinggi = ortho size, lebar = ortho * aspect)
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        // Area bounds dalam world space, dikurangi padding tepi
        Bounds area = currentBounds.bounds;
        area.Expand(-edgePadding * 2f);

        float clampedX = transform.position.x;
        float clampedY = transform.position.y;

        // Viewport muat -> clamp ke tepi dalam bounds; lebih besar -> kunci tengah bounds
        if (halfWidth * 2f <= area.size.x)
            clampedX = Mathf.Clamp(transform.position.x, area.min.x + halfWidth, area.max.x - halfWidth);
        else
            clampedX = area.center.x;

        if (halfHeight * 2f <= area.size.y)
            clampedY = Mathf.Clamp(transform.position.y, area.min.y + halfHeight, area.max.y - halfHeight);
        else
            clampedY = area.center.y;

        transform.position = new Vector3(clampedX, clampedY, transform.position.z);
    }
}
