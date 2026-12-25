<div align="center">

<img src="docs/banner.jpg" alt="SpongeBob SquarePants: The Movie Banner" width="100%" />

# SpongeBob SquarePants: The Movie — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/spongebob-the-movie-v1.2.2"><img src="https://img.shields.io/badge/Version-v1.2.2-14b8a6?style=for-the-badge" alt="Version v1.2.2" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--20904-facc15?style=for-the-badge" alt="Serial SLUS-20904" />
  <img src="https://img.shields.io/badge/CRC-536FEB77-475569?style=for-the-badge" alt="CRC 536FEB77" />
  <img src="https://img.shields.io/badge/Built--In-2_Patches_+_9_Codes-10b981?style=for-the-badge" alt="2 Patches + 9 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/spongebob-the-movie-v1.2.2/SpongeBob.SquarePants.-.The.Movie.v1.2.2.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.2.2_(32.35_MB)-14b8a6?style=for-the-badge" alt="Download SpongeBob.SquarePants.-.The.Movie.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="SpongeBob SquarePants: The Movie Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.2.2`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Bikini Bottom Teal → Sponge Sandy Gold dengan banner terumbu karang *cinematic* & ikon `SB`. |
| **⚡ Native Build** | 241 unit C++ + 5 program VU1 (`CRC 536FEB77`, NTSC-U), layar legal THQ / Heavy Iron / Criterion ter-render jernih di frame 300. *(Catatan: explore berhenti di frame 566 karena `missing code at 0x00000000`, `ra 0x001103BC`.)* |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Patch `.pnach` Terverifikasi (`cheats.pnach`, Default Nonaktif)

| # | Patch | Alamat | Keterangan |
| :-: | :--- | :---: | :--- |
| 1 | **Widescreen Hack** | `0x00437710` | `PS2-Widescreen` 16:9 (`CRC 536FEB77`, 7/9 word cocok byte-for-byte; format 8-digit hex sudah diperbaiki) |
| 2 | **NTSC Mode / FMV Skip** | `0x0049F310` | Flip `BEQ -> BNE` (`Gabominated`, aslinya untuk disc PAL `SLES-52895`; default OFF) |

---

## 🔑 Semua 9 Cheat Pause Resmi (`Pause` → Tahan `L1 + L2 + R1 + R2`)

| Cheat | Urutan Tombol |
| :--- | :--- |
| **All Six Health Slots** | `Circle, Circle, Circle, Circle, Square, Circle, Square, Circle` |
| **Unlock All Moves** | `Square, Square, Circle, Square, Circle, Circle, Square, Square` |
| **Upgrade All Moves to Macho** | `Square, Square, Circle, Square, Circle, Circle, Square, Circle` |
| **Unlock All Locked Tasks** | `Circle, Square, Circle, Circle, Square, Circle, Square, Square` |
| **Double Manliness Points** | `Circle, Circle, Square, Square, Circle, Square, Square, Circle` |
| **SpongeBob Caveman Costume** | `Square, Square, Square, Square, Circle, Square, Square, Square` |
| **SpongeBob Ripped Shorts Costume** | `Square, Square, Square, Square, Circle, Square, Square, Circle` |
| **Patrick Caveman Costume** | `Square, Square, Square, Square, Circle, Square, Circle, Circle` |
| **Patrick Goofy Goober Costume** | `Square, Square, Square, Square, Circle, Square, Circle, Square` |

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

1. Unduh & ekstrak **[`SpongeBob.SquarePants.-.The.Movie.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/spongebob-the-movie-v1.2.2/SpongeBob.SquarePants.-.The.Movie.v1.2.2.zip)** (`32.35 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/spongebob-the-movie-v1.2.2).
2. Jalankan **`SpongeBob Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Nickelodeon SpongeBob SquarePants: The Movie (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
