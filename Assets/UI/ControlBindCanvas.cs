// ============================================================
// ControlBindCanvas â€” Layar binding device sebelum pilih karakter (ala Smash):
// P1 tekan tombol di device apapun -> ter-bind, lalu P2, lalu lanjut ke
// CharacterSelection. Mendeteksi gamepad PER-DEVICE (bukan broadcast).
// Dipakai/dihubungkan ke: CharacterSelection (kirim hasil binding via
// SetBinding / OnBindingComplete), Text UI (player1JoinText, player2JoinText,
// joinHintText), Gamepad/Keyboard (Input System).
// ============================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class ControlBindCanvas : MonoBehaviour
{
    [Header("UI References (Assign di Inspector)")]
    [Tooltip("Teks status binding P1.")]
    [SerializeField] private Text player1JoinText;
    [Tooltip("Teks status binding P2.")]
    [SerializeField] private Text player2JoinText;
    [Tooltip("Teks petunjuk binding.")]
    [SerializeField] private Text joinHintText;

    [Header("Panel Selection (Assign di Inspector)")]
    [Tooltip("Panel CharacterSelection yang diaktifkan setelah binding selesai.")]
    [SerializeField] private GameObject characterSelectionPanel;

    [Tooltip("GameObject ini (canvas bind) disembunyikan setelah binding selesai.")]
    [SerializeField] private GameObject bindCanvasPanel;

    [Header("Scene Reference")]
    [Tooltip("CharacterSelection untuk menerima hasil binding.")]
    [SerializeField] private CharacterSelection characterSelection;
    [Tooltip("Panel MainMenu — dibuka kalau Esc/B ditekan sebelum ada yang bind. " +
             "Kosong = otomatis ambil dari CharacterSelection.mainMenuPanel.")]
    [SerializeField] private GameObject mainMenuPanel;

    [Header("Debug Binding Inspector (OnGUI)")]
    [Tooltip("Tampilkan tabel binding di layar (Game view) saat Play.")]
    public bool showBindingDebugGUI = true;

    public enum SelectionPhase { WaitingP1, WaitingP2, Confirm, Done }
    private SelectionPhase phase = SelectionPhase.WaitingP1;

    // Tombol konfirmasi tiap pemain selama fase Confirm
    private bool player1ConfirmPressed = false;
    private bool player2ConfirmPressed = false;

    // Hasil binding per pemain
    public class PlayerBinding
    {
        public bool isGamepad;
        public int gamepadId = -1;     // deviceId gamepad; -1 jika keyboard
        public string gamepadName;     // Nama tampilan gamepad (untuk UI)
        public int keyboardSlot;       // 0 = WASD/Space, 1 = Arrow/Numpad0
    }

    public PlayerBinding Player1 { get; } = new PlayerBinding();
    public PlayerBinding Player2 { get; } = new PlayerBinding();

    private bool keyboardClaimed = false;      // Ada pemain yang pakai WASD slot?
    private bool keyboardSlot1Claimed = false; // Ada pemain yang pakai Arrow slot?
    private readonly List<int> claimedGamepads = new List<int>();

    private void OnEnable()
    {
        ResetBinding();
    }

    // Mundur ke Main Menu (sebelum binding apapun dilakukan)
    public void BackToMainMenu()
    {
        if (mainMenuPanel == null && characterSelection != null)
            mainMenuPanel = characterSelection.mainMenuPanel;

        ResetBinding();
        if (bindCanvasPanel != null) bindCanvasPanel.SetActive(false);
        // Matikan canvas ROOT supaya bisa dibuka ULANG dari menu kapanpun
        gameObject.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
    }

    public void ResetBinding()
    {
        phase = SelectionPhase.WaitingP1;
        keyboardClaimed = false;
        keyboardSlot1Claimed = false;
        claimedGamepads.Clear();

        Player1.isGamepad = false; Player1.gamepadId = -1; Player1.gamepadName = ""; Player1.keyboardSlot = -1;
        Player2.isGamepad = false; Player2.gamepadId = -1; Player2.gamepadName = ""; Player2.keyboardSlot = -1;

        UpdateTexts();
    }

    private void Update()
    {
        switch (phase)
        {
            case SelectionPhase.WaitingP1:
                ListenForBinding(playerIndex: 0);
                break;
            case SelectionPhase.WaitingP2:
                ListenForBinding(playerIndex: 1);
                break;
            case SelectionPhase.Confirm:
                ListenForConfirm();
                break;
            case SelectionPhase.Done:
                break; // Selesai â€” tunggu diaktifkan dari luar
        }
        UpdateTexts();
    }

    // Fase konfirmasi: tiap pemain pencet Enter (PC) / START (gamepad) di device masing-masing.
    // Batal semua: Escape (PC) / B bulat (gamepad mana pun).
    private void ListenForConfirm()
    {
        var kb = Keyboard.current;

        // Konfirmasi P1: Enter di keyboard (kalau P1 bind keyboard)
        if (kb != null && !Player1.isGamepad && kb.enterKey.wasPressedThisFrame)
        {
            player1ConfirmPressed = true;
        }
        // Konfirmasi P2: Enter di keyboard (kalau P2 bind keyboard)
        if (kb != null && !Player2.isGamepad && kb.enterKey.wasPressedThisFrame)
        {
            player2ConfirmPressed = true;
        }

        // Konfirmasi via gamepad masing-masing: tombol START
        Gamepad p1Pad = Player1.isGamepad ? GetGamepadById(Player1.gamepadId) : null;
        Gamepad p2Pad = Player2.isGamepad ? GetGamepadById(Player2.gamepadId) : null;
        if (p1Pad != null && p1Pad.startButton.wasPressedThisFrame) player1ConfirmPressed = true;
        if (p2Pad != null && p2Pad.startButton.wasPressedThisFrame) player2ConfirmPressed = true;

        // Batal binding semua (Escape / tombol B bulat gamepad mana pun) -> ulang dari P1
        bool cancelAll = (kb != null && kb.escapeKey.wasPressedThisFrame);
        if (!cancelAll)
        {
            foreach (var gp in Gamepad.all)
            {
                if (gp.buttonEast.wasPressedThisFrame) { cancelAll = true; break; }
            }
        }
        if (cancelAll)
        {
            // Belum ada satu pun yang bind (masih nunggu P1) -> mundur ke Main Menu.
            // Lagi di tengah/tape binding -> ulang dari P1 (perilaku lama).
            if (phase == SelectionPhase.WaitingP1)
            {
                BackToMainMenu();
                return;
            }
            ResetBinding();
            return;
        }

        // Kedua pemain konfirmasi -> lanjut ke CharacterSelection
        if (player1ConfirmPressed && player2ConfirmPressed)
        {
            phase = SelectionPhase.Done;
            OnBindingComplete();
        }
    }

    // Dengarkan tombol yang ditekan: keyboard dicek DULU (tombol menentukan slot),
    // gamepad hanya jika tidak ada tombol keyboard di frame ini (hindari gamepad
    // "mencuri" binding saat stick drift / sinyal ngawur).
    private void ListenForBinding(int playerIndex)
    {
        var kb = Keyboard.current;

        // Keyboard dulu: area tombol menentukan slot; slot yang sudah diklaim tidak bisa diambil lagi
        if (kb != null)
        {
            bool wasdPressed =
                kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ||
                kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ||
                kb.spaceKey.wasPressedThisFrame;

            bool arrowPressed =
                kb.upArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ||
                kb.downArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                kb.numpad0Key.wasPressedThisFrame;

            if (wasdPressed && !keyboardClaimed) // Slot WASD masih bebas
            {
                BindKeyboard(playerIndex, 0);
                return;
            }
            if (arrowPressed && !keyboardSlot1Claimed) // Slot Arrow masih bebas
            {
                BindKeyboard(playerIndex, 1);
                return;
            }
        }

        // Gamepad: tombol di gamepad yang belum diklaim
        foreach (var gp in Gamepad.all)
        {
            if (claimedGamepads.Contains(gp.deviceId)) continue;

            bool anyPressed =
                gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame ||
                gp.buttonEast.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame ||
                gp.dpad.up.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame ||
                gp.dpad.left.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame ||
                gp.startButton.wasPressedThisFrame || gp.leftStickButton.wasPressedThisFrame;

            if (anyPressed)
            {
                BindGamepad(playerIndex, gp);
                return;
            }
        }
    }

    private void BindGamepad(int playerIndex, Gamepad gp)
    {
        claimedGamepads.Add(gp.deviceId);

        var binding = playerIndex == 0 ? Player1 : Player2;
        binding.isGamepad = true;
        binding.gamepadId = gp.deviceId;
        binding.gamepadName = gp.displayName;
        binding.keyboardSlot = -1;

        AdvancePhase();
    }

    // Cari gamepad berdasarkan deviceId (deviceId unik per device fisik).
    private Gamepad GetGamepadById(int deviceId)
    {
        foreach (var gp in Gamepad.all)
        {
            if (gp.deviceId == deviceId) return gp;
        }
        return null;
    }

    private void BindKeyboard(int playerIndex, int slot)
    {
        // Tandai slot yang dipakai: slot 0 = WASD, slot 1 = Arrow
        if (slot == 0) keyboardClaimed = true;
        else keyboardSlot1Claimed = true;

        var binding = playerIndex == 0 ? Player1 : Player2;
        binding.isGamepad = false;
        binding.gamepadId = -1;
        binding.gamepadName = "Keyboard";
        binding.keyboardSlot = slot; // Slot dari area tombol yang dipencet

        AdvancePhase();
    }

    private void AdvancePhase()
    {
        if (phase == SelectionPhase.WaitingP1)
        {
            phase = SelectionPhase.WaitingP2;
        }
        else if (phase == SelectionPhase.WaitingP2)
        {
            // Masuk fase konfirmasi sebelum lanjut ke CharacterSelection
            phase = SelectionPhase.Confirm;
            player1ConfirmPressed = false;
            player2ConfirmPressed = false;
        }
    }

    // Binding selesai: kirim hasil ke CharacterSelection & pindah layar.
    private void OnBindingComplete()
    {
        LogBindingTable();

        if (characterSelection != null)
        {
            characterSelection.ApplyBinding(
                p1GamepadId: Player1.isGamepad ? Player1.gamepadId : -1,
                p1KeyboardSlot: Player1.isGamepad ? -1 : Player1.keyboardSlot,
                p2GamepadId: Player2.isGamepad ? Player2.gamepadId : -1,
                p2KeyboardSlot: Player2.isGamepad ? -1 : Player2.keyboardSlot);
        }

        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(true);
        if (bindCanvasPanel != null) bindCanvasPanel.SetActive(false);
        // Matikan canvas ROOT — supaya komponen ini berhenti memproses input
        // dan bisa dibuka lagi dari awal nanti (OnEnable -> ResetBinding).
        gameObject.SetActive(false);
    }

    // Tabel binding di layar (OnGUI) — live saat layar bind aktif.
    private void OnGUI()
    {
        if (!showBindingDebugGUI || !Application.isPlaying) return;
        if (bindCanvasPanel != null && !bindCanvasPanel.activeSelf) return; // Hanya saat layar bind tampil

        GUIStyle label = new GUIStyle(GUI.skin.label);
        label.fontSize = 12;

        float x = 10f, y = 140f, w = 520f;
        GUI.Box(new Rect(x, y, w, 80f), "");

        GUI.Label(new Rect(x + 10, y + 8, w - 20, 20), "=== ControlBindCanvas — Binding (live) ===", label);

        string p1Device = phase == SelectionPhase.WaitingP1 ? "menunggu..." : (Player1.isGamepad ? Player1.gamepadName : "Keyboard");
        string p2Device = phase == SelectionPhase.WaitingP1 ? "-" : (phase == SelectionPhase.WaitingP2 ? "menunggu..." : (Player2.isGamepad ? Player2.gamepadName : "Keyboard"));
        string p1Status = phase == SelectionPhase.WaitingP1 ? "BELUM" : "TER-BIND";
        string p2Status = (phase == SelectionPhase.WaitingP1 || phase == SelectionPhase.WaitingP2) ? "BELUM" : "TER-BIND";

        GUI.Label(new Rect(x + 10, y + 30, 250, 20), $"P1: {p1Device} [{p1Status}]", label);
        GUI.Label(new Rect(x + 10, y + 50, 250, 20), $"P2: {p2Device} [{p2Status}]", label);
        GUI.Label(new Rect(x + 260, y + 30, 250, 20), $"Fase: {phase}", label);
        GUI.Label(new Rect(x + 260, y + 50, 250, 20), $"gamepadId: P1={Player1.gamepadId}, P2={Player2.gamepadId}", label);
    }

    // Log tabel: hasil binding final yang dikirim ke CharacterSelection.
    private void LogBindingTable()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== ControlBindCanvas — Binding selesai, mengirim ke CharacterSelection ===");
        sb.AppendLine("+---------+----------------------+---------------------------+--------------------------+");
        sb.AppendLine("| Pemain  | Device               | gamepadId / keyboardSlot  | Nama Device              |");
        sb.AppendLine("+---------+----------------------+---------------------------+--------------------------+");
        sb.AppendLine($"| P1      | {(Player1.isGamepad ? "Gamepad" : "Keyboard"),-20} | {(Player1.isGamepad ? $"gamepadId={Player1.gamepadId}" : $"keyboardSlot={Player1.keyboardSlot}"),-25} | {(Player1.isGamepad ? Player1.gamepadName : "Keyboard"),-24} |");
        sb.AppendLine($"| P2      | {(Player2.isGamepad ? "Gamepad" : "Keyboard"),-20} | {(Player2.isGamepad ? $"gamepadId={Player2.gamepadId}" : $"keyboardSlot={Player2.keyboardSlot}"),-25} | {(Player2.isGamepad ? Player2.gamepadName : "Keyboard"),-24} |");
        sb.AppendLine("+---------+----------------------+---------------------------+--------------------------+");
        Debug.Log(sb.ToString());
    }

    // Mulai ulang binding dari awal (dipanggil dari luar, mis. tombol "rebind")
    public void RestartBinding()
    {
        ResetBinding();
        if (bindCanvasPanel != null) bindCanvasPanel.SetActive(true);
        if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
    }

    private void UpdateTexts()
    {
        // Status P1 â€” pendek: hanya nama device
        if (player1JoinText != null)
        {
            if (phase == SelectionPhase.WaitingP1)
            {
                player1JoinText.text = "P1: TEKAN TOMBOL";
                player1JoinText.color = Color.black;
            }
            else
            {
                player1JoinText.text = Player1.isGamepad ? "P1: Gamepad" : "P1: Keyboard";
                player1JoinText.color = player1ConfirmPressed ? Color.green : Color.black;
            }
        }

        // Status P2 â€” pendek: hanya nama device
        if (player2JoinText != null)
        {
            if (phase == SelectionPhase.WaitingP2)
            {
                player2JoinText.text = "P2: TEKAN TOMBOL";
                player2JoinText.color = Color.black;
            }
            else if (phase == SelectionPhase.WaitingP1)
            {
                player2JoinText.text = "";
            }
            else
            {
                player2JoinText.text = Player2.isGamepad ? "P2: Gamepad" : "P2: Keyboard";
                player2JoinText.color = player2ConfirmPressed ? Color.green : Color.black;
            }
        }

        // Petunjuk umum
        if (joinHintText != null)
        {
            switch (phase)
            {
                case SelectionPhase.WaitingP1:
                    joinHintText.text = "Tekan tombol di keyboard atau gamepad untuk bergabung sebagai P1";
                    break;
                case SelectionPhase.WaitingP2:
                    joinHintText.text = "P1 terikat! Tekan tombol di DEVICE LAIN untuk P2";
                    break;
                case SelectionPhase.Confirm:
                    joinHintText.text = "Konfirmasi: ENTER (PC) / START (gamepad)  |  Ulang: ESC (PC) / B (gamepad)";
                    break;
                case SelectionPhase.Done:
                    joinHintText.text = "Semua pemain terikat! Pilih karaktermu";
                    break;
            }
            joinHintText.color = Color.black;
        }
    }
}
