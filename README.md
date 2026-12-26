<div align="center">

<img src="docs/banner.jpg" alt="Jackass: The Game Banner" width="100%" />

# Jackass: The Game — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jackass-v1.3.1"><img src="https://img.shields.io/badge/Version-v1.3.1-facc15?style=for-the-badge" alt="Version v1.3.1" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21627-ef4444?style=for-the-badge" alt="Serial SLUS-21627" />
  <img src="https://img.shields.io/badge/CRC-0204033A-475569?style=for-the-badge" alt="CRC 0204033A" />
  <img src="https://img.shields.io/badge/Built--In-2_Button_Codes-10b981?style=for-the-badge" alt="2 Button Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jackass-v1.3.1/Jackass.The.Game.v1.3.1.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.1_(32.66_MB)-facc15?style=for-the-badge" alt="Download Jackass.The.Game.v1.3.1.zip" /></a>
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
  <img src="docs/launcher.png" alt="Jackass: The Game Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.1`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Stunt Hazard Yellow & Warning Red dengan logo resmi **MTV jackass the game** & badge peringatan `!`. |
| **⚡ Native Build** | 303 unit C++ (termasuk 83 global constructor di `0x006af690..0x006af7d8`) + **3 program VU** (`2` jump targets, **0 fallback**, `CRC 0204033A`, NTSC-U `VER 1.01`), round 1 lulus **3600 frame / 0 missing code**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 2 Cheat Tombol Bawaan Game (`Main Menu / Jackass Mart`)

| Cheat | Urutan Tombol |
| :--- | :--- |
| **Unlock All Episodes** | `L2, L2, Circle, Circle, Square, Circle, Triangle, Circle, L1, Circle, L2, Circle` |
| **Unlock All Jackass Characters & Costumes** | `L1, Circle, Left, Left, Circle, L2, L2, Right` |

> **Catatan:** Alamat Widescreen dari web (`0x00108304`) sudah dicek *byte-for-byte* di `SLUS_216.27` dan ternyata instruksi `jal 0x1086d0` — sengaja tidak dipasang agar game tidak crash.  
> **Catatan uji:** Di mode explore headless 3600 frame, layar loading **`MTV jackass the game`** tampil jernih, namun terdapat *unmapped memory access* selama loading bar berlangsung.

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

1. Unduh & ekstrak **[`Jackass.The.Game.v1.3.1.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jackass-v1.3.1/Jackass.The.Game.v1.3.1.zip)** (`32.66 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jackass-v1.3.1).
2. Jalankan **`Jackass Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Jackass - The Game (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
