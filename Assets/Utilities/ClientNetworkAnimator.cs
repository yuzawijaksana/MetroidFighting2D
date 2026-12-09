// ============================================================
// ClientNetworkAnimator — NetworkAnimator Netcode for GameObjects dengan otoritas
//               animasi di sisi klien (bukan server).
// Dipakai/dihubungkan ke: Unity.Netcode.Components.NetworkAnimator,
//               komponen Animator karakter pemain (bukan server-authoritative).
// Catatan: script network Netcode for GameObjects.
// ============================================================
using Unity.Netcode.Components;

public class ClientNetworkAnimator : NetworkAnimator
{
    protected override bool OnIsServerAuthoritative()
    {
        return false;
    }
}
