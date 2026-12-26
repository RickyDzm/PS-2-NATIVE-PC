<div align="center">

<img src="docs/banner.jpg" alt="Up Banner" width="100%" />

# Up — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/up-v1.3.0"><img src="https://img.shields.io/badge/Version-v1.3.0-38bdf8?style=for-the-badge" alt="Version v1.3.0" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21864-f59e0b?style=for-the-badge" alt="Serial SLUS-21864" />
  <img src="https://img.shields.io/badge/CRC-F78D6593-475569?style=for-the-badge" alt="CRC F78D6593" />
  <img src="https://img.shields.io/badge/Built--In-4_ABC_Codes-10b981?style=for-the-badge" alt="4 ABC Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/up-v1.3.0/Up.v1.3.0.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.0_(35.62_MB)-38bdf8?style=for-the-badge" alt="Download Up.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="Up Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.0`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Paradise Falls Cerulean Sky & Golden Balloon Sunrise dengan banner rumah balon di atas air terjun tepui. |
| **⚡ Native Build** | 328 unit C++ (termasuk 90 global constructor di `0x0075d490..0x0075d5f4`) + **55 program VU** (`35` jump targets, `CRC F78D6593`, NTSC-U `VER 1.00`), round 1 lulus **3600 frame / 0 missing code / 60 FPS**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 4 ABC Cheat Codes Bawaan Game

Masuk ke **Main Menu → Bonuses → Cheats** → gulir ke 4 slot bertanda **`ABC`**, lalu masukkan kode berikut. Untuk mengaktifkan/mematikan saat bermain: **Pause (`Start`) → Cheats → tekan `X`**:

| Kode | Efek |
| :--- | :--- |
| `AVIATORGOGGLES` | Carl memakai kacamata penerbang Charles Muntz |
| `BUTTERFLY` | Russell menarik semua kupu-kupu |
| `CARLHEAVYWEIGHT` | Carl menjadi berat *(jungkat-jungkit melontarkan Russell tinggi)* |
| `BALLOONPARTY` | Melompat sebagai Carl memunculkan ledakan balon warna-warni |

> **Catatan keamanan:** 7 kode raw CodeBreaker/PNACH yang beredar online (`0x5414A0`, `0x541530`, `0x4F7CE4`, `0x4F7CEC`, `0x4CC834`, `0x33CB98`, `0x4DA3E8`/`0x5FB21C`) adalah untuk versi **PAL (`SLES-55531`)** — setelah dicek *byte-for-byte*, alamat tersebut **tidak cocok** dengan `SLUS_218.64` sehingga sengaja tidak dipasang agar game tidak crash.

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

1. Unduh & ekstrak **[`Up.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/up-v1.3.0/Up.v1.3.0.zip)** (`35.62 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/up-v1.3.0).
2. Jalankan **`Up Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Disney-Pixar Up (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
