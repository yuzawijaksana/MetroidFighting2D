// ============================================================
// OffscreenIndicator — Menampilkan indikator di tepi layar untuk player yang keluar
// dari view kamera (posisi clamp + rotasi mengarah ke target + sprite preview).
// Dipakai/dihubungkan ke: GameStarter memanggil UpdateTargets(); target objek bertag "Player",
// Camera utama, SpriteRenderer player, prefab indikator (child "CharacterPreview").
// ============================================================
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class OffscreenIndicator : MonoBehaviour
{
    [Header("Indicator Settings")]
    public RectTransform indicatorPrefab;
    public string playerTag = "Player";
    public Camera mainCamera;
    public float edgePadding = 75f;
    [Header("Preview Size")]
    [Tooltip("Tinggi preview karakter sebagai fraksi dari tinggi indicator (0.5 = setengah ring).")]
    [Range(0.3f, 1f)]
    public float previewScale = 0.6f;
    [Header("Diagonal Indicator")]
    [Tooltip("Fraksi lebar layar: pemain harus keluar sejauh ini di KEDUA sumbu (horizontal & vertikal) agar indicator jadi diagonal.")]
    [Range(0f, 1f)]
    public float diagonalThresholdFraction = 0.15f;

    private List<RectTransform> indicators = new List<RectTransform>();
    private Transform[] targets;

    private void Start()
    {
        UpdateTargets();
    }

    private void Update()
    {
        if (mainCamera == null || targets == null) return;

        for (int i = 0; i < targets.Length; i++)
        {
            Transform target = targets[i];
            RectTransform indicatorUI = indicators[i];

            if (target == null)
            {
                indicatorUI.gameObject.SetActive(false);
                continue;
            }

            Vector3 screenPosition = mainCamera.WorldToScreenPoint(target.position);
            bool isOffscreen = screenPosition.x < 0 || screenPosition.x > Screen.width || screenPosition.y < 0 || screenPosition.y > Screen.height;

            indicatorUI.gameObject.SetActive(isOffscreen);

            if (isOffscreen)
            {
                UpdateIndicator(indicatorUI, target, screenPosition);
            }
        }
    }

    public void UpdateTargets()
    {
        ClearIndicators();
        targets = FindTargets(playerTag).ToArray();
        foreach (Transform target in targets)
        {
            indicators.Add(Instantiate(indicatorPrefab, transform));
        }
        Debug.Log($"Offscreen indicators updated with {targets.Length} targets.");
    }

    private void ClearIndicators()
    {
        foreach (var indicator in indicators)
        {
            if (indicator != null)
                Destroy(indicator.gameObject);
        }
        indicators.Clear();
    }

    private IEnumerable<Transform> FindTargets(string tag)
    {
        foreach (GameObject obj in GameObject.FindGameObjectsWithTag(tag))
        {
            yield return obj.transform;
        }
    }

    private void UpdateIndicator(RectTransform indicatorUI, Transform target, Vector3 screenPosition)
    {
        // Simpan posisi asli sebelum di-clamp (untuk menentukan sisi keluar yang dominan)
        Vector3 originalPos = screenPosition;

        // Clamp posisi ke tepi layar
        screenPosition.x = Mathf.Clamp(screenPosition.x, edgePadding, Screen.width - edgePadding);
        screenPosition.y = Mathf.Clamp(screenPosition.y, edgePadding, Screen.height - edgePadding);
        indicatorUI.position = screenPosition;

        // Rotasi indicator: SNAP 8 ARAH (4 utama + 4 diagonal) dengan threshold.
        // Diagonal aktif jika kedua sisi (horizontal & vertikal) keduanya melewati
        // diagonalThreshold fraksi layar — kalau tidak, pakai arah dominan (4 arah).
        float overX = Mathf.Max(0f - originalPos.x, originalPos.x - Screen.width); // seberapa jauh keluar horizontal
        float overY = Mathf.Max(0f - originalPos.y, originalPos.y - Screen.height); // seberapa jauh keluar vertikal

        // Kedua sisi keluar sekedar ini (fraksi layar) → diagonal
        float diagonalThreshold = diagonalThresholdFraction * Screen.width;

        float angle;
        if (overX > diagonalThreshold && overY > diagonalThreshold)
        {
            // ===== DIAGONAL =====
            bool left = originalPos.x <= Screen.width / 2f;
            bool bottom = originalPos.y <= Screen.height / 2f;
            angle = (left, bottom) switch
            {
                (true, true) => -135f,   // kiri-bawah
                (true, false) => 135f,   // kiri-atas
                (false, true) => -45f,   // kanan-bawah
                (false, false) => -45f + 90f, // kanan-atas = 45
            };
        }
        else
        {
            // ===== 4 ARAH UTAMA =====
            if (overX >= overY)
            {
                // Dominan horizontal: kiri / kanan
                angle = (originalPos.x <= Screen.width / 2f) ? 180f : 0f;
            }
            else
            {
                // Dominan vertikal: atas / bawah
                angle = (originalPos.y <= Screen.height / 2f) ? -90f : 90f;
            }
        }
        indicatorUI.rotation = Quaternion.Euler(0, 0, angle);

        // Perbarui rotasi sprite karakter agar sesuai dengan prefab
        Transform characterPreviewTransform = indicatorUI.Find("CharacterPreview");
        if (characterPreviewTransform != null)
        {
            Image characterPreviewImage = characterPreviewTransform.GetComponent<Image>();
            if (characterPreviewImage != null)
            {
                SpriteRenderer targetSpriteRenderer = target.GetComponentInChildren<SpriteRenderer>();
                if (targetSpriteRenderer != null && targetSpriteRenderer.sprite != null)
                {
                    characterPreviewImage.sprite = targetSpriteRenderer.sprite; // Assign sprite-nya
                    characterPreviewImage.enabled = true; // Pastikan image aktif

                    // Samakan ukuran preview dengan ring: SetNativeSize dulu (pakai resolusi asli sprite),
                    // lalu skala supaya TINGGI preview = tinggi ring × previewScale
                    characterPreviewImage.SetNativeSize();
                    float ringHeight = indicatorUI.rect.height;
                    float scale = (ringHeight * previewScale) / characterPreviewImage.rectTransform.rect.height;
                    bool isFacingRight = target.localScale.x > 0;
                    characterPreviewImage.rectTransform.localScale = new Vector3(isFacingRight ? scale : -scale, scale, 1f); // Balik berdasarkan arah hadap
                    characterPreviewImage.rectTransform.rotation = targetSpriteRenderer.transform.rotation; // Samakan rotasi dengan prefab
                }
                else
                {
                    Debug.LogWarning($"SpriteRenderer or sprite not found on target {target.name}. Disabling character preview.");
                    characterPreviewImage.enabled = false; // Nonaktifkan image jika tidak ada sprite
                }
            }
            else
            {
                Debug.LogWarning("CharacterPreview Image component not found in indicator.");
            }
        }
        else
        {
            Debug.LogWarning("CharacterPreview transform not found in indicator.");
        }
    }
}