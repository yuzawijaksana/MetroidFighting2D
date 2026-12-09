// ============================================================
// CharacterIngameGridUI — Membuat dan mengelola grid sel UI pemain saat pertarungan,
//               termasuk update sisa nyawa tiap pemain.
// Dipakai/dihubungkan ke: CharacterIngameCellUI (prefab cell), Damageable (maxHearts),
//               GameStarter (ingameGridUI), CharacterSelection (reset grid).
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class CharacterIngameGridUI : MonoBehaviour
{
    [Header("References (Assign in Inspector)")]
    public GameObject cellPrefab; // Prefab dengan CharacterIngameCellUI terpasang

    private List<GameObject> spawnedCells = new List<GameObject>();

    // Panggil ini untuk memperbarui grid dengan kartu yang dipilih
    public void SetCards(List<(CharacterCard card, string label)> selectedCards)
    {
        // Pastikan cellPrefab valid
        if (cellPrefab == null)
        {
            Debug.LogError("Cell prefab is not assigned in CharacterIngameGridUI.");
            return;
        }

        // Hancurkan semua cell yang ada
        foreach (var cell in spawnedCells)
        {
            if (cell != null)
                Destroy(cell);
        }
        spawnedCells.Clear();

        // Buat cell baru untuk kartu yang dipilih
        for (int i = 0; i < selectedCards.Count; i++)
        {
            var selectedCard = selectedCards[i];
            if (selectedCard.card == null)
            {
                Debug.LogWarning("Selected card is null. Skipping.");
                continue;
            }

            GameObject cell = Instantiate(cellPrefab, transform);
            cell.name = $"{selectedCard.label}_DamageUI"; // Ganti nama cell
            spawnedCells.Add(cell);

            var cellUI = cell.GetComponent<CharacterIngameCellUI>();
            if (cellUI != null)
            {
                cellUI.SetCharacterCard(selectedCard.card, selectedCard.label);
                cellUI.InitHearts(selectedCard.card.characterPrefab.GetComponent<Damageable>()?.maxHearts ?? 3); // Default 3 hati
            }
            else
            {
                Debug.LogError("CharacterIngameCellUI component is missing on the cell prefab.");
            }
        }
    }

    public void ClearCells()
    {
        // Hancurkan semua cell yang dikelola grid
        foreach (var cell in spawnedCells)
        {
            if (cell != null)
                Destroy(cell);
        }
        spawnedCells.Clear();
    }

    public void UpdateAllHearts(Dictionary<int, int> playerHearts)
    {
        // Pastikan playerHearts valid
        if (playerHearts == null || playerHearts.Count == 0)
        {
            Debug.LogError("Player hearts data is null or empty.");
            return;
        }

        for (int i = 0; i < spawnedCells.Count; i++)
        {
            if (spawnedCells[i] == null)
            {
                Debug.LogWarning($"Cell at index {i} is null or destroyed. Skipping.");
                continue;
            }

            var cellUI = spawnedCells[i]?.GetComponent<CharacterIngameCellUI>();
            if (cellUI != null && playerHearts.ContainsKey(i))
            {
                cellUI.SetHearts(playerHearts[i]); // Perbarui hati tiap pemain
            }
            else
            {
                Debug.LogWarning($"Cell UI or player data missing for index {i}. Skipping.");
            }
        }
    }
}
