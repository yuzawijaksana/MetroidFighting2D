// ============================================================
// PlayerIndicator — Indikator per player dengan 2 mode:
// 1. ONSCREEN: player terlihat di layar → marker di atas kepala player
//    (mengikuti posisi player, tanpa rotasi).
// 2. OFFSCREEN: player keluar view kamera → indikator di tepi layar
//    (posisi clamp + rotasi 8 arah + sprite preview), logika lama.
// Dipakai/dihubungkan ke: GameStarter memanggil UpdateTargets(); target objek bertag "Player",
// Camera utama, SpriteRenderer player, prefab indikator (child "CharacterPreview"),
// prefab onscreen (opsional; fallback = prefab offscreen tanpa rotasi).
// ============================================================
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class PlayerIndicator : MonoBehaviour
{
    [Header("Offscreen (tepi layar)")]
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

    [Header("Onscreen (di atas player)")]
    [Tooltip("Prefab marker on-screen PER PLAYER — index 0 = P1, index 1 = P2, dst. " +
             "Entry kosong / list kurang = fallback ke prefab offscreen tanpa rotasi.")]
    [SerializeField] private List<RectTransform> onscreenPrefabs = new List<RectTransform>();
    [Tooltip("Tinggi marker dari pivot player, sebagai fraksi tinggi layar (0.1 = 10% tinggi layar).")]
    [Range(0.02f, 0.3f)]
    [SerializeField] private float onscreenHeightFraction = 0.1f;

    private List<RectTransform> indicators = new List<RectTransform>();         // versi tepi layar
    private List<RectTransform> onscreenIndicators = new List<RectTransform>();  // versi di atas player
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
            RectTransform onscreenUI = onscreenIndicators[i];

            if (target == null)
            {
                if (indicatorUI != null) indicatorUI.gameObject.SetActive(false);
                if (onscreenUI != null) onscreenUI.gameObject.SetActive(false);
                continue;
            }

            Vector3 screenPosition = mainCamera.WorldToScreenPoint(target.position);
            // Di belakang kamera (z < 0) = dianggap offscreen juga
            bool isOffscreen = screenPosition.z < 0f
                || screenPosition.x < 0 || screenPosition.x > Screen.width
                || screenPosition.y < 0 || screenPosition.y > Screen.height;

            if (indicatorUI != null) indicatorUI.gameObject.SetActive(isOffscreen);
            if (onscreenUI != null) onscreenUI.gameObject.SetActive(!isOffscreen);

            if (isOffscreen)
            {
                UpdateEdgeIndicator(indicatorUI, target, screenPosition);
            }
            else if (onscreenUI != null)
            {
                UpdateOnscreenIndicator(onscreenUI, screenPosition);
            }
        }
    }

    public void UpdateTargets()
    {
        ClearIndicators();
        targets = FindTargets(playerTag).ToArray();
        for (int i = 0; i < targets.Length; i++)
        {
            indicators.Add(Instantiate(indicatorPrefab, transform));
            // Marker onscreen per player: index 0 = P1, 1 = P2, dst.
            // Kalau slot player ini kosong, fallback ke prefab offscreen (dipakai tanpa rotasi)
            RectTransform source = (i < onscreenPrefabs.Count && onscreenPrefabs[i] != null)
                ? onscreenPrefabs[i]
                : indicatorPrefab;
            onscreenIndicators.Add(Instantiate(source, transform));
            SetPlayerLabel(indicators[i], i + 1);
            SetPlayerLabel(onscreenIndicators[i], i + 1);
        }
        Debug.Log($"Player indicators updated with {targets.Length} targets.");
    }

    // Tulis label "P1"/"P2" di child "Label" kalau ada (TMP atau Text lama)
    private void SetPlayerLabel(RectTransform indicator, int playerNumber)
    {
        if (indicator == null) return;
        var labelTransform = indicator.Find("Label");
        if (labelTransform == null) return;

        var tmp = labelTransform.GetComponent<TMPro.TMP_Text>();
        if (tmp != null)
        {
            tmp.text = $"P{playerNumber}";
            return;
        }
        var legacy = labelTransform.GetComponent<Text>();
        if (legacy != null) legacy.text = $"P{playerNumber}";
    }

    private void ClearIndicators()
    {
        foreach (var indicator in indicators)
        {
            if (indicator != null)
                Destroy(indicator.gameObject);
        }
        indicators.Clear();
        foreach (var indicator in onscreenIndicators)
        {
            if (indicator != null)
                Destroy(indicator.gameObject);
        }
        onscreenIndicators.Clear();
    }

    private IEnumerable<Transform> FindTargets(string tag)
    {
        foreach (GameObject obj in GameObject.FindGameObjectsWithTag(tag))
        {
            yield return obj.transform;
        }
    }

    // ===== ONSCREEN: marker mengikuti player di atas kepalanya (tanpa rotasi) =====
    private void UpdateOnscreenIndicator(RectTransform onscreenUI, Vector3 screenPosition)
    {
        float offsetY = Screen.height * onscreenHeightFraction;
        onscreenUI.position = screenPosition + new Vector3(0f, offsetY, 0f);
        onscreenUI.rotation = Quaternion.identity; // Selalu tegak, beda dengan arrow tepi layar
    }

    // ===== OFFSCREEN: indikator di tepi layar (logika lama) =====
    private void UpdateEdgeIndicator(RectTransform indicatorUI, Transform target, Vector3 screenPosition)
    {
        if (indicatorUI == null) return;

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
