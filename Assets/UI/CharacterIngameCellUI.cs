// ============================================================
// CharacterIngameCellUI — UI satu pemain saat bertarung: nama, artwork, warna health,
//               persentase damage, dan sisa nyawa (hati).
// Dipakai/dihubungkan ke: CharacterCard, Damageable (GetHealthColor/currentHealth),
//               CharacterIngameGridUI (instansiasi cell dari prefab), UI in-game GameStarter.
// ============================================================
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class CharacterIngameCellUI : MonoBehaviour
{
    [Header("References (Assign in Inspector)")]
    public Image maskImage; // Image mask yang warnanya diubah
    public Image artworkImage; // Image artwork karakter
    public Text nameText; // Teks nama karakter
    public Text damageText; // Teks persentase damage (assign di inspector)

    [Header("Health UI")]
    public Transform heartsGrid;   // Assign transform grid di inspector
    public Sprite heartSprite;     // Assign sprite hati di inspector

    [HideInInspector]
    public CharacterCard characterCard;

    private List<Image> heartImages = new List<Image>();
    private Coroutine damageTextEffectCoroutine;
    private int defaultFontSize = 0;
    private float hitEffectScale = 1.3f;
    private float hitEffectDuration = 0.15f;

    // Panggil ini untuk memperbarui warna mask (mis. untuk health)
    public void SetMaskColor(Color color)
    {
        if (maskImage != null)
            maskImage.color = color;
    }

    // Panggil ini untuk mengatur info karakter (sprite dan nama)
    public void SetCharacterInfo(Sprite sprite, string charName)
    {
        if (artworkImage != null)
            artworkImage.sprite = sprite;
        if (nameText != null)
            nameText.text = charName;
    }

    public void SetCharacterCard(CharacterCard card, string playerLabel = "")
    {
        characterCard = card;
        if (characterCard != null)
        {
            if (artworkImage != null)
                artworkImage.sprite = characterCard.characterSprite;
            if (nameText != null)
                nameText.text = characterCard.characterName; // Selalu tampilkan nama karakter
        }
    }

    // Panggil ini untuk memperbarui warna mask berdasarkan komponen Damageable
    public void UpdateMaskColor(Damageable damageable)
    {
        if (damageable != null)
        {
            if (maskImage != null)
                maskImage.color = damageable.GetHealthColor();
            if (damageText != null)
            {
                damageText.text = Mathf.RoundToInt(damageable.currentHealth) + "%";
                DamageTextHitEffect();
            }
        }
    }

    private void DamageTextHitEffect()
    {
        if (damageText == null) return;
        if (defaultFontSize == 0)
            defaultFontSize = damageText.fontSize;
        if (damageTextEffectCoroutine != null)
            StopCoroutine(damageTextEffectCoroutine);
        damageTextEffectCoroutine = StartCoroutine(DamageTextHitEffectCoroutine());
    }

    private IEnumerator DamageTextHitEffectCoroutine()
    {
        float elapsed = 0f;
        float upTime = hitEffectDuration * 0.5f;
        float downTime = hitEffectDuration * 0.5f;
        int bigFont = Mathf.RoundToInt(defaultFontSize * hitEffectScale);

        // Memperbesar
        while (elapsed < upTime)
        {
            float t = elapsed / upTime;
            damageText.fontSize = Mathf.RoundToInt(Mathf.Lerp(defaultFontSize, bigFont, t));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        damageText.fontSize = bigFont;

        // Memperkecil
        elapsed = 0f;
        while (elapsed < downTime)
        {
            float t = elapsed / downTime;
            damageText.fontSize = Mathf.RoundToInt(Mathf.Lerp(bigFont, defaultFontSize, t));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        damageText.fontSize = defaultFontSize;
    }

    // Panggil ini untuk menginisialisasi UI hati, sekarang maxHearts diambil dari Damageable
    public void InitHearts(int maxHearts)
    {
        // Hanya buat hati baru jika belum cukup
        int toCreate = maxHearts - heartImages.Count;
        for (int i = 0; i < toCreate; i++)
        {
            GameObject heartGO = new GameObject("Heart", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            heartGO.transform.SetParent(heartsGrid, false);
            Image img = heartGO.GetComponent<Image>();
            img.sprite = heartSprite;
            img.SetNativeSize();
            heartImages.Add(img);
        }
        // Set semua hati aktif, lalu SetHearts yang mengatur visibilitasnya
        for (int i = 0; i < heartImages.Count; i++)
        {
            heartImages[i].gameObject.SetActive(i < maxHearts);
        }
    }

    public void ClearHearts()
    {
        // Alih-alih menghancurkan, cukup nonaktifkan semuanya
        foreach (var img in heartImages)
        {
            if (img != null)
                img.gameObject.SetActive(false);
        }
    }

    // Panggil ini untuk memperbarui tampilan hati (mis. setelah kehilangan nyawa)
    public void SetHearts(int currentHearts)
    {
        for (int i = 0; i < heartImages.Count; i++)
        {
            heartImages[i].gameObject.SetActive(i < currentHearts);
        }
    }
}
