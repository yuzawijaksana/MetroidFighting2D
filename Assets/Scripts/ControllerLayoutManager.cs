// ============================================================
// ControllerLayoutManager — Singleton (DontDestroyOnLoad). Mengatur tampilan nama
// tombol Xbox vs PlayStation, auto-deteksi gamepad, dan simpan preferensi ke PlayerPrefs.
// Dipakai/dihubungkan ke: KeyboardBindingUI (RefreshAllControllerUIs), InputSystem.onActionChange.
// ============================================================
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Mengelola tampilan layout controller (nama tombol Xbox vs PlayStation).
/// Bisa auto-deteksi atau di-toggle manual antar layout.
/// </summary>
public class ControllerLayoutManager : MonoBehaviour
{
    public static ControllerLayoutManager Instance { get; private set; }

    public enum ControllerLayout
    {
        Xbox,
        PlayStation
    }

    [Header("Controller Layout Settings")]
    [SerializeField] private ControllerLayout currentLayout = ControllerLayout.Xbox;
    [SerializeField] private bool autoDetect = true;

    [Header("Optional: Display Current Layout")]
    [SerializeField] private TextMeshProUGUI layoutDisplayText;

    private const string LAYOUT_SAVE_KEY = "ControllerLayout";

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadLayout();
            
            if (autoDetect)
            {
                DetectControllerLayout();
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        UpdateLayoutDisplay();
        
        if (autoDetect)
        {
            // Dengarkan perubahan perangkat input
            InputSystem.onActionChange += OnActionChange;
            
            // Cek perubahan controller secara berkala
            InvokeRepeating(nameof(DetectControllerLayout), 0.5f, 0.5f);
        }
    }
    
    void OnDestroy()
    {
        if (autoDetect)
        {
            InputSystem.onActionChange -= OnActionChange;
        }
    }
    
    private void OnActionChange(object obj, InputActionChange change)
    {
        if (change == InputActionChange.ActionPerformed)
        {
            DetectControllerLayout();
        }
    }

    /// <summary>
    /// Auto-deteksi jenis controller dari gamepad yang terhubung
    /// </summary>
    private void DetectControllerLayout()
    {
        var gamepad = Gamepad.current;
        
        if (gamepad != null)
        {
            string interfaceName = gamepad.device.description.interfaceName.ToLower();
            string deviceName = gamepad.device.description.product.ToLower();
            
            ControllerLayout detectedLayout;
            
            // Untuk controller pihak ketiga, cek interface dulu, lalu nama perangkat
            if (interfaceName.Contains("xinput"))
            {
                // XInput = controller bergaya Xbox
                detectedLayout = ControllerLayout.Xbox;
            }
            else if (deviceName.Contains("xbox") || deviceName.Contains("360") || deviceName.Contains("one"))
            {
                // Nama perangkat menyebut Xbox
                detectedLayout = ControllerLayout.Xbox;
            }
            else if (deviceName.Contains("playstation") || deviceName.Contains("dualshock") || deviceName.Contains("dualsense") || 
                     deviceName.Contains("ps4") || deviceName.Contains("ps5"))
            {
                // Nama perangkat menyebut PlayStation
                detectedLayout = ControllerLayout.PlayStation;
            }
            else
            {
                // Controller pihak ketiga yang tidak dikenal - default ke Xbox (lebih umum)
                // User bisa men-toggle manual jika perlu
                detectedLayout = ControllerLayout.Xbox;
            }
            
            if (detectedLayout != currentLayout)
            {
                currentLayout = detectedLayout;
                UpdateLayoutDisplay();
                RefreshAllControllerUIs();
            }
        }
    }

    /// <summary>
    /// Toggle manual antara layout Xbox dan PlayStation
    /// </summary>
    public void ToggleLayout()
    {
        currentLayout = currentLayout == ControllerLayout.Xbox ? ControllerLayout.PlayStation : ControllerLayout.Xbox;
        SaveLayout();
        UpdateLayoutDisplay();
        RefreshAllControllerUIs();
    }

    /// <summary>
    /// Set layout tertentu
    /// </summary>
    public void SetLayout(ControllerLayout layout)
    {
        currentLayout = layout;
        SaveLayout();
        UpdateLayoutDisplay();
        RefreshAllControllerUIs();
    }

    /// <summary>
    /// Ambil nama tampilan untuk tombol gamepad berdasarkan layout saat ini
    /// </summary>
    public string GetButtonDisplayName(string bindingPath)
    {
        if (string.IsNullOrEmpty(bindingPath))
            return "Not Bound";

        // Tangani berbagai format binding path
        string path = bindingPath.ToLower();

        if (currentLayout == ControllerLayout.PlayStation)
        {
            // Nama tombol PlayStation
            if (path.Contains("buttonsouth")) return "Cross (✕)";
            if (path.Contains("buttoneast")) return "Circle (○)";
            if (path.Contains("buttonwest")) return "Square (□)";
            if (path.Contains("buttonnorth")) return "Triangle (△)";
            if (path.Contains("leftshoulder")) return "L1";
            if (path.Contains("rightshoulder")) return "R1";
            if (path.Contains("lefttrigger")) return "L2";
            if (path.Contains("righttrigger")) return "R2";
            if (path.Contains("leftstickpress")) return "L3";
            if (path.Contains("rightstickpress")) return "R3";
            if (path.Contains("start")) return "Options";
            if (path.Contains("select")) return "Share";
            if (path.Contains("dpad/up")) return "D-Pad Up";
            if (path.Contains("dpad/down")) return "D-Pad Down";
            if (path.Contains("dpad/left")) return "D-Pad Left";
            if (path.Contains("dpad/right")) return "D-Pad Right";
            if (path.Contains("leftstick")) return "Left Stick";
            if (path.Contains("rightstick")) return "Right Stick";
        }
        else // Layout Xbox
        {
            // Nama tombol Xbox
            if (path.Contains("buttonsouth")) return "A";
            if (path.Contains("buttoneast")) return "B";
            if (path.Contains("buttonwest")) return "X";
            if (path.Contains("buttonnorth")) return "Y";
            if (path.Contains("leftshoulder")) return "LB";
            if (path.Contains("rightshoulder")) return "RB";
            if (path.Contains("lefttrigger")) return "LT";
            if (path.Contains("righttrigger")) return "RT";
            if (path.Contains("leftstickpress")) return "LS";
            if (path.Contains("rightstickpress")) return "RS";
            if (path.Contains("start")) return "Menu";
            if (path.Contains("select")) return "View";
            if (path.Contains("dpad/up")) return "D-Pad Up";
            if (path.Contains("dpad/down")) return "D-Pad Down";
            if (path.Contains("dpad/left")) return "D-Pad Left";
            if (path.Contains("dpad/right")) return "D-Pad Right";
            if (path.Contains("leftstick")) return "Left Stick";
            if (path.Contains("rightstick")) return "Right Stick";
        }

        // Fallback ke tampilan default
        return bindingPath;
    }

    /// <summary>
    /// Perbarui teks tampilan layout
    /// </summary>
    private void UpdateLayoutDisplay()
    {
        if (layoutDisplayText != null)
        {
            layoutDisplayText.text = currentLayout == ControllerLayout.Xbox ? "Xbox" : "PlayStation";
        }
    }

    /// <summary>
    /// Refresh semua komponen KeyboardBindingUI untuk memperbarui nama tombol
    /// </summary>
    private void RefreshAllControllerUIs()
    {
        var allBindingUIs = FindObjectsOfType<KeyboardBindingUI>();
        int refreshedCount = 0;
        
        foreach (var bindingUI in allBindingUIs)
        {
            if (bindingUI.isGamepad)
            {
                bindingUI.UpdateKeyDisplay();
                refreshedCount++;
            }
        }
    }

    /// <summary>
    /// Simpan preferensi layout
    /// </summary>
    private void SaveLayout()
    {
        PlayerPrefs.SetInt(LAYOUT_SAVE_KEY, (int)currentLayout);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Muat preferensi layout
    /// </summary>
    private void LoadLayout()
    {
        if (PlayerPrefs.HasKey(LAYOUT_SAVE_KEY))
        {
            currentLayout = (ControllerLayout)PlayerPrefs.GetInt(LAYOUT_SAVE_KEY);
        }
    }

    public ControllerLayout CurrentLayout => currentLayout;
}
