<div align="center">

<img src="docs/banner.jpg" alt="Family Guy Banner" width="100%" />

# Family Guy - Video Game! — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/family-guy-v1.2.2"><img src="https://img.shields.io/badge/Version-v1.2.2-dc2626?style=for-the-badge" alt="Version v1.2.2" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21560-38bdf8?style=for-the-badge" alt="Serial SLUS-21560" />
  <img src="https://img.shields.io/badge/CRC-D2790A77-475569?style=for-the-badge" alt="CRC D2790A77" />
  <img src="https://img.shields.io/badge/Built--In-9_Cheats-10b981?style=for-the-badge" alt="9 Cheats" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/family-guy-v1.2.2/Family.Guy.v1.2.2.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.2.2_(24.34_MB)-dc2626?style=for-the-badge" alt="Download Family.Guy.v1.2.2.zip" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ps2-native-hub-v1.2.2/PS2.Native.Hub.v1.2.2.zip"><img src="https://img.shields.io/badge/🎮_ALL--IN--ONE_HUB-v1.2.2-1e293b?style=for-the-badge" alt="All-in-One Hub" /></a>
  &nbsp;
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/tree/main"><img src="https://img.shields.io/badge/←_SEMUA_GAME-Main_Repo-475569?style=for-the-badge" alt="Main Repo" /></a>
</p>

<sub>Port native Windows tanpa emulator terpisah · <strong>Bring Your Own Disc</strong> · By <strong>Ricky_Dzm</strong></sub>

</div>

---

## 🖼️ Preview Launcher

<p align="center">
  <img src="docs/launcher.png" alt="Family Guy Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.2.2`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Classic Sitcom Crimson & Quahog Sky Blue dengan emblem **`FG`** bergaya TV retro. |
| **⚡ Native Build** | 66 unit C++ + **270 program VU** (`58` jump targets, `212` dari boot ELF, **0 fallback**, `CRC D2790A77`, NTSC-U `VER 1.01`), round 1 lulus **3600 frame / 0 missing code**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**, dan toggle live cheats. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 9 Cheat & Patch Bawaan (`SLUS-21560`)

Aktifkan **`Master Hook`** bersamaan dengan cheat Health / Moon Jump. Semua cheat default nonaktif di `cheats_disabled.txt`:

| Cheat | Keterangan |
| :--- | :--- |
| **Widescreen 16:9 Hack** | Terverifikasi *byte-for-byte* (`0x0011b3a8`, `0x0011b3bc`, `0x0011b3c0`) |
| **60 FPS Patch** | `0x00259698` = `1` |
| **Unlock All Cut Away Games** | `0x00272F90` = `0` |
| **Master Hook** | Terverifikasi *byte-for-byte* (`0x001ba148` / `0x001ba18c` → `0x000C0220`) |
| **Stewie Infinite Health** | Darah Stewie tidak berkurang *(butuh Master Hook)* |
| **Peter Infinite Health** | Darah Peter tidak berkurang *(butuh Master Hook)* |
| **Stewie Moon Jump (Hold X)** | Tahan `X` untuk melompat tinggi *(butuh Master Hook)* |
| **Peter Moon Jump (Hold X)** | Tahan `X` untuk melompat tinggi *(butuh Master Hook)* |
| **Stewie Ray Gun Max (Level 8)** | Buka semua senjata hingga Heat Seekers (`0x0035E884`) |

> **Catatan uji:** Di mode explore headless 3600 frame, layar masih hitam (hanya 6 gambar baru dari thread `ALASD`/`CDARB` aktif) — belum teruji melewati loading/cutscene secara interaktif.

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

1. Unduh & ekstrak **[`Family.Guy.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/family-guy-v1.2.2/Family.Guy.v1.2.2.zip)** (`24.34 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/family-guy-v1.2.2).
2. Jalankan **`Family Guy Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Family Guy - Video Game! (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
