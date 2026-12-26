# Panduan Permanen Porting Game PS2 Native PC (`v1.2.2`)

Checklist & alur standar dari file `.iso` sampai terbit di **PS2 Native PC Hub** & **GitHub Releases**.

---

## Prasyarat & Path Penting

- **Repo utama:** `D:\PS 2 NATIVE\ps2-native-recomp` (branch `main`)
- **Folder output portable:** `D:\PS 2 NATIVE\Games\<Nama Game>\` (spasi rapi, tanpa tanda `-` berlebih)
- **Folder arsip rilis:** `D:\PS 2 NATIVE\Releases\<Nama Game> v1.2.2.zip`
- **Bash untuk `port.sh`:** `D:\PS 2 NATIVE\ps2-native-recomp\tools\portable\mingit\usr\bin\bash.exe`
- **Compiler Launcher/Hub:** `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- **CLI pendukung:** `Python 3` (+ `Pillow`), `git`, `gh` CLI (authenticated), `curl.exe`
- **AI Banner Lokal (Gratis, Tanpa Kuota):** **SD WebUI Forge** di `D:\AI\`
  - Model: `D:\AI\webui\models\Stable-diffusion\Juggernaut-XL_v9_RunDiffusionPhoto_v2.safetensors` (`6.62 GB`)
  - Jalankan via API (RTX 4060 Laptop): `python.exe launch.py --api --skip-install` (`http://127.0.0.1:7860`, cek readiness lewat `/sdapi/v1/progress`, matikan setelah selesai agar VRAM/RAM bebas)
- **Alat bantu permanen di repo (`launcher-template\tools\`):**
  - `set_exe_icon.exe` (`set_exe_icon.cs`) — tanam `icon.ico` ke `bin\ps2run.exe`
  - `capture_one.exe` (`capture_one.cs`) — ambil screenshot GUI launcher
  - `creator_logo.ico` — ikon untuk `PS2 Native Hub.exe`
  - `sync_all_hub_versions.py` — sinkronkan `.hub_version.json` untuk semua game
  - `sync_sizes.py` — sinkronkan `SizeLabel` di `GameHub.cs` & tabel `main/README.md`
  - `full_audit.py` — audit menyeluruh folder `Games\`, `Releases\`, kode, & GitHub API
  - *(Jika clone ulang di PC baru, compile sekali:)*
    ```powershell
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $t = "D:\PS 2 NATIVE\ps2-native-recomp\launcher-template\tools"
    & $csc /nologo /target:exe /optimize+ "/out:$t\set_exe_icon.exe" "$t\set_exe_icon.cs"
    & $csc /nologo /target:exe /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll "/out:$t\capture_one.exe" "$t\capture_one.cs"
    ```
- **Aturan Wajib Cheat:** Cari **semua** cheat/patch (`.pnach`, Widescreen, `60 FPS`, CodeBreaker/GS, password & kode tombol). Verifikasi **setiap alamat raw *byte-for-byte*** terhadap ELF asli sebelum dipasang.

---

## Diagram Alur (9 Tahap)

```mermaid
flowchart TD
    A["1. Inspeksi ISO"] --> B["2. Riset Cheat & Patch"]
    B --> C["3. port.sh --native-only"]
    C --> D["4. Cek frame_*.ppm & explore.log"]
    D --> E["5. Verifikasi Byte Cheat ke ELF"]
    E --> F["6. Aset & Tema Launcher/Hub"]
    F --> G["7. Pack Portable + Embed Ikon + ZIP"]
    G --> H["8. Screenshot Launcher + Boot 90 Frame"]
    H --> I["9. Branch Bersih, Push, Release & Sync JSON"]
```

---

## Tahap Demi Tahap

### 1. Inspeksi ISO
Baca `SYSTEM.CNF` dan header ELF di dalam `.iso`:
- Catat **Serial** (`SLUS`/`SLES`/`SLPS`), **VER**, **VMODE** (`NTSC`/`PAL`), ukuran ELF, dan **ELF CRC32**.
- Gunakan `<slug>` huruf kecil dengan tanda `-` (mis. `jimmy-neutron-boy-genius`).

### 2. Riset Semua Cheat & Patch
Cari dari semua sumber:
- `PS2-Widescreen/OPL-Widescreen-Cheats` (`CHT/<SERIAL>.cht`)
- Repo patch PCSX2 (`_CRC.pnach` — sesuaikan dengan **PCSX2 CRC** yang dicetak `port.sh`)
- Raw CodeBreaker / GameShark unencrypted
- Kode tombol & password resmi bawaan game

> **Jangan pernah** memasang kode terenkripsi (`2Axx...`, `2816xxxx`, `0E3C7DF2...`) sebagai raw `.pnach`.

### 3. Translasi & Build Native (`port.sh`)
Selalu sertakan flag **`--native-only`** (tanpa flag ini skrip akan mencoba mengunduh Emscripten SDK):

```powershell
& "D:\PS 2 NATIVE\ps2-native-recomp\tools\portable\mingit\usr\bin\bash.exe" -lc "cd '/d/PS 2 NATIVE/ps2-native-recomp' && bash scripts/port.sh <slug> '/d/5. Bahasa Indonesia/BARU/<Nama>.iso' --native-only"
```

- Catat **PCSX2 CRC**, jumlah **unit C++**, jumlah **program VU**, dan status round (`frame limit reached, 0 new entry points`).
- **Jika gagal 1-per-round karena missing constructor** (umum di game Asobo Studio / Jackass): dump seluruh tabel pointer `.ctors` dari ELF ke `games/<slug>/entries.txt` lalu jalankan ulang.

### 4. Cek Visual & Log
- Periksa `games/<slug>/shots/frame_*.ppm` (gabungkan jadi strip PNG) untuk memastikan logo, FMV, atau title screen tampil dan tidak hitam semua.
- Cek bagian akhir `games/<slug>/explore.log` (jumlah primitives, IPU qwords, VU fallback, atau unmapped memory access).

### 5. Verifikasi Alamat Cheat *Byte-for-Byte*
Parse program header ELF (`games/<slug>/disc/<SERIAL>`) dan periksa nilai word asli di tiap alamat patch:
- **Cocok & aman** (mis. instruksi `jal`/`addu`/`sh`/`swc1` sesuai konteks, atau berada di `BSS/0x0`) → **pasang** ke `game\cheats.pnach`.
- **Tidak cocok / berisiko** (mis. alamat salah region, `nop` diganti branch tanpa bukti, atau `jal`+delay slot tertimpa) → **kecualikan** dan catat alasannya di komentar `cheats.pnach`.
- Masukkan semua nama section `[...]` ke `game\cheats_disabled.txt` agar default **nonaktif**.

### 6. Aset & Tema Kustom
- **`game\banner.jpg` (`1344×756`):** buat **ilustrasi *cinematic* seragam** tanpa teks/logo dengan sisi kiri gelap (agar judul launcher terbaca jelas).
  - Gunakan **SD WebUI Forge lokal (`D:\AI\`, Juggernaut XL v9)** via `http://127.0.0.1:7860/sdapi/v1/txt2img` (`1344×756`, `DPM++ 2M Karras`, `28` steps, `CFG 5.5`, ~28 detik/gambar di RTX 4060 Laptop) — gratis & tanpa kuota.
  - Tambahkan gradasi gelap halus di sisi kiri bila perlu. **Jangan** pakai tempelan logo/frame `frame_*.ppm` polos sebagai banner galeri.
- **`game\icon.ico` (`512×512`, multi-size `256/128/64/48/32/16`):** potong logo/emblem asli game dan beri border/glow sesuai tema.
- Update 3 file di `launcher-template/`:
  1. `GameHub.cs` — tambah `CatalogGame` baru (`Title`, `Serial`, `Tag`, `ReleaseTag`, `SizeLabel`, `DownloadUrl` harus sama persis dengan nama asset GitHub, `ReleaseUrl`, `AccentA`, `AccentB`).
  2. `GameLauncher.cs` — tambah blok `else if (serial.Contains("<SERIAL>") || title.Contains("<keyword>"))` dengan tema warna unik.
  3. `publish_update.ps1` — tambah entri `@{ Slug; Base; Title; TagBase; Launcher }`.

### 7. Packaging Portable (`Games\<Nama Game>\`)
Isi wajib folder game:
- `bin\` — semua `.exe` & `.dll` dari `build/native-<slug>/`
- `game\` — `modules/`, `vu0/`, `vu1/`, `vu1-live/`, `keys.ini`, `creator_logo.png`, `banner.jpg`, `icon.ico`, `cheats.pnach`, `cheats_disabled.txt`
- `saves\states\` — folder kosong (jangan diikutkan ke dalam ZIP)
- `creator_logo.png`, `game.json`, `launcher_settings.json`

Langkah akhir packaging:
1. Tanam `icon.ico` ke `bin\ps2run.exe` memakai `launcher-template\tools\set_exe_icon.exe` (menghilangkan ikon kepiting merah).
2. Compile `<Nama Game> Launcher.exe` dari `launcher-template\GameLauncher.cs` via `csc.exe` dengan `/win32icon:<icon.ico>` (sertakan `/r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll`).
3. Zip ke `D:\PS 2 NATIVE\Releases\<Nama Game> v1.2.2.zip` (tanpa `saves/`, `.hub_version.json`, `.launcher_update_cache.json`, dan `launcher_settings.json`).

### 8. Uji Akhir
1. Ambil screenshot GUI launcher (`launcher-template\tools\capture_one.exe`) dan cek visual: ikon, banner, warna tema, `Disc ready`, jumlah `Cheats (0/N)`.
2. Uji boot live 90 frame (pastikan `exit code 0`):
   ```powershell
   & "D:\PS 2 NATIVE\Games\<Nama Game>\bin\ps2run.exe" --game-dir "D:\PS 2 NATIVE\Games\<Nama Game>\game" --disc "D:\5. Bahasa Indonesia\BARU\<Nama>.iso" --frames 90
   ```

### 9. Update Hub & Publikasi GitHub
1. Isi `SizeLabel` di `GameHub.cs` dengan ukuran MB aktual dari ZIP.
2. Update `README.md` di `main` (badge total game, judul galeri, grid banner, baris tabel, dan `<details>` cheat).
3. Rebuild `D:\PS 2 NATIVE\PS2 Native Hub.exe` via `csc.exe` dan bungkus ulang `Releases\PS2 Native Hub v1.2.2.zip` (isi: `PS2 Native Hub.exe` + `creator_logo.png`).
4. Commit `main` (`README.md`, `launcher-template/{GameHub.cs,GameLauncher.cs,publish_update.ps1}`).
5. Buat **orphan branch bersih** `<slug>` menggunakan byte **LF** (hindari `\r` dari Python `text=True` di Windows), berisi **hanya**:
   - `README.md`
   - `docs/banner.jpg`
   - `docs/launcher.png`
6. **Push `main` dan `<slug>` terlebih dahulu** (mencegah error `HTTP 422 target_commitish is invalid`):
   ```powershell
   git -C "D:\PS 2 NATIVE\ps2-native-recomp" push origin main <slug>
   ```
7. Buat release game & jadikan **Hub tetap `Latest`**:
   ```powershell
   gh release create <slug>-v1.2.2 "D:\PS 2 NATIVE\Releases\<Nama Game> v1.2.2.zip" --repo RickyDzm/PS-2-NATIVE-PC --target <slug> --title "<Judul> - Native PC Port v1.2.2" --notes "<ringkasan>"
   gh release upload ps2-native-hub-v1.2.2 "D:\PS 2 NATIVE\Releases\PS2 Native Hub v1.2.2.zip" --repo RickyDzm/PS-2-NATIVE-PC --clobber
   gh release edit ps2-native-hub-v1.2.2 --repo RickyDzm/PS-2-NATIVE-PC --latest
   ```
8. Sinkronkan `.hub_version.json` dari GitHub API agar Hub tidak menampilkan notifikasi update palsu (atau jalankan `launcher-template\tools\sync_all_hub_versions.py` untuk semua game sekaligus):
   ```powershell
   gh api repos/RickyDzm/PS-2-NATIVE-PC/releases/tags/<slug>-v1.2.2 --jq '{tag: .tag_name, name: .assets[0].name, size: .assets[0].size, updatedAt: .assets[0].updated_at}' | Out-File -Encoding utf8 "D:\PS 2 NATIVE\Games\<Nama Game>\.hub_version.json"
   ```
9. *(Opsional / berkala)* Jalankan `python launcher-template\tools\full_audit.py` dan `python launcher-template\tools\sync_sizes.py` untuk memastikan 0 link 404, 0 `.hub_version.json` bocor di ZIP, dan semua ukuran MB tepat.

---

## Ringkasan Pelajaran / Hindari Error Berulang

- Nama asset ZIP di GitHub mengubah spasi menjadi titik (`.`): pastikan `DownloadUrl` di `GameHub.cs` memakai titik (contoh: `Looney.Tunes.v1.2.2.zip`).
- `ps2run.exe` memakai argumen `--frames 90`, `--game-dir`, `--disc` (bukan argumen posisional).
- Jangan jalankan `gh release create --target <slug>` bersamaan dengan `git push` — selalu push branch lebih dulu.
- Selalu gunakan `encoding="utf-8", newline="\n"` & raw `bytes` saat memanggil `git mktree` di Windows.
- Simpan `saves/` di luar ZIP rilis.
