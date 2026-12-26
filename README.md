<div align="center">

<img src="docs/banner.jpg" alt="Toy Story 3 Banner" width="100%" />

# Toy Story 3 — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/toy-story-3-v1.3.0"><img src="https://img.shields.io/badge/Version-v1.3.0-0ea5e9?style=for-the-badge" alt="Version v1.3.0" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21931-f59e0b?style=for-the-badge" alt="Serial SLUS-21931" />
  <img src="https://img.shields.io/badge/CRC-EA6A9009-475569?style=for-the-badge" alt="CRC EA6A9009" />
  <img src="https://img.shields.io/badge/Built--In-5+4_Codes-10b981?style=for-the-badge" alt="5+4 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/toy-story-3-v1.3.0/Toy.Story.3.v1.3.0.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.0_(34.19_MB)-0ea5e9?style=for-the-badge" alt="Download Toy.Story.3.v1.2.2.zip" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ps2-native-hub-v1.3.0/PS2.Native.Hub.v1.3.0.zip"><img src="https://img.shields.io/badge/🎮_ALL--IN--ONE_HUB-v1.3.0-1e293b?style=for-the-badge" alt="All-in-One Hub" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/tree/main"><img src="https://img.shields.io/badge/←_SEMUA_GAME-Main_Repo-475569?style=for-the-badge" alt="Main Repo" /></a>
</p>

<sub>Port native Windows tanpa emulator terpisah · <strong>Bring Your Own Disc</strong> · By <strong>Ricky_Dzm</strong></sub>

</div>

---

## 🖼️ Preview Launcher

<p align="center">
  <img src="docs/launcher.png" alt="Toy Story 3 Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.0`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Andy's Sky Royal Blue & Sheriff Gold dengan banner kamar mainan Pixar dan ikon lencana sheriff + sayap space ranger. |
| **⚡ Native Build** | 303 unit C++ (termasuk 98 global constructor di `0x00720f64..0x007210e8`) + **57 program VU** (`34` jump targets, `CRC EA6A9009`, NTSC-U `VER 1.00`), round 1 lulus **3600 frame / 0 missing code / 60 FPS**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**, dan toggle live cheats. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua Cheat & Patch Bawaan (`SLUS-21931`)

### 1. Cheat Raw `.pnach` (Terverifikasi Byte-for-Byte di `SLUS_219.31`, default nonaktif)
| Cheat | Alamat |
| :--- | :--- |
| **Widescreen 16:9 Hack** *(Arapapa)* | `204f6ee8`, `204f6ef0` |
| **Unlock All In-Game Cheats** *(luc-ita)* | `2065A0A4` |
| **Free Purchases / Unlock Content With Any Money** *(luc-ita)* | `20345084`, `202D69B8` |
| **Go Through Objects and Walls** *(luc-ita)* | `20512E40`, `20512E44` |
| **Jump and Walk in Mid-Air** *(luc-ita)* | `2049864C` |

### 2. Bonus Cheat Codes Bawaan Game (`Main Menu → Bonus → Cheat Codes`)
| Kode | Efek |
| :--- | :--- |
| `BLASER` | Buzz dapat menggunakan laser di semua level Story Mode |
| `OLDMOV` | Filter visual film klasik (old movie) |
| `3DGLAS` | Alien hijau memakai kacamata 3D |
| `BANDIT` | Woody memakai topeng bandit |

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

1. Unduh & ekstrak **[`Toy.Story.3.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/toy-story-3-v1.3.0/Toy.Story.3.v1.3.0.zip)** (`34.19 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/toy-story-3-v1.3.0).
2. Jalankan **`Toy Story 3 Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Disney-Pixar Toy Story 3 (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
