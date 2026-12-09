// ============================================================
// ICharacterBehavior â€” Interface perilaku karakter: shrink/restore collider
// dan PerformAttack(AttackType).
// Dipakai/dihubungkan ke: PlayerAttack (memanggil PerformAction lewat interface
// ini), BearController, BirdController, SquirrelController (implementasi).
// ============================================================
using UnityEngine;

public interface ICharacterBehavior
{
    void ShrinkCollider(float xFactor, float yFactor);
    void ShrinkColliderForWallSlide();
    void ShrinkColliderForJump();
    void RestoreCollider();
    void PerformAttack(PlayerAttack.AttackType attackType); // Tambahkan metode untuk menangani serangan
}
