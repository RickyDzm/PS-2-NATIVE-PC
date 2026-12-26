<div align="center">

<img src="docs/banner.jpg" alt="Jimmy Neutron: Boy Genius Banner" width="100%" />

# Jimmy Neutron: Boy Genius — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jimmy-neutron-boy-genius-v1.2.2"><img src="https://img.shields.io/badge/Version-v1.2.2-38bdf8?style=for-the-badge" alt="Version v1.2.2" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--20537-f97316?style=for-the-badge" alt="Serial SLUS-20537" />
  <img src="https://img.shields.io/badge/CRC-AE8AC8F2-475569?style=for-the-badge" alt="CRC AE8AC8F2" />
  <img src="https://img.shields.io/badge/Built--In-6_Cheats_+_1_Pass-10b981?style=for-the-badge" alt="6 Cheats + 1 Password" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jimmy-neutron-boy-genius-v1.2.2/Jimmy.Neutron.v1.2.2.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.2.2_(25.15_MB)-38bdf8?style=for-the-badge" alt="Download Jimmy.Neutron.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="Jimmy Neutron: Boy Genius Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.2.2`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | RetroLab Atomic Blue → Rocket Flame Orange dengan scene roket Jimmy & Goddard serta ikon atom `JIMMY NEUTRON`. |
| **⚡ Native Build** | 146 unit C++ (`CRC AE8AC8F2`, NTSC-U `VER 1.00`, VU diinterpretasi langsung saat runtime), round 1 lulus **3600 frame / 0 missing code** (10/11 frame render penuh). |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua 6 Cheat Raw `.pnach` Terverifikasi (`cheats.pnach`, Default Nonaktif)

| # | Cheat | Alamat | Keterangan |
| :-: | :--- | :---: | :--- |
| 1 | **Infinite Health / Energy** | `0x00498340` | Kunci darah ke `3` (BSS 16-bit) |
| 2 | **Infinite Lives** | `0x00498344` | Kunci nyawa ke `9` (BSS 16-bit) |
| 3 | **Extra Lives (Main Game)** | `0x0024e67c` | Ubah pengurangan nyawa menjadi `+1` (`addu` → `addiu v0,v0,1`) |
| 4 | **Infinite Lives (Rocket Game)** | `0x003a5194` | NOP pengurangan nyawa mini-game roket (`sh v0, 0x142(s0)`) |
| 5 | **Extra Lives (Rocket Game)** | `0x003a5190` | Ubah pengurangan nyawa roket `-1` → `+1` |
| 6 | **Hella Neutron Particles (99)** | `0x0049856c` | Set Neutron Particles ke `99` (10 slot BSS) |

> **Catatan:** Kode AR/GS/CB terenkripsi (`0E3C7DF2...` / `D0B05734...`) yang beredar online **tidak** dipasang agar game tidak crash.

---

## 🔑 Password & Rahasia Resmi

- **Start at Level 3:** `KVZQG3Q50LZG`
- **Goldfish Awal (RetroLand):** Tekan `Square` di depan Goddard untuk mengambil goldfish & roket lebih awal.
- **Endless Hole (Out of Bounds):** Di Level 1 dekat gadis pintu masuk, belok kiri ke pagar tanaman lalu lompat ke pagar terakhir.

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

1. Unduh & ekstrak **[`Jimmy.Neutron.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jimmy-neutron-boy-genius-v1.2.2/Jimmy.Neutron.v1.2.2.zip)** (`25.15 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jimmy-neutron-boy-genius-v1.2.2).
2. Jalankan **`Jimmy Neutron Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **Nickelodeon Jimmy Neutron: Boy Genius (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
