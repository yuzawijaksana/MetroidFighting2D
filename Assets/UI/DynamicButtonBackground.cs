// ============================================================
// DynamicButtonBackground — Otomatis mengganti sprite background tombol berdasarkan
//               jumlah kata pada teks tombol (1 kata = 16x16, 2+ kata = 16x32).
// Dipakai/dihubungkan ke: komponen Image dan TextMeshProUGUI pada tombol menu,
//               menu-menu UI (GenericMenuSelection).
// Catatan: berjalan juga di editor ([ExecuteAlways]).
// ============================================================
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Otomatis menyesuaikan ukuran background tombol berdasarkan jumlah kata teks
/// 1 kata = 16x16, 2+ kata = 16x32
/// </summary>
[ExecuteAlways]
public class DynamicButtonBackground : MonoBehaviour
{
    [Header("Background Settings")]
    [Tooltip("Komponen Image untuk mengganti sprite-nya")]
    public Image backgroundImage;
    
    [Header("Sprite Settings")]
    [Tooltip("Sprite saat teks berisi 1 kata (16x16)")]
    public Sprite singleWordSprite;
    
    [Tooltip("Sprite saat teks berisi 2+ kata (16x32)")]
    public Sprite multiWordSprite;
    
    [Header("Optional: Auto-detect Text")]
    [Tooltip("Cari TextMeshProUGUI di child otomatis jika tidak di-assign")]
    public TextMeshProUGUI buttonText;
    
    private string previousText = "";
    
    void Start()
    {
        // Cari komponen otomatis jika tidak di-assign
        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }
        
        if (buttonText == null)
        {
            buttonText = GetComponentInChildren<TextMeshProUGUI>();
        }
        
        UpdateBackgroundSize();
    }
    
    void Update()
    {
        // Periksa apakah teks berubah
        if (buttonText != null && buttonText.text != previousText)
        {
            previousText = buttonText.text;
            UpdateBackgroundSize();
        }
    }
    
    /// <summary>
    /// Perbarui ukuran background berdasarkan jumlah kata
    /// </summary>
    public void UpdateBackgroundSize()
    {
        if (backgroundImage == null || buttonText == null)
            return;
        
        // Hitung jumlah kata dalam teks
        int wordCount = CountWords(buttonText.text);
        
        // Ganti sprite berdasarkan jumlah kata
        if (wordCount <= 1)
        {
            if (singleWordSprite != null)
            {
                backgroundImage.sprite = singleWordSprite;
            }
        }
        else
        {
            if (multiWordSprite != null)
            {
                backgroundImage.sprite = multiWordSprite;
            }
        }
        
        // Opsional: set ukuran native agar sesuai dimensi sprite
        backgroundImage.SetNativeSize();
    }
    
    /// <summary>
    /// Hitung jumlah kata dalam sebuah string
    /// </summary>
    private int CountWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;
        
        // Pisahkan berdasarkan spasi dan hitung entri yang tidak kosong
        string[] words = text.Split(new char[] { ' ', '\t', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        return words.Length;
    }
    
    /// <summary>
    /// Panggil ini dari editor atau kode untuk memaksa pembaruan
    /// </summary>
    [ContextMenu("Force Update Background")]
    public void ForceUpdate()
    {
        if (buttonText != null)
        {
            previousText = buttonText.text;
        }
        UpdateBackgroundSize();
        
        Debug.Log($"[DynamicBackground] Updated: '{(buttonText != null ? buttonText.text : "NULL")}' = {CountWords(buttonText != null ? buttonText.text : "")} words");
    }
}
