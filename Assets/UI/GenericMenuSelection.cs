// ============================================================
// GenericMenuSelection — Navigasi menu generik (keyboard/gamepad/mouse) dengan indikator
//               pilihan di kiri-kanan, suara navigasi, dan aksi UnityEvent per tombol.
// Dipakai/dihubungkan ke: menu MainMenu/PlayMode/StoryMode/Options/Keybind (enum MenuType),
//               InputRebindingManager.Instance (mengambil GameInputs hasil rebinding),
//               tombol-tombol menu (UnityEvents, DynamicButtonBackground).
// ============================================================
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using TMPro;
using System.Collections;

public class GenericMenuSelection : MonoBehaviour
{
    public enum MenuType
    {
        MainMenu,
        PlayMode,
        StoryMode,
        Options,
        Keybind
    }

    [Header("Menu Context")]
    public MenuType menuType;

    [Header("Menu Buttons (Order matters)")]
    [Tooltip("Assign tombol-tombol menu secara berurutan. Tombol TERAKHIR harus tombol 'Back' agar ESC berfungsi.")]
    public GameObject[] menuButtons;

    [Header("Button Actions (Order must match buttons)")]
    [Tooltip("Assign UnityEvent untuk tiap tombol. Aksi TERAKHIR harus untuk tombol 'Back'.")]
    public UnityEvent[] buttonActions;
    [Tooltip("Opsional: Aksi yang terpicu saat menekan KIRI pada item menu (untuk pengaturan seperti resolusi)")]
    public UnityEvent[] leftActions;
    [Tooltip("Opsional: Aksi yang terpicu saat menekan KANAN pada item menu (untuk pengaturan seperti resolusi)")]
    public UnityEvent[] rightActions;

    [Header("Selection Indicator")]
    [Tooltip("Indikator yang muncul di kedua sisi item menu yang dipilih")]
    public GameObject selectionIndicator;
    [Tooltip("Offset dari tepi teks (X = jarak horizontal, Y = penyesuaian vertikal)")]
    public Vector2 indicatorOffset = new Vector2(5f, 0f);
    [Tooltip("Kecepatan animasi pergerakan indikator (semakin tinggi = semakin cepat)")]
    public float animationSpeed = 15f;
    [Tooltip("Izinkan pilihan menu memutar kembali (dari bawah ke atas dan sebaliknya)")]
    public bool wrapAround = true;

    [Header("Input Settings")]
    [Tooltip("Tombol keyboard untuk aksi konfirmasi")]
    public Key confirmKey = Key.Enter;
    [Tooltip("Tombol gamepad untuk aksi konfirmasi")]
    public string confirmButton = "buttonSouth"; // Tombol X
    [Tooltip("Tombol keyboard untuk aksi kembali")]
    public Key backKey = Key.Escape;
    [Tooltip("Tombol gamepad untuk aksi kembali")]
    public string backButton = "buttonEast"; // Tombol Circle

    [Header("Sound Settings")]
    [Tooltip("Efek suara saat mengonfirmasi pilihan (opsional)")]
    public AudioClip confirmSound;
    [Tooltip("Efek suara saat kembali (opsional)")]
    public AudioClip backSound;
    [Tooltip("Efek suara saat memindahkan pilihan (opsional)")]
    public AudioClip navigationSound;
    [Tooltip("Volume untuk suara menu")]
    [Range(0f, 1f)]
    public float soundVolume = 1f;

    private GameInputs gameInputs;
    private AudioSource audioSource;
    private GameObject leftIndicator;
    private GameObject rightIndicator;
    private Vector3 targetLeftPosition;
    private Vector3 targetRightPosition;
    private int selectedIndex = 0;
    private Vector3 lastMousePosition;
    private bool mouseMoved;
    private Vector2 previousMovement = Vector2.zero;

    void Start()
    {
        selectedIndex = 0; // Selalu mulai dari 0
        
        // Ambil atau tambahkan AudioSource untuk suara menu
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
        
        // Ambil sistem input dari InputRebindingManager untuk memakai rebinding
        var rebindManager = InputRebindingManager.Instance;
        if (rebindManager != null)
        {
            gameInputs = rebindManager.gameInputs;
        }
        else
        {
            Debug.LogWarning("InputRebindingManager not found! Menu controls may not reflect custom bindings.");
            gameInputs = new GameInputs();
        }
        gameInputs.Enable();
        
        // Buat indikator kiri dan kanan
        if (selectionIndicator != null)
        {
            // Gunakan yang asli sebagai indikator kanan
            rightIndicator = selectionIndicator;
            rightIndicator.SetActive(true);
            
            // Cari atau buat indikator kiri
            string leftIndicatorName = selectionIndicator.name + "_Left";
            Transform parent = selectionIndicator.transform.parent;
            
            // Cari indikator kiri yang sudah ada
            foreach (Transform child in parent)
            {
                if (child.gameObject.name == leftIndicatorName)
                {
                    leftIndicator = child.gameObject;
                    break;
                }
            }
            
            // Buat hanya jika tidak ditemukan
            if (leftIndicator == null)
            {
                leftIndicator = Instantiate(selectionIndicator, parent);
                leftIndicator.name = leftIndicatorName;
                
                // Balik indikator kiri secara horizontal
                RectTransform leftRect = leftIndicator.GetComponent<RectTransform>();
                if (leftRect != null)
                {
                    leftRect.localScale = new Vector3(-leftRect.localScale.x, leftRect.localScale.y, leftRect.localScale.z);
                }
            }
        }
        
        lastMousePosition = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector3.zero;
        mouseMoved = false;
        
        // Tunggu akhir frame agar semua layout group selesai menghitung posisi
        StartCoroutine(InitializeIndicators());
    }

    private System.Collections.IEnumerator InitializeIndicators()
    {
        // Tunggu satu frame agar layout group terinisialisasi
        yield return null;
        
        // Paksa rebuild layout jika ada layout group
        if (menuButtons.Length > 0 && menuButtons[0] != null)
        {
            Transform parent = menuButtons[0].transform.parent;
            if (parent != null)
            {
                var layoutGroup = parent.GetComponent<UnityEngine.UI.LayoutGroup>();
                if (layoutGroup != null)
                {
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(parent.GetComponent<RectTransform>());
                }
            }
        }
        
        HighlightSelection();
    }

    /// <summary>
    /// Paksa semua layout group rebuild segera. Panggil setelah perubahan SetActive.
    /// Bisa dipanggil dari UnityEvent pada aksi tombol.
    /// </summary>
    public void ForceLayoutUpdate()
    {
        Canvas.ForceUpdateCanvases();
        
        // Paksa rebuild semua layout group di menu ini
        if (menuButtons.Length > 0 && menuButtons[0] != null)
        {
            Transform parent = menuButtons[0].transform.parent;
            if (parent != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(parent.GetComponent<RectTransform>());
            }
        }
        
        // Perbarui posisi indikator setelah layout berubah
        HighlightSelection();
    }

    void OnEnable()
    {
        // Reset pilihan ke atas saat menu ditampilkan
        selectedIndex = 0;
        
        // Pastikan indikator ditampilkan saat menu menjadi aktif
        StartCoroutine(ShowIndicatorsDelayed());
    }
    
    private IEnumerator ShowIndicatorsDelayed()
    {
        // Tunggu satu frame untuk memastikan layout siap
        yield return null;
        
        if (leftIndicator != null)
        {
            leftIndicator.SetActive(true);
        }
        if (rightIndicator != null)
        {
            rightIndicator.SetActive(true);
        }
        
        HighlightSelection();
    }

    void OnDestroy()
    {
        // Bersihkan indikator kiri yang diduplikasi
        if (leftIndicator != null)
        {
            Destroy(leftIndicator);
        }
        
        if (gameInputs != null)
        {
            gameInputs.Disable();
            gameInputs.Dispose();
        }
    }

    void OnDisable()
    {
        // Sembunyikan indikator saat menu dinonaktifkan
        if (leftIndicator != null)
        {
            leftIndicator.SetActive(false);
        }
        if (rightIndicator != null)
        {
            rightIndicator.SetActive(false);
        }
    }

    void Update()
    {
        // Perbarui posisi indikator tiap frame untuk menangani perubahan resolusi
        UpdateIndicatorPositions();

        // Lacak pergerakan mouse (langsung)
        Vector3 currentMousePosition = Mouse.current != null ? Mouse.current.position.ReadValue() : lastMousePosition;
        mouseMoved = (currentMousePosition - lastMousePosition).sqrMagnitude > 0.01f * 0.01f;
        lastMousePosition = currentMousePosition;

        bool mouseClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        // Ambil input gerakan dari stik analog dan tombol hasil rebinding
        Vector2 movement = gameInputs.Player.Movement.ReadValue<Vector2>();
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        
        // Deteksi saat gerakan baru saja dimulai (bukan ditahan) untuk navigasi menu yang responsif
        bool upPressed = (movement.y > 0.5f && previousMovement.y <= 0.5f) || (gamepad != null && gamepad.dpad.up.wasPressedThisFrame);
        bool downPressed = (movement.y < -0.5f && previousMovement.y >= -0.5f) || (gamepad != null && gamepad.dpad.down.wasPressedThisFrame);
        bool leftPressed = (movement.x < -0.5f && previousMovement.x >= -0.5f) || (gamepad != null && gamepad.dpad.left.wasPressedThisFrame);
        bool rightPressed = (movement.x > 0.5f && previousMovement.x <= 0.5f) || (gamepad != null && gamepad.dpad.right.wasPressedThisFrame);
        
        // Simpan gerakan saat ini untuk frame berikutnya
        previousMovement = movement;
        
        // Tombol konfirmasi - dapat diatur di inspector (default: tombol X atau Enter)
        bool confirmPressed = (keyboard != null && keyboard[confirmKey].wasPressedThisFrame) ||
                             (gamepad != null && GetGamepadButton(gamepad, confirmButton));
        
        // Tombol kembali - dapat diatur di inspector (default: tombol Circle atau Escape)
        bool backPressed = (keyboard != null && keyboard[backKey].wasPressedThisFrame) ||
                          (gamepad != null && GetGamepadButton(gamepad, backButton));

        // Deteksi hover mouse hanya jika mouse bergerak frame ini
        if (mouseMoved)
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                if (menuButtons[i] == null) continue;
                var rectTransform = menuButtons[i].GetComponent<RectTransform>();
                if (rectTransform == null) continue;

                Vector2 localMousePosition;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform,
                    currentMousePosition,
                    null,
                    out localMousePosition
                );
                if (rectTransform.rect.Contains(localMousePosition))
                {
                    if (selectedIndex != i)
                    {
                        selectedIndex = i;
                        PlaySound(navigationSound);
                        HighlightSelection();
                    }
                    if (mouseClicked)
                    {
                        HandleSelectionByIndex(i);
                    }
                }
            }
        }

        // Navigasi atas - stik analog atau D-pad/tombol panah
        if ((movement.y > 0.5f && !IsMovementInputHeld()) || upPressed)
        {
            int nextIndex = selectedIndex;
            do
            {
                nextIndex--;
                if (nextIndex < 0)
                {
                    nextIndex = wrapAround ? menuButtons.Length - 1 : 0;
                    if (!wrapAround) break;
                }
            } while (menuButtons[nextIndex] == null && nextIndex != selectedIndex);
            
            if (menuButtons[nextIndex] != null)
            {
                selectedIndex = nextIndex;
                PlaySound(navigationSound);
                HighlightSelection();
            }
            SetMovementInputHeld(true);
        }
        // Navigasi bawah - stik analog atau D-pad/tombol panah
        else if ((movement.y < -0.5f && !IsMovementInputHeld()) || downPressed)
        {
            int nextIndex = selectedIndex;
            do
            {
                nextIndex++;
                if (nextIndex >= menuButtons.Length)
                {
                    nextIndex = wrapAround ? 0 : menuButtons.Length - 1;
                    if (!wrapAround) break;
                }
            } while (menuButtons[nextIndex] == null && nextIndex != selectedIndex);
            
            if (menuButtons[nextIndex] != null)
            {
                selectedIndex = nextIndex;
                PlaySound(navigationSound);
                HighlightSelection();
            }
            SetMovementInputHeld(true);
        }
        else if (Mathf.Abs(movement.y) < 0.1f && !upPressed && !downPressed)
        {
            SetMovementInputHeld(false);
        }

        // Aksi horizontal (kiri/kanan untuk mengubah pengaturan)
        if (leftPressed && leftActions != null && selectedIndex < leftActions.Length && leftActions[selectedIndex] != null)
        {
            PlaySound(navigationSound);
            leftActions[selectedIndex].Invoke();
        }
        
        if (rightPressed && rightActions != null && selectedIndex < rightActions.Length && rightActions[selectedIndex] != null)
        {
            PlaySound(navigationSound);
            rightActions[selectedIndex].Invoke();
        }

        // Konfirmasi pilihan (tombol Triangle atau Enter)
        if (menuButtons[selectedIndex] != null && confirmPressed)
        {
            PlaySound(confirmSound);
            StartCoroutine(DelayedAction(buttonActions[selectedIndex]));
        }
        
        // Tombol kembali (tombol Circle atau Escape) - memicu aksi tombol terakhir
        // Jangan izinkan kembali di Main Menu
        if (backPressed && menuType != MenuType.MainMenu)
        {
            PlaySound(backSound);
            int backIndex = menuButtons.Length - 1;
            if (backIndex >= 0 && menuButtons[backIndex] != null && buttonActions != null && backIndex < buttonActions.Length && buttonActions[backIndex] != null)
            {
                StartCoroutine(DelayedAction(buttonActions[backIndex]));
            }
        }

    }

    private bool GetGamepadButton(Gamepad gamepad, string buttonName)
    {
        switch (buttonName)
        {
            case "buttonSouth": return gamepad.buttonSouth.wasPressedThisFrame;
            case "buttonEast": return gamepad.buttonEast.wasPressedThisFrame;
            case "buttonWest": return gamepad.buttonWest.wasPressedThisFrame;
            case "buttonNorth": return gamepad.buttonNorth.wasPressedThisFrame;
            default: return false;
        }
    }

    private bool isMovementHeld = false;
    
    private bool IsMovementInputHeld()
    {
        return isMovementHeld;
    }
    
    private void SetMovementInputHeld(bool held)
    {
        isMovementHeld = held;
    }

    private void HandleSelectionByIndex(int index)
    {
        // Logika sebenarnya untuk apa yang terjadi saat memilih/mengeklik tombol
        // TIDAK ada di skrip ini. Sebagai gantinya, assign UnityEvent di Inspector
        // untuk tiap tombol (pada array buttonActions).
        //
        // Contohnya, di MainMenu, Anda bisa assign:
        //   - Play: SetActive(playGrid, true), SetActive(mainMenuGrid, false)
        //   - Options: SetActive(optionsGrid, true), SetActive(mainMenuGrid, false)
        //   - Exit: Application.Quit()
        //
        // Di PlayMode, Anda bisa assign:
        //   - Local: SetActive(characterSelectionPanel, true), SetActive(playGrid, false)
        //   - Online: Tampilkan popup "Coming Soon", dsb.
        //   - Back: SetActive(playGrid, true), SetActive(thisMenu, false)
        //
        // Skrip ini hanya memanggil UnityEvent untuk indeks terpilih:
        if (buttonActions != null && index < buttonActions.Length && buttonActions[index] != null)
        {
            // Jalankan aksi tombol segera
            buttonActions[index].Invoke();
        }
    }

    private IEnumerator DelayedAction(UnityEvent action)
    {
        // Tunggu sebentar agar suara sempat diputar sebelum transisi menu
        yield return new WaitForSeconds(0.1f);
        
        if (action != null)
        {
            action.Invoke();
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, soundVolume);
        }
        else
        {
            if (audioSource == null) Debug.LogWarning("AudioSource is null!");
            if (clip == null) Debug.LogWarning("AudioClip is null!");
        }
    }

    private void HighlightSelection()
    {
        // Hitung posisi tujuan saat pilihan berubah
        if (leftIndicator != null && rightIndicator != null && selectedIndex >= 0 && selectedIndex < menuButtons.Length && menuButtons[selectedIndex] != null)
        {
            leftIndicator.SetActive(true);
            rightIndicator.SetActive(true);
            
            TextMeshProUGUI buttonText = menuButtons[selectedIndex].GetComponentInChildren<TextMeshProUGUI>();
            
            if (buttonText != null)
            {
                // Paksa update agar mendapatkan render teks yang akurat
                buttonText.ForceMeshUpdate();
                
                RectTransform textRect = buttonText.GetComponent<RectTransform>();
                
                // Ambil sudut dunia (world corners) dari rect teks
                Vector3[] textCorners = new Vector3[4];
                textRect.GetWorldCorners(textCorners);
                
                // textCorners: 0 = kiri-bawah, 1 = kiri-atas, 2 = kanan-atas, 3 = kanan-bawah
                float leftEdgeX = textCorners[0].x; // Tepi kiri
                float rightEdgeX = textCorners[2].x; // Tepi kanan
                float centerY = (textCorners[0].y + textCorners[1].y) / 2f;
                
                // Gunakan offset yang tidak bergantung resolusi, berdasarkan reference resolution canvas
                Canvas canvas = buttonText.canvas;
                CanvasScaler canvasScaler = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
                float scaleFactor = 1f;
                
                if (canvasScaler != null && canvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    // Hitung skala berdasarkan reference resolution
                    float referenceWidth = canvasScaler.referenceResolution.x;
                    float currentWidth = Screen.width;
                    scaleFactor = currentWidth / referenceWidth;
                }
                
                float spacingX = indicatorOffset.x * scaleFactor;
                float spacingY = indicatorOffset.y * scaleFactor;
                
                // Set posisi tujuan (akan di-lerp di UpdateIndicatorPositions)
                targetRightPosition = new Vector3(
                    rightEdgeX + spacingX,
                    centerY + spacingY,
                    textRect.position.z
                );
                
                targetLeftPosition = new Vector3(
                    leftEdgeX - spacingX,
                    centerY + spacingY,
                    textRect.position.z
                );
            }
        }
        else if (leftIndicator != null && rightIndicator != null)
        {
            leftIndicator.SetActive(false);
            rightIndicator.SetActive(false);
        }
    }

    private void UpdateIndicatorPositions()
    {
        // Animasikan indikator secara halus menuju posisi tujuan tiap frame
        if (leftIndicator != null && rightIndicator != null && leftIndicator.activeSelf)
        {
            RectTransform leftRect = leftIndicator.GetComponent<RectTransform>();
            RectTransform rightRect = rightIndicator.GetComponent<RectTransform>();
            
            if (leftRect != null && rightRect != null)
            {
                // Hitung ulang posisi tujuan untuk menangani perubahan resolusi
                if (selectedIndex >= 0 && selectedIndex < menuButtons.Length && menuButtons[selectedIndex] != null)
                {
                    TextMeshProUGUI buttonText = menuButtons[selectedIndex].GetComponentInChildren<TextMeshProUGUI>();
                    if (buttonText != null)
                    {
                        buttonText.ForceMeshUpdate();
                        RectTransform textRect = buttonText.GetComponent<RectTransform>();
                        
                        Vector3[] textCorners = new Vector3[4];
                        textRect.GetWorldCorners(textCorners);
                        
                        float leftEdgeX = textCorners[0].x;
                        float rightEdgeX = textCorners[2].x;
                        float centerY = (textCorners[0].y + textCorners[1].y) / 2f;
                        
                        // Hitung ulang faktor skala
                        Canvas canvas = buttonText.canvas;
                        CanvasScaler canvasScaler = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
                        float scaleFactor = 1f;
                        
                        if (canvasScaler != null && canvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                        {
                            float referenceWidth = canvasScaler.referenceResolution.x;
                            float currentWidth = Screen.width;
                            scaleFactor = currentWidth / referenceWidth;
                        }
                        
                        float spacingX = indicatorOffset.x * scaleFactor;
                        float spacingY = indicatorOffset.y * scaleFactor;
                        
                        targetRightPosition = new Vector3(
                            rightEdgeX + spacingX,
                            centerY + spacingY,
                            textRect.position.z
                        );
                        
                        targetLeftPosition = new Vector3(
                            leftEdgeX - spacingX,
                            centerY + spacingY,
                            textRect.position.z
                        );
                    }
                }
                
                // Lerp menuju posisi tujuan
                leftRect.position = Vector3.Lerp(leftRect.position, targetLeftPosition, Time.deltaTime * animationSpeed);
                rightRect.position = Vector3.Lerp(rightRect.position, targetRightPosition, Time.deltaTime * animationSpeed);
            }
        }
    }
}
