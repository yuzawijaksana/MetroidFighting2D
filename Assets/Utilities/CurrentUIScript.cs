// ============================================================
// CurrentUIScript — Tombol UI Host/Client untuk memulai sesi jaringan Netcode.
// Dipakai/dihubungkan ke: NetworkManager.Singleton (StartHost/StartClient),
//               tombol Host & Client pada UI koneksi.
// Catatan: script network Netcode for GameObjects.
// ============================================================
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class CurrentUIScript : MonoBehaviour
{
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;

    private void Start()
    {
        hostButton.onClick.AddListener(HostButtonOnClick);
        clientButton.onClick.AddListener(ClientButtonOnClick);
    }

    private void HostButtonOnClick()
    {
        NetworkManager.Singleton.StartHost();
    }

    private void ClientButtonOnClick()
    {
        NetworkManager.Singleton.StartClient();
    }
}
