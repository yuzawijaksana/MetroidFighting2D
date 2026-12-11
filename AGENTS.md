# AGENTS.md — MetroidFighting2D

## Struktur Folder
- `Assets/Entity/Controller/` — PlayerController.cs (utama), controller karakter (Bear/Bird/Squirrel/Snake), ICharacterBehavior
- `Assets/Entity/Attacks/` — PlayerAttack, AttackHitbox, Damageable, HitStop (kosong/TODO)
- `Assets/Entity/Prefabs/` — prefab pemain (Player Bear/Bird/Magpie/Squirrel), Target Dummy, NPC
- `Assets/Entity/Animation/` — animator controller per karakter
- `Assets/InputSystem/` — GameInputs.inputactions + GameInputs.cs (AUTO-GENERATED, jangan edit manual!)
- `Assets/Scripts/` — GameStarter (alur match), GameStarterEditor.cs ada di Scripts/Editor/
- `Assets/Maps/` — BackgroundParallax.cs, MapsController.cs (ganti map saat pemain jatuh)
- `Assets/UI/` — semua script UI (CharacterSelection, ControlBindCanvas, KeyBindingsMenu, dll)
- `Assets/Utilities/` — helper (CoroutineManager, dll)
- `AssetsBackup/` — backup file lama, DI-GITIGNORE, tidak dikompilasi Unity
