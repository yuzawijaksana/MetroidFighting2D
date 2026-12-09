// ============================================================
// ResolutionManager — UI pengaturan resolusi & fullscreen: cycle daftar resolusi,
// toggle fullscreen, dan update TextMeshProUGUI (dengan force layout rebuild).
// Dipakai/dihubungkan ke: Tombol UI settings (Previous/NextResolution, ApplyResolution,
// ToggleFullscreen, ApplyFullscreen), Screen API.
// ============================================================
using UnityEngine;
using TMPro;

public class ResolutionManager : MonoBehaviour
{
    [Header("Resolution Settings")]
    [Tooltip("Komponen teks yang menampilkan resolusi saat ini")]
    public TextMeshProUGUI resolutionText;
    
    [Tooltip("Resolusi yang tersedia")]
    public Resolution[] availableResolutions = new Resolution[]
    {
        new Resolution { width = 1280, height = 720 },
        new Resolution { width = 1600, height = 900 },
        new Resolution { width = 1920, height = 1080 },
        new Resolution { width = 2560, height = 1440 },
        new Resolution { width = 3840, height = 2160 }
    };
    
    [Header("Fullscreen Settings")]
    [Tooltip("Komponen teks yang menampilkan On/Off")]
    public TextMeshProUGUI fullscreenText;
    
    private int currentIndex = 0;
    private bool isFullscreen = true;

    [System.Serializable]
    public struct Resolution
    {
        public int width;
        public int height;
    }

    void Start()
    {
        // Cari resolusi saat ini dan set index
        int currentWidth = Screen.width;
        int currentHeight = Screen.height;
        
        for (int i = 0; i < availableResolutions.Length; i++)
        {
            if (availableResolutions[i].width == currentWidth && availableResolutions[i].height == currentHeight)
            {
                currentIndex = i;
                break;
            }
        }
        
        // Ambil state fullscreen saat ini
        isFullscreen = Screen.fullScreen;
        
        UpdateResolutionDisplay();
        UpdateFullscreenDisplay();
    }

    /// <summary>
    /// Pindah ke resolusi sebelumnya (dipanggil oleh Left Action)
    /// </summary>
    public void PreviousResolution()
    {
        currentIndex--;
        if (currentIndex < 0)
        {
            currentIndex = availableResolutions.Length - 1;
        }
        Debug.Log($"Previous Resolution: Index {currentIndex}");
        UpdateResolutionDisplay();
    }

    /// <summary>
    /// Pindah ke resolusi berikutnya (dipanggil oleh Right Action)
    /// </summary>
    public void NextResolution()
    {
        currentIndex++;
        if (currentIndex >= availableResolutions.Length)
        {
            currentIndex = 0;
        }
        Debug.Log($"Next Resolution: Index {currentIndex}");
        UpdateResolutionDisplay();
    }

    /// <summary>
    /// Terapkan resolusi yang sedang dipilih (dipanggil oleh Confirm Action)
    /// </summary>
    public void ApplyResolution()
    {
        Resolution selectedRes = availableResolutions[currentIndex];
        Screen.SetResolution(selectedRes.width, selectedRes.height, Screen.fullScreenMode);
        Debug.Log($"Resolution changed to {selectedRes.width}x{selectedRes.height}");
    }

    /// <summary>
    /// Toggle fullscreen (dipanggil oleh Left atau Right Action)
    /// </summary>
    public void ToggleFullscreen()
    {
        isFullscreen = !isFullscreen;
        Debug.Log($"Fullscreen toggled to: {(isFullscreen ? "On" : "Off")}");
        UpdateFullscreenDisplay();
    }

    /// <summary>
    /// Terapkan pengaturan fullscreen (dipanggil oleh Confirm Action)
    /// </summary>
    public void ApplyFullscreen()
    {
        Screen.fullScreen = isFullscreen;
        Debug.Log($"Fullscreen set to: {(isFullscreen ? "On" : "Off")}");
    }

    private void UpdateResolutionDisplay()
    {
        if (resolutionText != null)
        {
            Resolution currentRes = availableResolutions[currentIndex];
            resolutionText.text = $"{currentRes.width}x{currentRes.height}";
            Debug.Log($"Resolution display updated to: {currentRes.width}x{currentRes.height}");
            
            // Paksa update layout untuk memperbaiki spacing
            Canvas.ForceUpdateCanvases();
            RectTransform parentRect = resolutionText.rectTransform.parent as RectTransform;
            if (parentRect != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
            }
        }
        else
        {
            Debug.LogWarning("Resolution Text is not assigned!");
        }
    }

    private void UpdateFullscreenDisplay()
    {
        if (fullscreenText != null)
        {
            fullscreenText.text = isFullscreen ? "On" : "Off";
            Debug.Log($"Fullscreen display updated to: {fullscreenText.text}");
            
            // Paksa update layout untuk memperbaiki spacing
            Canvas.ForceUpdateCanvases();
            RectTransform parentRect = fullscreenText.rectTransform.parent as RectTransform;
            if (parentRect != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
            }
        }
        else
        {
            Debug.LogWarning("Fullscreen Text is not assigned!");
        }
    }
}
