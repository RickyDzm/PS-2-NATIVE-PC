<div align="center">

<img src="docs/banner.jpg" alt="Looney Tunes: Back in Action Banner" width="100%" />

# Looney Tunes: Back in Action — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/looney-tunes-v1.3.1"><img src="https://img.shields.io/badge/Version-v1.3.1-ef4444?style=for-the-badge" alt="Version v1.3.1" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--20853-facc15?style=for-the-badge" alt="Serial SLUS-20853" />
  <img src="https://img.shields.io/badge/CRC-0BB7AE9B-475569?style=for-the-badge" alt="CRC 0BB7AE9B" />
  <img src="https://img.shields.io/badge/Built--In-1_Patch_+_8_Codes-10b981?style=for-the-badge" alt="1 Patch + 8 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/looney-tunes-v1.3.1/Looney.Tunes.v1.3.1.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.1_(26.99_MB)-ef4444?style=for-the-badge" alt="Download Looney.Tunes.v1.3.1.zip" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ps2-native-hub-v1.3.1/PS2.Native.Hub.v1.3.1.zip"><img src="https://img.shields.io/badge/🎮_ALL--IN--ONE_HUB-v1.3.1-1e293b?style=for-the-badge" alt="All-in-One Hub" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/tree/main"><img src="https://img.shields.io/badge/←_SEMUA_GAME-Main_Repo-475569?style=for-the-badge" alt="Main Repo" /></a>
</p>

<sub>Port native Windows tanpa emulator terpisah · <strong>Bring Your Own Disc</strong> · By <strong>Ricky_Dzm</strong></sub>

</div>

---

## 🖼️ Preview Launcher

<p align="center">
  <img src="docs/launcher.png" alt="Looney Tunes: Back in Action Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.1`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Classic Concentric Red Bullseye → ACME Gold dengan perisai 3D **WB Interactive Entertainment** & ikon `LT`. |
| **⚡ Native Build** | 116 unit C++ + **99 program VU** (`30` jump targets, `68` dari boot ELF, 8 VU0 fallback interpreter, `CRC 0BB7AE9B`, NTSC-U `VER 1.00`), round 1 lulus **3600 frame / 0 missing code** (logo **WB Interactive**, **WARTHOG**, & animasi Bugs/Daffy tampil). |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Patch `.pnach` Terverifikasi (`cheats.pnach`, Default Nonaktif)

| Nama Patch | Alamat | Sumber & Status |
| :--- | :---: | :--- |
| **Widescreen 16:9 Hack** | `0x002d1f3c` | `PS2-Widescreen/OPL-Widescreen-Cheats` (`CRASHARKI`), **CRC `0BB7AE9B`**, diverifikasi di BSS (`0x0`). |

> **Catatan:** Kode CodeBreaker/GameShark terenkripsi (`2Axx...`) yang beredar di internet **tidak** dipasang sebagai raw `.pnach` agar game tidak crash.

---

## 🔑 Semua 8 Password Resmi Bawaan Game (`Options → Cheat Codes / Passwords`)

| Password | Efek |
| :---: | :--- |
| `DANGERD` | Unlock **Danger Duck** Mini-Game |
| `HENSAWAY` | Unlock **Hen Grenades** |
| `AMUNKEY` | Mulai dengan **$500 Cash** |
| `PASSPORT` | **Access All Areas** |
| `WEENY` | Unlock **Shrink Ray** |
| `CANNON` | Unlock **Cannon Ball Costume** |
| `OUTTAKE` | Unlock **Duck Danger Battle** Mini-Game |
| `SUITSYOU` | Buka **Costume Doors** gratis |

---

## ⌨️ Tombol Pintas In-Game

| Tombol | Fungsi |
| :---: | :--- |
| `F1` | Buka / tutup **Quick Menu** (Resume, Save/Load, Resolution, Cheats, Keymap, Quit) |
| `F2` | Ganti **Picture Style** (`sharp_edges`, `sharp`, `crisp`, `soft`, dll.) |
| `F5` | **Quick Save** state |
| `F8` | **Quick Load** state |
| `F11` | Toggle **Fullscreen / Windowed** |
| `Select + Start` / `Guide` | Buka **Quick Menu** langsung dari controller |

---

## 🚀 Cara Memainkan

1. Unduh & ekstrak **[`Looney.Tunes.v1.3.1.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/looney-tunes-v1.3.1/Looney.Tunes.v1.3.1.zip)** (`26.99 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/looney-tunes-v1.3.1).
2. Jalankan **`Looney Tunes Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Looney Tunes - Back in Action (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
