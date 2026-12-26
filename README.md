<div align="center">

<img src="docs/banner.jpg" alt="Madagascar: Escape 2 Africa Banner" width="100%" />

# Madagascar: Escape 2 Africa — Native PC Port

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-2-v1.2.2"><img src="https://img.shields.io/badge/Version-v1.2.2-f97316?style=for-the-badge" alt="Version v1.2.2" /></a>
  <img src="https://img.shields.io/badge/Serial-SLUS--21840-22c55e?style=for-the-badge" alt="Serial SLUS-21840" />
  <img src="https://img.shields.io/badge/CRC-6EC0C6C3-475569?style=for-the-badge" alt="CRC 6EC0C6C3" />
  <img src="https://img.shields.io/badge/Built--In-7+9_Codes-10b981?style=for-the-badge" alt="7+9 Codes" />
  <img src="https://img.shields.io/badge/Platform-Windows_64--bit-334155?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64-bit" />
</p>

<p>
  <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-2-v1.2.2/Madagascar.Escape.2.Africa.v1.2.2.zip"><img src="https://img.shields.io/badge/⬇_DOWNLOAD_LAUNCHER-v1.2.2_(33.80_MB)-f97316?style=for-the-badge" alt="Download Madagascar.Escape.2.Africa.v1.2.2.zip" /></a>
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
  <img src="docs/launcher.png" alt="Madagascar 2 Launcher UI" width="88%" />
</p>

---

## ✨ Fitur Utama Launcher (`v1.2.2`)

| Kategori | Detail |
| :--- | :--- |
| **🎨 Tema Kustom** | Savanna Sunset Orange & Safari Jungle Green dengan banner & ikon **Alex, Marty, Gloria & Melman**. |
| **⚡ Native Build** | 315 unit C++ (termasuk 832 init prologue di `0x600000..0x640000`) + **43 program VU** (`12` jump targets, **0 fallback**, `CRC 6EC0C6C3`, NTSC-U `VER 1.01`), round 2 lulus **3600 frame / 0 missing code**. |
| **🖥️ Grafis HD–4K** | `Auto (DX12 -> Vulkan)` / `Direct3D 12` / `Vulkan`, skala internal `1x`–`4x (4K)`, Widescreen `16:9`, Mipmapping, Deinterlacing, `2D Sharpness`, dan `Picture Style (F2)`. |
| **🚀 5 Quick Preset** | Sekali klik: `Fast 1x`, `Balanced 2x`, `HD 3x`, `4K 4x`, dan `60 FPS Boost` plus pilihan **EE Speed / Frame Pace**. |
| **🎮 Kontrol & LED Live** | Indikator hijau real-time (**Keyboard**, **Mouse**, **Controller**), remap tombol penuh, Mouse-as-Stick, dan auto-detect **SDL2 Controller**. |
| **📋 F1 Quick Menu** | Pause overlay **100% solid kontras tinggi** (nol tembus logo game) dengan section **SESSION**, **DISPLAY & PICTURE**, **CONTROLS & EXTRAS**, dan toggle live cheats. |
| **💾 Save & Update** | Kelola Memory Card (`saves\memcard.ps2`) & Quick Save (`F5`/`F8`), serta cek notifikasi **Game Update!** otomatis dari GitHub. |

---

## 🛡️ Semua Cheat & Patch Bawaan (`SLUS-21840`)

### 1. 7 Cheat Raw `.pnach` (Default Nonaktif di `cheats_disabled.txt`)
| Cheat | Alamat | Catatan |
| :--- | :--- | :--- |
| **Widescreen 16:9 Hack** *(Arapapa)* | `201ff08c` | Terverifikasi *byte-for-byte* (`0x3c023f00` di `SLUS_218.40`) |
| **Enable Debug Options** | `20CCD494` | Flag RAM (`00000002`) |
| **Unlock All Levels** | `20CCD410` | Flag RAM (`00000002`) |
| **Infinite Sprint** | `20CCD3B8` | Flag RAM (`00000002`) |
| **Invulnerability - Alex** | `20CCD59C` | Flag RAM (`00000002`) |
| **Invulnerability - Gloria** | `20CCD5C8` | Flag RAM (`00000002`) |
| **Invulnerability - Marty** | `20CCD5F4` | Flag RAM (`00000002`) |

### 2. 9 Kombinasi Ikon Bawaan Game (`Main Menu → Options → Cheats`)
| Cheat | Urutan Ikon |
| :--- | :--- |
| **Infinite Carrot Juice / Sprint** | Marty, Marty, Green Leaf, Green Leaf, Red Leaf, Green Leaf, Red Leaf, Green Leaf |
| **Invulnerability - Alex** | Lion, Lion, Leaf, Giraffe, Pawprint, Pawprint, Lady, Flower |
| **Invulnerability - Gloria** | Hippo, Hippo, Flower, Leaf, Pink Lady, Monkey, Hippo |
| **Fast Mangoes** | Lady, Hippo, Hippo, Flower, Penguin, Pawprint, Pink, Lady |
| **Peppers at Will** | Flower, Penguin, Flower, Leaf, Lady, Lady, Pink, Monkey |
| **Swim Backwards** | Zebra, Pawprint, Zebra, Lady, Hippo, Penguin, Giraffe, Zebra |
| **Minigolf - Ball Stop** | Giraffe, Leaf, Giraffe, Giraffe, Pawprint, Monkey, Lady, Lady |
| **Secret Golf Hole** | Penguin, Pawprint, Monkey, Monkey, Flower, Leaf, Flower, Zebra |
| **Invisible New York Pals** | Pink, Penguin, Pawprint, Monkey, Zebra, Giraffe, Hippo, Leaf |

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

1. Unduh & ekstrak **[`Madagascar.Escape.2.Africa.v1.2.2.zip`](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-2-v1.2.2/Madagascar.Escape.2.Africa.v1.2.2.zip)** (`33.80 MB`) dari [halaman Release](https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-2-v1.2.2).
2. Jalankan **`Madagascar 2 Launcher.exe`**, klik **Browse ISO...**, lalu pilih file ISO PS2 **DreamWorks Madagascar: Escape 2 Africa (USA)** milik sendiri.
3. Klik **PLAY GAME** dan nikmati permainan.

---

<div align="center">

<sub>Tidak menyertakan file ISO, BIOS, atau aset berhak cipta · Bagian dari <a href="https://github.com/RickyDzm/PS-2-NATIVE-PC">PS 2 NATIVE PC — Ricky_Dzm</a></sub>

</div>
