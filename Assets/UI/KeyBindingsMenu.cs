// ============================================================
// KeyBindingsMenu — Kontrol UI menu key binding: buka/tutup panel dan reset semua binding.
// Dipakai/dihubungkan ke: InputRebindingManager.Instance (ResetAllBindings),
//               KeyboardBindingUI (reset semua di children), panel rebinding.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kontroler UI sederhana untuk menu key binding
/// </summary>
public class KeyBindingsMenu : MonoBehaviour
{
    [Header("UI References")]
    public Button resetAllButton;
    public GameObject rebindingPanel;

    void Start()
    {
        if (resetAllButton != null)
        {
            resetAllButton.onClick.AddListener(ResetAllBindings);
        }
    }

    public void ResetAllBindings()
    {
        var rebindManager = InputRebindingManager.Instance;
        if (rebindManager != null)
        {
            rebindManager.ResetAllBindings();
            
            // Perbarui semua komponen KeyboardBindingUI di children
            var rebindUIs = GetComponentsInChildren<KeyboardBindingUI>();
            foreach (var ui in rebindUIs)
            {
                ui.ResetToDefault();
            }
        }
    }

    public void OpenBindingsMenu()
    {
        if (rebindingPanel != null)
        {
            rebindingPanel.SetActive(true);
        }
    }

    public void CloseBindingsMenu()
    {
        if (rebindingPanel != null)
        {
            rebindingPanel.SetActive(false);
        }
    }
}
