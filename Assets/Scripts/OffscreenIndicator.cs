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
    public float edgePadding = 50f;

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
        // Clamp posisi ke tepi layar
        screenPosition.x = Mathf.Clamp(screenPosition.x, edgePadding, Screen.width - edgePadding);
        screenPosition.y = Mathf.Clamp(screenPosition.y, edgePadding, Screen.height - edgePadding);
        indicatorUI.position = screenPosition;

        // Rotasikan indikator agar mengarah ke target
        Vector3 direction = (target.position - mainCamera.transform.position).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        indicatorUI.rotation = Quaternion.Euler(0, 0, angle - 90);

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
                    bool isFacingRight = target.localScale.x > 0;
                    characterPreviewImage.rectTransform.localScale = new Vector3(isFacingRight ? 1 : -1, 1, 1); // Balik berdasarkan arah hadap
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