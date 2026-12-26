<div align="center">

<img src="docs/banner.jpg" alt="Ratatouille Banner" width="100%" />

# Ratatouille — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ratatouille-v1.3.0"><img src="https://img.shields.io/badge/Version-v1.3.0-d97706?style=for-the-badge" alt="Version v1.3.0" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21541-0ea5e9?style=for-the-badge" alt="Serial SLUS-21541" />
  <img src="https://img.shields.io/badge/CRC-7A07717B-475569?style=for-the-badge" alt="CRC 7A07717B" />
  <img src="https://img.shields.io/badge/Built--In-19_Secret_Codes-10b981?style=for-the-badge" alt="19 Secret Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ratatouille-v1.3.0/Ratatouille.v1.3.0.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.3.0_(33.35_MB)-d97706?style=for-the-badge" alt="Download Ratatouille.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="Ratatouille Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.3.0`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Parisian Midnight Blue & Warm Bistro Copper-Gold dengan banner dapur Paris & Menara Eiffel dan badge `Ricky_Dzm`. |
| **⚡ Native Build** | 267 unit C++ (termasuk 95 global constructor di `0x00668ac4..0x00668c3c`) + **114 program VU** (`80` jump targets, `CRC 7A07717B`, NTSC-U `VER 1.00`), round 1 lulus **3600 frame / 0 missing code / 60 FPS**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 19 Cheat Bawaan Game (Gusteau's Shop → Secrets)

Masuk ke **Main Menu → Extras → Gusteau's Shop → Secrets**, pilih slot **Code**, lalu masukkan password (**case-sensitive**):

| Slot | Kode | Efek |
| :---: | :--- | :--- |
| `Code 01` | `Pieceocake` | Unlock **Very Easy** difficulty |
| `Code 02` | `Myhero` | No impact & no damage dari musuh |
| `Code 03` | `Shielded` | No damage dari musuh *(air & jatuh tetap)* |
| `Code 04` | `Spyagent` | Tidak terdeteksi musuh |
| `Code 05` | `Ilikeonions` | Remy kentut saat lompat |
| `Code 06` | `Hardfeelings` | Serangan sundulan (headbutt) |
| `Code 07` | `Slumberparty` | Unlock **Multiplayer** mode |
| `Code 08` | `Gusteauart` | Unlock semua **Concept Art** |
| `Code 09` | `Gusteauship` | Unlock semua **4 Championship** |
| `Code 10` | `Mattelme` | Unlock semua mini-game (SP & MP) |
| `Code 11` | `Gusteauvid` | Unlock semua **Videos** |
| `Code 12` | `Gusteaures` | Unlock semua **Bonus Artworks** |
| `Code 13` | `Gusteaudream` | Unlock semua **Dream Worlds** |
| `Code 14` | `Gusteauslide` | Unlock semua **Slides** |
| `Code 15` | `Gusteaulevel` | Unlock semua single-player mini-game |
| `Code 16` | `Gusteaucombo` | **Unlock SEMUA item** di Gusteau's Shop |
| `Code 17` | `Gusteaupot` | **+5.000** Gusteau Points |
| `Code 18` | `Gusteaujack` | **+10.000** Gusteau Points |
| `Code 19` | `Gusteauomni` | **+50.000** Gusteau Points |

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

1. Unduh & ekstrak **[`Ratatouille.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ratatouille-v1.3.0/Ratatouille.v1.3.0.zip)** (`33.35 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ratatouille-v1.3.0).
2. Jalankan **`Ratatouille Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Disney-Pixar Ratatouille (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
