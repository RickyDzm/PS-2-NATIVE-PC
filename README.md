<div align="center">

<img src="docs/banner.jpg" alt="Mortal Kombat: Shaolin Monks Banner" width="100%" />

# Mortal Kombat: Shaolin Monks — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/shaolin-monks-v1.2.2"><img src="https://img.shields.io/badge/Version-v1.2.2-dc2626?style=for-the-badge" alt="Version v1.2.2" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21087-f59e0b?style=for-the-badge" alt="Serial SLUS-21087" />
  <img src="https://img.shields.io/badge/CRC-455DD546-475569?style=for-the-badge" alt="CRC 455DD546" />
  <img src="https://img.shields.io/badge/Built--In-13_Cheats_+_3_Codes-10b981?style=for-the-badge" alt="13 Cheats + 3 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/shaolin-monks-v1.2.2/Shaolin.Monks.v1.2.2.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.2.2_(30.79_MB)-dc2626?style=for-the-badge" alt="Download Shaolin.Monks.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="Mortal Kombat: Shaolin Monks Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.2.2`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Dragon Blood Crimson → Shaolin Ember Gold dengan medali naga **Mortal Kombat: Shaolin Monks**. |
| **⚡ Native Build** | 231 unit C++ + **34 program VU** (`8` jump targets, `25` dari boot ELF, **0 fallback**, `CRC 455DD546`, NTSC-U `VER 1.02`), round 1 lulus **3600 frame / 0 missing code** (12/12 frame render penuh termasuk title screen Bahasa Indonesia). |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 13 Cheat `.pnach` Terverifikasi (`cheats.pnach`, Default Nonaktif)

| # | Cheat / Patch | Alamat | Keterangan |
| :-: | :--- | :---: | :--- |
| 1 | **Widescreen 16:9** | `0x004f4b38` | `PS2-Widescreen` + border fix + FMV fix (verified `SLUS_210.87`) |
| 2 | **Disable Blur / Bloom** | `0x002279e4` | NOP post-processing blur agar gambar lebih tajam (`Gabominated`) |
| 3 | **Infinite Energy / Health** | `0x00169514` | NOP pengurangan energy (`swc1 f0, 0x10(s0)`) |
| 4 | **Infinite Health (Codejunkies)** | `0x005cce30` | Kunci float darah ke `100.0` (BSS) |
| 5 | **Fatality Meter Always Full** | `0x00c2e238` | Meter Fatality/Brutality penuh (`400.0` RAM) |
| 6 | **Experience Points Never Go Down** | `0x00174c64` | Beli jurus tidak mengurangi EXP |
| 7 | **Always Max Enemies Killed (9999)** | `0x0017452c` | Counter musuh `9999` |
| 8 | **Kwik Kombo Kount (+10/hit)** | `0x00175940` | +10 kombo setiap pukulan |
| 9 | **Super Kombo Kount (+100/hit)** | `0x00175940` | +100 kombo setiap pukulan |
| 10 | **Unlock Scorpion (Story Mode)** | `0x005d82b8` | Buka Scorpion di Story & Versus |
| 11 | **Unlock Sub-Zero (Story Mode)** | `0x005d82b4` | Buka Sub-Zero di Story & Versus |
| 12 | **Unlock Mortal Kombat II Arcade** | `0x005d82b0` | Buka game klasik **MK2** di menu Kontent |
| 13 | **Unlock All Arenas / Art / Movies** | `0x005d828c` | Buka seluruh konten bonus |

> **Dikecualikan (tidak aman setelah cek byte ELF):** `60 FPS Patch` (`0x115ae8 = 0x00000000` NOP → berisiko jika diganti branch), `Inf HP alt` (`0x1eb0b0 = jal`), dan baris terenkripsi CodeBreaker (`2816xxxx` / `2801xxxx`).

---

## 🔑 Semua 3 Cheat Tombol Resmi (`Main Menu` · Tahan `L2`, masukkan urutan, lepas `L2`)

| Cheat | Urutan Tombol |
| :--- | :--- |
| **Unlock Scorpion** | `Square, Up, L1, R1, Left, Right, Square` |
| **Unlock Sub-Zero** | `Square, Down, Up, L1, L1, Up, Square` |
| **Unlock Mortal Kombat II Arcade** | `Square, Up, Down, Right, Left, R2, Square` |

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

1. Unduh & ekstrak **[`Shaolin.Monks.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/shaolin-monks-v1.2.2/Shaolin.Monks.v1.2.2.zip)** (`30.79 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/shaolin-monks-v1.2.2).
2. Jalankan **`Shaolin Monks Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Mortal Kombat: Shaolin Monks (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
