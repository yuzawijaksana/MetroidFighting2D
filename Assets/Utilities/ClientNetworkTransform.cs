// ============================================================
// ClientNetworkTransform — NetworkTransform Netcode for GameObjects dengan otoritas
//               posisi di sisi klien (pergerakan pemain lokal disinkronkan sendiri).
// Dipakai/dihubungkan ke: Unity.Netcode.Components.NetworkTransform,
//               GameObject karakter pemain (host/client).
// Catatan: script network Netcode for GameObjects.
// ============================================================
using Unity.Netcode.Components;

public class ClientNetworkTransform : NetworkTransform
{
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}
