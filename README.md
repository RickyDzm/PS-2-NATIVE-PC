<div align="center">

<img src="docs/banner.jpg" alt="WALL-E Banner" width="100%" />

# WALL-E — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/wall-e-v1.3.1"><img src="https://img.shields.io/badge/Version-v1.3.1-eab308?style=for-the-badge" alt="Version v1.3.1" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21736-dc2626?style=for-the-badge" alt="Serial SLUS-21736" />
  <img src="https://img.shields.io/badge/CRC-C4F479F5-475569?style=for-the-badge" alt="CRC C4F479F5" />
  <img src="https://img.shields.io/badge/Built--In-3_Cheats_+_12_Codes-10b981?style=for-the-badge" alt="12 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/wall-e-v1.3.1/WALL-E.v1.3.1.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.1_(32.19_MB)-eab308?style=for-the-badge" alt="Download WALL-E.v1.3.1.zip" /></a>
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
  <img src="docs/launcher.png" alt="WALL-E Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.1`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Cosmic Blueprint Navy & Solar Yellow dengan emblem merah **`E`** dan banner **WALL•E** resmi. |
| **⚡ Native Build** | 279 unit C++ (termasuk 73 global constructor di `0x0069bae0..0x0069bc00`) + **7 program VU** (`5` jump targets, `CRC C4F479F5`, NTSC-U `VER 1.00`), round 1 lulus **3600 frame / 0 missing code**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9` (juga native di menu Options game), Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ 3 Cheat `.pnach` Terverifikasi & 12 Kode Bawaan Game

> **3 cheat raw `.pnach` terverifikasi byte-for-byte di `SLUS_217.36`** (default nonaktif): `Infinite Health`, `Infinite Beam / Energy`, dan `Have 65536 Points`.

### Kode Bawaan Game (`Options → Cheats`)

### 1. Password Teks
| Password | Efek |
| :--- | :--- |
| `BOTOFMYSTERY` | WALL-E memakai kacamata goggles |
| `BOTOFWAR` | Mengalahkan musuh di jangkauan |
| `EXPLOSIVEWORLD` | Semua kubus biasa menjadi eksplosif |
| `GLOWINTHEDARK` | Area gelap menjadi terang |
| `GOLDENTRACKS` | Jejak roda WALL-E berwarna emas |
| `RAINBOWBLASTER` | Laser berubah warna pelangi |
| `STEALTHARMOR` | Tidak terlihat oleh musuh (Invisibility) |

### 2. Urutan Karakter (Unlockables)
| Urutan | Efek |
| :--- | :--- |
| `WALL-E, Auto, EVE, ZPM` | Unlock semua **Bonus Features** |
| `M-O, Auto, ZPM, EVE` | Unlock semua **Game Content** |
| `Auto, ZPM, M-O, WALL-E` | Unlock semua **Single Player Levels** |
| `WALL-E, M-O, Auto, M-O` | **Invincibility** (Kebal) |
| `WALL-E, EVE, EVE, WALL-E` | **Super Laser Blaster** |

---

## ⌨️ Tombol Pintas In-Game

| Tombol | Fungsi |
| :---: | :--- |
| `F1` | Buka / tutup **Quick Menu** (Resume, Save/Load, Resolution, Keymap, Quit) |
| `F2` | Ganti **Picture Style** (`sharp_edges`, `sharp`, `crisp`, `soft`, dll.) |
| `F5` | **Quick Save** state |
| `F8` | **Quick Load** state |
| `F11` | Toggle **Fullscreen / Windowed** |
| `Select + Start` / `Guide` | Buka **Quick Menu** langsung dari controller |

---

## 🚀 Cara Memainkan

1. Unduh & ekstrak **[`WALL-E.v1.3.1.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/wall-e-v1.3.1/WALL-E.v1.3.1.zip)** (`32.19 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/wall-e-v1.3.1).
2. Jalankan **`WALL-E Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Disney-Pixar WALL-E (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
