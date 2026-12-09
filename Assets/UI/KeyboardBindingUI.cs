// ============================================================
// KeyboardBindingUI — Binding satu aksi input: menampilkan tombol saat ini dan
//               memproses rebind interaktif (termasuk tukar binding ganda).
// Dipakai/dihubungkan ke: InputRebindingManager.Instance (GameInputs, simpan/load override),
//               KeyBindingsMenu, ControllerLayoutManager (nama tombol gamepad).
// ============================================================
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;

/// <summary>
/// Menangani binding keyboard individual untuk aksi tertentu
/// Menampilkan tombol saat ini dan memungkinkan rebinding
/// </summary>
public class KeyboardBindingUI : MonoBehaviour
{
    [Header("Action to Bind")]
    [Tooltip("Nama aksi di GameInputs (mis. 'Movement', 'Jump', 'Attack')")]
    public string actionName;
    
    [Tooltip("Indeks binding untuk aksi ini (biasanya 0 untuk keyboard, 1 untuk gamepad)")]
    public int bindingIndex = 0;
    
    [Tooltip("Apakah ini binding gamepad? Jika true, input keyboard akan dikecualikan saat rebinding")]
    public bool isGamepad = false;

    [Header("UI References")]
    public TextMeshProUGUI keyDisplayText;
    public GameObject pressAnyKeyUI;

    private InputRebindingManager rebindManager;
    private InputAction currentAction;
    private bool isWaitingForKey = false;

    void Start()
    {
        rebindManager = InputRebindingManager.Instance;
        if (rebindManager == null)
        {
            Debug.LogError("InputRebindingManager not found!");
            return;
        }

        // Sembunyikan UI "Press Any Key" di awal
        if (pressAnyKeyUI != null)
        {
            pressAnyKeyUI.SetActive(false);
        }
        
        // Perbarui tampilan setelah jeda singkat agar GameInputs terinisialisasi
        StartCoroutine(DelayedDisplayUpdate());
    }

    void OnEnable()
    {
        // Perbarui tampilan saat menu diaktifkan
        if (rebindManager != null && rebindManager.gameInputs != null)
        {
            UpdateKeyDisplay();
        }
    }
    
    private IEnumerator DelayedDisplayUpdate()
    {
        // Tunggu satu frame agar InputRebindingManager selesai terinisialisasi
        yield return null;
        UpdateKeyDisplay();
    }

    /// <summary>
    /// Panggil metode ini dari Unity Editor (UnityEvent saat tombol ditekan)
    /// Memulai proses rebinding
    /// </summary>
    public void StartRebind()
    {
        if (rebindManager == null || isWaitingForKey)
            return;

        StartCoroutine(RebindKey());
    }

    private IEnumerator RebindKey()
    {
        isWaitingForKey = true;

        // Tampilkan UI "Press Any Key to Bind"
        if (pressAnyKeyUI != null)
        {
            pressAnyKeyUI.SetActive(true);
        }

        // Ambil aksinya
        currentAction = GetInputAction(actionName);
        if (currentAction == null)
        {
            Debug.LogError($"Action {actionName} not found!");
            isWaitingForKey = false;
            if (pressAnyKeyUI != null)
            {
                pressAnyKeyUI.SetActive(false);
            }
            yield break;
        }

        // Nonaktifkan aksi sebelum rebinding
        currentAction.Disable();

        // Mulai rebinding interaktif
        var rebindOperation = currentAction.PerformInteractiveRebinding(bindingIndex);
        
        // Kecualikan kontrol yang sesuai berdasarkan tipe binding
        if (isGamepad)
        {
            rebindOperation.WithControlsExcluding("Keyboard").WithControlsExcluding("Mouse");
        }
        else
        {
            rebindOperation.WithControlsExcluding("Mouse");
        }
        
        rebindOperation.OnMatchWaitForAnother(0.1f)
            .OnComplete(operation =>
            {
                // Ambil path binding baru yang baru saja di-assign
                string newBindingPath = currentAction.bindings[bindingIndex].overridePath;
                if (string.IsNullOrEmpty(newBindingPath))
                {
                    newBindingPath = currentAction.bindings[bindingIndex].path;
                }
                
                Debug.Log($"New binding path for {actionName}: {newBindingPath}");
                
                // Periksa apakah tombol ini sudah terikat ke aksi lain dan tukar bila perlu
                HandleDuplicateBinding(newBindingPath);
                
                // Simpan binding saat ini
                rebindManager.SaveBindingOverride(actionName, bindingIndex, currentAction.bindings[bindingIndex].overridePath);
                
                // Aktifkan kembali aksinya
                currentAction.Enable();
                operation.Dispose();
                
                // Tunggu satu frame lalu refresh semua UI
                StartCoroutine(RefreshAllUIsDelayed());
                
                // Sembunyikan UI "Press Any Key"
                if (pressAnyKeyUI != null)
                {
                    pressAnyKeyUI.SetActive(false);
                }
                
                isWaitingForKey = false;
                
                Debug.Log($"Bound {actionName} to {GetCurrentKeyName()}");
            })
            .OnCancel(operation =>
            {
                currentAction.Enable();
                operation.Dispose();
                
                if (pressAnyKeyUI != null)
                {
                    pressAnyKeyUI.SetActive(false);
                }
                
                isWaitingForKey = false;
            });

        rebindOperation.Start();
        
        yield return null;
    }

    /// <summary>
    /// Periksa apakah binding baru sudah dipakai aksi lain
    /// Jika ya, tukar binding-nya
    /// </summary>
    private void HandleDuplicateBinding(string newBindingPath)
    {
        if (rebindManager == null || rebindManager.gameInputs == null)
            return;

        // Ambil path binding lama sebelum kita mengubahnya
        string oldBindingPath = currentAction.bindings[bindingIndex].path;

        // Ambil semua aksi dari action map Player
        var playerActions = rebindManager.gameInputs.Player.Get();
        
        foreach (var action in playerActions)
        {
            // Periksa semua binding aksi ini
            for (int i = 0; i < action.bindings.Count; i++)
            {
                // Lewati binding komposit (tidak punya kontrol aktual)
                if (action.bindings[i].isComposite)
                    continue;
                
                // Lewati binding persis yang baru kita ubah
                if (action.name == actionName && i == bindingIndex)
                    continue;
                
                // Ambil path efektif dari binding ini
                string existingPath = action.bindings[i].effectivePath;
                
                // Periksa apakah path binding ini cocok dengan binding baru kita
                if (existingPath == newBindingPath)
                {
                    // Ketemu duplikat! Tukar binding-nya
                    Debug.Log($"Duplicate found! Swapping {newBindingPath} with {oldBindingPath} on {action.name} binding {i}");
                    
                    // Berikan binding lama ke aksi yang berkonflik
                    action.ApplyBindingOverride(i, oldBindingPath);
                    rebindManager.SaveBindingOverride(action.name, i, oldBindingPath);
                    
                    Debug.Log($"Swapped: {actionName} now has {newBindingPath}, {action.name} now has {oldBindingPath}");
                    return; // Hanya tukar dengan kecocokan pertama
                }
            }
        }
    }
    
    /// <summary>
    /// Tunggu satu frame lalu refresh semua tampilan UI
    /// </summary>
    private IEnumerator RefreshAllUIsDelayed()
    {
        // Tunggu sedikit lebih lama agar semua binding tersimpan
        yield return new WaitForSeconds(0.1f);
        
        Debug.Log($"[KeyboardBinding] Refreshing all UIs after binding {actionName}");
        
        // Refresh SEMUA UI binding (termasuk yang ini)
        RefreshAllBindingUIs();
    }

    /// <summary>
    /// Refresh semua komponen KeyboardBindingUI di scene
    /// </summary>
    private void RefreshAllBindingUIs()
    {
        var allBindingUIs = FindObjectsOfType<KeyboardBindingUI>();
        
        foreach (var bindingUI in allBindingUIs)
        {
            bindingUI.UpdateKeyDisplay();
        }
        
        Debug.Log($"Refreshed {allBindingUIs.Length} binding UIs");
    }

    /// <summary>
    /// Perbarui UI komponen KeyboardBindingUI lain
    /// </summary>
    private void UpdateOtherBindingUI(string otherActionName, int otherBindingIndex)
    {
        // Cari semua komponen KeyboardBindingUI di scene
        var allBindingUIs = FindObjectsOfType<KeyboardBindingUI>();
        
        foreach (var bindingUI in allBindingUIs)
        {
            // Lewati diri kita sendiri
            if (bindingUI == this)
                continue;
            
            // Cari UI binding yang cocok dan perbarui
            if (bindingUI.actionName == otherActionName && bindingUI.bindingIndex == otherBindingIndex)
            {
                bindingUI.UpdateKeyDisplay();
                Debug.Log($"Updated UI for {otherActionName} binding index {otherBindingIndex}");
                break;
            }
        }
    }

    /// <summary>
    /// Perbarui tampilan teks dengan binding tombol saat ini
    /// </summary>
    public void UpdateKeyDisplay()
    {
        if (keyDisplayText == null)
            return;

        string keyName = GetCurrentKeyName();
        keyDisplayText.text = keyName;
    }

    /// <summary>
    /// Ambil nama tombol saat ini untuk binding ini
    /// </summary>
    public string GetCurrentKeyName()
    {
        if (rebindManager == null)
            return "???";

        var action = GetInputAction(actionName);
        if (action == null)
            return "???";

        // Ambil path binding
        string bindingPath = action.bindings[bindingIndex].effectivePath;
        
        // Jika ini binding gamepad, gunakan nama khusus yang sadar layout
        if (isGamepad && ControllerLayoutManager.Instance != null)
        {
            return ControllerLayoutManager.Instance.GetButtonDisplayName(bindingPath);
        }
        
        // Untuk keyboard atau jika layout manager tidak tersedia, gunakan string tampilan default
        return action.GetBindingDisplayString(bindingIndex);
    }

    /// <summary>
    /// Ambil InputAction berdasarkan nama dari GameInputs
    /// </summary>
    private InputAction GetInputAction(string name)
    {
        if (rebindManager == null || rebindManager.gameInputs == null)
            return null;

        var action = rebindManager.gameInputs.Player.Get().FindAction(name);
        return action;
    }

    /// <summary>
    /// Reset binding ini ke default
    /// </summary>
    public void ResetToDefault()
    {
        if (rebindManager == null)
            return;

        rebindManager.ResetBinding(actionName, bindingIndex);
        UpdateKeyDisplay();
    }
    
    /// <summary>
    /// Reset SEMUA binding ke default dan refresh semua UI
    /// Panggil ini dari tombol menu
    /// </summary>
    public void ResetAllBindingsToDefault()
    {
        if (rebindManager == null)
        {
            Debug.LogError("InputRebindingManager not found!");
            return;
        }
        
        // Reset semua binding di manager
        rebindManager.ResetAllBindings();
        
        // Refresh semua UI binding
        var allBindingUIs = FindObjectsOfType<KeyboardBindingUI>();
        foreach (var bindingUI in allBindingUIs)
        {
            bindingUI.UpdateKeyDisplay();
        }
        
        Debug.Log("All bindings reset to default!");
    }
}
