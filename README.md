<div align="center">

<img src="docs/banner.jpg" alt="Madagascar Banner" width="100%" />

# Madagascar — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-v1.3.1"><img src="https://img.shields.io/badge/Version-v1.3.1-f59e0b?style=for-the-badge" alt="Version v1.3.1" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21015-0ea5e9?style=for-the-badge" alt="Serial SLUS-21015" />
  <img src="https://img.shields.io/badge/CRC-E1F4BD26-475569?style=for-the-badge" alt="CRC E1F4BD26" />
  <img src="https://img.shields.io/badge/Built--In-WS+3_Codes-10b981?style=for-the-badge" alt="WS+3 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-v1.3.1/Madagascar.v1.3.1.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.1_(31.23_MB)-f59e0b?style=for-the-badge" alt="Download Madagascar.v1.3.1.zip" /></a>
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
  <img src="docs/launcher.png" alt="Madagascar Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.1`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Moonlight Jungle Cyan & Bamboo Gold dengan banner hutan bulan purnama & ikon **Mort**. |
| **⚡ Native Build** | 129 unit C++ + **249 program VU** (`164` jump targets, `61` dari boot ELF, **0 fallback**, `CRC E1F4BD26`, NTSC-U `VER 3.01`), round 1 lulus **3600 frame / 0 missing code**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**, dan toggle live cheats. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua Cheat & Patch Bawaan (`SLUS-21015 v3.01`)

### 1. Patch `.pnach` (Terverifikasi AOB di `SLUS_210.15 v3.01`, default nonaktif)
| Patch | Alamat | Bukti |
| :--- | :--- | :--- |
| **Widescreen 16:9 Zoom (v3.01)** *(Arapapa)* | `2014b3e0` | Unique AOB hit (`3c013f00` → `3c013f21`) |

> **Catatan keamanan:** Patch 60 FPS v1.00 (`0x004b0304`) **tidak cocok** di revisi `v1.3.1` (alamat tersebut berisi string `"out of memory"`) — sengaja tidak dipasang agar game tidak crash.

### 2. 3 Cheat Tombol Bawaan Game (Masukkan saat bermain tanpa pause)
| Cheat | Tombol |
| :--- | :--- |
| **All Power-Ups** | `Circle, X, X, Circle, Triangle, L1, Square, R1, L1` |
| **Invincibility** | `Up, Down, X, X, R1, L1, R2, L2, Triangle, Square, Circle` |
| **Level Select** | `R1, R1, Circle, L2, L1, X, Triangle, R1, Triangle` |

> **Easter Egg (New York Zoo):** Biarkan Marty diam di atas treadmill — ia akan menyerah dan memunculkan 3 koin emas gratis.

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

1. Unduh & ekstrak **[`Madagascar.v1.3.1.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-v1.3.1/Madagascar.v1.3.1.zip)** (`31.23 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-v1.3.1).
2. Jalankan **`Madagascar Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **DreamWorks Madagascar (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
