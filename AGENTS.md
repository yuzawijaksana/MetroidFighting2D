# AGENTS.md — MetroidFighting2D

Panduan untuk AI agent (Copilot/LLM) yang bekerja di project ini.
Project: Unity 6 (6000.0.68f1), 2D platform-fighter dengan 2 pemain lokal, URP, Input System (bukan legacy), TANPA Cinemachine (sudah dibuang).

## Struktur Folder
- `Assets/Entity/Controller/` — PlayerController.cs (utama), controller karakter (Bear/Bird/Squirrel/Snake), ICharacterBehavior
- `Assets/Entity/Attacks/` — PlayerAttack, AttackHitbox, Damageable, HitStop (kosong/TODO)
- `Assets/Entity/Prefabs/` — prefab pemain (Player Bear/Bird/Magpie/Squirrel), Target Dummy, NPC
- `Assets/Entity/Animation/` — animator controller per karakter
- `Assets/InputSystem/` — GameInputs.inputactions + GameInputs.cs (AUTO-GENERATED, jangan edit manual!)
- `Assets/Scripts/` — GameStarter (alur match), FallMapSwitcher-related: GameStarterEditor.cs ada di Scripts/Editor/
- `Assets/Maps/` — BackgroundParallax.cs, FallMapSwitcher.cs (ganti map saat pemain jatuh)
- `Assets/UI/` — semua script UI (CharacterSelection, ControlBindCanvas, KeyBindingsMenu, dll)
- `Assets/Utilities/` — helper (CoroutineManager, dll)
- `AssetsBackup/` — backup file lama, DI-GITIGNORE, tidak dikompilasi Unity

## Sistem Input (PENTING — sering berubah)
- Dua pemain lokal: **P1 = Keyboard1** (WASD, Space, J, K, L, E), **P2 = Keyboard2** (Arrow, Numpad0/4/5/6, NumpadPeriod) + gamepad per-device
- GameInputs.inputactions punya 2 action map: `Player` (gameplay, binding ber-group Keyboard1/Keyboard2/Gamepad) dan `UI` (navigasi menu: Navigate/Confirm/Cancel/StartMatch)
- **ControlBindCanvas.cs** (UI/): layar bind ala Smash — P1 tekan tombol dulu, lalu P2 (device berbeda), konfirmasi (Enter/START), hasilnya dikirim ke CharacterSelection.ApplyBinding() → GameStarter.SetPlayerBinding()
- **PlayerController** menerima hasil binding via GameStarter: gamepad → BindGamepadDevice(deviceId) (controlScheme = None), keyboard → controlScheme Keyboard1/Keyboard2 + bindingMask
- InputRebindingManager = singleton pemilik instance GameInputs (clone per player jika perlu bindingMask berbeda)
- **Jangan baca tombol fisik langsung (Keyboard.current) untuk gameplay** — kecuali CharacterSelection (UI) yang membaca per-pemain dari slot masing-masing

## Kamera (SUDAH REMAKE — tanpa Cinemachine!)
- Cinemachine SUDAH DIBUANG dari scene & kode. Jangan pakai/tambahkan lagi.
- **SimpleFightCamera.cs** (Scripts/): kamera gameplay custom — follow midpoint 2 pemain (tag "Player"), zoom dinamis (jarak pemain + viewPadding), clamp bounds manual di LateUpdate
- Bounds kamera = dari FallMapSwitcher.Maps list (per map), di-set via GameStarter.ApplyCameraBounds() → SimpleFightCamera.SetBounds()
- Field zoom: minOrthoSize=4, maxOrthoSize=12, viewPadding=3; clamp edgePadding=0.5
- Tombol C = ulang setup bounds (debug)

## Map Switching
- **FallMapSwitcher.cs** (Maps/): jatuh ke deadzone → ganti map (fade hitam via FadeTransition)
- Maps list per map: mapRoot, cameraBounds, player1Spawn, player2Spawn (spawn 0,0,0 = fallback ke spawn GameStarter)
- DeadzoneHandler punya checkbox `switchMapOnFall` (true = pindah map, false = teleport lokal mode lama)
- GetActiveCameraBounds() = bounds map aktif (dipakai GameStarter.InitializeMap)

## Alur Match
MainMenu → ControlBindCanvas (bind device) → CharacterSelection (pilih karakter) → GameStarter.StartGame()
→ loading → spawn pemain → countdown → kontrol aktif → kematian → VictoryScreenUI

## Konvensi & Catatan
- Bahasa komentar: Indonesia
- rb.linearVelocity (Unity 6 API, bukan velocity lama)
- Parameter Animator: "Walking", "Jumping", "Falling", "Sliding", "DoubleJumping", "Idle", "Landing", tag "Attack"
- Sprint = tahan tombol dash setelah dash (Swift Step style); sprint attack = AttackType.SprintAttack
- Damageable: hearts system (maxHearts), bukan HP persen; UI hati index = urutan spawn (GetPlayerIndex)
- File kosong/placeholder yang sah: HitStop.cs (belum diimplementasi)
- Jangan tambah Cinemachine — sudah dibuang karena konflik (kemarin bikin race condition & framing error)
- Setelah edit file scene (.unity) dari luar Unity: user harus reload scene di Unity
- Perubahan di Play Mode TIDAK tersimpan — ingatkan user selalu save di Edit Mode (Ctrl+S)
