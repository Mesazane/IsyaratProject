# Isyarat · proyek Unity (PICO 4 / PICO 4 Ultra, mixed reality)

Build untuk kontrak proyek akhir kami (`../README.md`): pelajaran latihan **SIBI (Sistem Isyarat Bahasa Indonesia)**. **Dr. Lintang** mencontohkan sepuluh isyarat, pelajar menirukan dengan tangannya sendiri, dan aplikasi memeriksa **bentuk tangan, arah telapak, lokasi, dan gerakan**, lalu menyebut satu bagian yang perlu diubah.

**Unity 6000.6.0f1** · OpenXR · PICO Unity OpenXR SDK 1.4.1 (tertanam di `Packages/`) · XR Hands · URP · tanpa kontroler · **hanya PICO 4 dan PICO 4 Ultra**.

> Kontrak (`../README.md`) masih menulis ASL dan Meta Quest 3. Proyek ini sekarang memakai SIBI dan PICO; perbarui kontrak (bagian 0, 3, 5, 8, 9) agar sesuai.

## Membuka proyek

1. Unity Hub → **Add** → pilih folder `Isyarat` → buka dengan **6000.6.0f1** yang dipasang lewat Hub, dengan modul **Android Build Support + OpenJDK + Android SDK & NDK Tools**.
2. **Isyarat → 1 · Atur proyek untuk PICO 4 dan 4 Ultra**: mengatur Android (ARM64, IL2CPP, Vulkan, API 29+), URP, OpenXR dengan PICO Support + OpenXR Passthrough + Hand Tracking Subsystem + profil Hand Interaction, mematikan fitur PICO yang tidak dipakai (Body Tracking, Scene Capture, Spatial Anchor, Spatial Mesh), dan menyalakan **Hand Tracking** PICO (frekuensi tinggi 60 Hz).
3. **Project Settings → XR Plug-in Management → Project Validation** (tab Android) → **Fix All**.

## Mencoba tanpa headset

Tekan **Play** di `IsyaratLesson`. Simulator desktop menggantikan tangan Anda:

| Tombol | Fungsi |
| --- | --- |
| Mouse kanan + gerak | melihat sekeliling |
| WASD | berjalan |
| Klik kiri | menekan tombol panel |
| **Spasi** | memperagakan isyarat dengan benar |
| **1 / 2 / 3 / 4** | memperagakan dengan bentuk tangan / arah telapak / lokasi / gerakan keliru |
| H | menyembunyikan tangan (pelacakan hilang) |
| L / R | tangan isyarat kiri / kanan (sebelum kalibrasi) |
| C | memosisikan ulang ruang belajar |

## Memasang di PICO

1. Headset: **Settings → General → About**, ketuk versi perangkat lunak beberapa kali → **Developer → USB debugging** aktif; nyalakan pelacakan tangan di pengaturan headset. Perlu PICO OS 5.13 atau lebih baru.
2. Sambungkan dengan kabel USB-C dan izinkan USB debugging di headset.
3. **File → Build Profiles → Android → Run Device: PICO Anda → Build And Run**, simpan sebagai `Builds/Isyarat_PICO.apk` (atau **Isyarat → 3 · Build APK untuk PICO**, lalu `adb install -r Builds/Isyarat_PICO.apk`).
4. Letakkan kontroler, lalu angkat tangan isyarat saat Dr. Lintang memintanya.

**PICO 4 Ultra** (model A9210) memakai passthrough berwarna. **PICO 4** memakai ruang belajar virtual, karena tidak punya passthrough berwarna dengan kedalaman (README kontrak bagian 5). Centang *Passthrough → Passthrough On Pico4* untuk tetap mencoba passthrough di PICO 4.

## Pelajaran (SIBI)

Kalibrasi tangan → untuk setiap isyarat: contoh (Dr. Lintang + tangan bayangan di samping tangan Anda) → 3-2-1 → rekam 3–4 detik → periksa → satu koreksi ("Hampir! Tekuk jempol ke telapak.") → ulangi sampai benar → ulangan dari ingatan (kata → isyarat) → ringkasan.

| # | Isyarat | Bentuk tangan | Telapak | Lokasi | Gerakan |
| --- | --- | --- | --- | --- | --- |
| 1 | HALO | B (jempol menempel telapak) | ke depan / ke samping | samping dahi | keluar dan menjauh |
| 2 | TERIMA KASIH | B terbuka | ke arah Anda / ke atas | dagu | maju dan sedikit turun |
| 3 | MAAF | kepalan A atau S | ke arah Anda | dada | memutar |
| 4 | YA | S | ke depan / ke bawah | depan badan | mengangguk (pergelangan) |
| 5–10 | huruf A, B, I, L, V, Y | A, B, I, L, V, Y | ke depan | depan bahu | diam |

**Status: belum diperiksa.** SIBI diadopsi dari SIBI dan abjad jarinya satu tangan, jadi huruf A, B, I, L, V, Y cukup pasti. Kosakata (HALO, TERIMA KASIH, MAAF, YA) harus dicocokkan dengan **Kamus SIBI Kemendikbud** (pmpk.kemdikbud.go.id/sibi) oleh peninjau yang fasih SIBI (misalnya guru SLB-B) sebelum diuji dengan pelajar. Definisinya ada di `Assets/Isyarat/Scripts/Core/SignLibrary.cs`.

## Sensitivitas

Pemeriksa sengaja dibuat longgar untuk pemula. Semua ambang ada di objek **Lesson → Sensitivity** di Inspector:

- **Jempol menempel telapak** (`Thumb On Palm Distance`): ujung jempol yang dekat bidang telapak dan berada di atas telapak dianggap "menempel telapak". Ini memperbaiki kasus HALO, di mana jempol yang ditekan ke tengah telapak dulu terbaca "jempol keluar".
- Jari lurus/menekuk lebih longgar (`Extended Below` 0,40, `Curled Above` 0,50).
- Arah telapak boleh menyimpang sampai 60° (`Orientation Tolerance Degrees`).
- Zona lokasi lebih besar (`Location Radius Scale` untuk melonggarkan lagi), gerakan cukup 4,5 cm, tahan bentuk cukup 0,2 detik.

Untuk menyetel di headset: centang **Developer Mode** di objek *Lesson*. Baris bawah papan tulis lalu menampilkan apa yang dibaca pemeriksa dari tangan Anda secara langsung, misalnya `jempol menempel telapak · telunjuk lurus · … · bentuk COCOK`.

## Dr. Lintang

- Semua keterangan berbahasa Indonesia, paling banyak sekitar delapan kata.
- Model bahasa opsional (mati secara bawaan): pilih **Dr. Lintang**, centang *Use Language Model*, isi *Endpoint* (URL lengkap `…/chat/completions` yang kompatibel OpenAI) dan *Model*. Kunci API **tidak pernah** disimpan di proyek: variabel lingkungan `ISYARAT_LLM_KEY` (editor) atau berkas `lintang_api_key.txt` di folder data aplikasi di headset.
- Batas tunggu 4 detik, lalu kalimat cadangan, lalu petunjuk bawaan.
- Hanya ringkasan teks yang keluar dari headset. Sendi tangan, posisi kepala, dan gambar kamera tidak pernah keluar.
- Kalimat tetap dari kartu karakter (sakit/pusing, "kamu manusia?", "kerjakan untukku", bahasa isyarat lain, menggantikan guru Tuli) dijawab di headset, dengan kata kunci bahasa Indonesia dan Inggris.
- **Isyarat → Dr. Lintang Break-It console**: mengetik ke Dr. Lintang saat Play mode, dengan tombol enam uji Minggu 7.

## Data untuk Minggu 12 dan 14

Setiap percobaan ditulis ke `logs/session_<tanggal>.csv` di folder data aplikasi. Di PICO: `adb pull /sdcard/Android/data/id.ac.its.xr.group2.isyarat/files/logs`. Kolomnya mencakup tanda percobaan pertama, bagian yang perlu diperbaiki, rasio bingkai terlacak, dan sumber input (pelacakan tangan atau simulator). Tidak ada yang diunggah.

## Model tangan

Tangan pelajar, tangan bayangan, dan tangan Dr. Lintang memakai **Free Pack - VR Hands** (PolyOne, Unity Asset Store) lewat `RiggedHandView`. Catat paket ini di log provenans aset (README kontrak bagian 11) dengan lisensi Standard Unity Asset Store EULA.

## Catatan tentang paket PICO yang tertanam

`Packages/com.unity.xr.openxr.picoxr` adalah salinan PICO Unity OpenXR SDK 1.4.1 dengan tiga perbaikan kecil kami:

- dua contoh Enterprise memakai `CompositionLayerManager.TryGetLayerId` (Unity 6.6 menghapus `GetInstanceID()`);
- `PlatformPreprocessor.cs` dan `Core.cs` tidak lagi gagal saat App ID kosong (App ID hanya untuk layanan PICO Store, tidak dipakai di sini).

## Letak berkas

```
Assets/Isyarat/
  Scripts/Core/      definisi isyarat SIBI, pemeriksa isyarat, pose tangan prosedural (tanpa ketergantungan adegan)
  Scripts/Runtime/   pelacakan tangan + simulator, alur pelajaran, Dr. Lintang, papan tulis, tombol, passthrough PICO
  Editor/            pengaturan proyek PICO + pembangun adegan, konsol Break-It
  Models/            model GA3
Assets/StreamingAssets/References/   isyarat referensi rekaman yang ikut dalam aplikasi
```

Pemeriksa isyarat diuji di luar Unity: setiap isyarat pelajaran, diperagakan simulator dengan benar dan dengan masing-masing dari empat kesalahan, untuk kedua tangan, di posisi kepala acak dan 45/72 Hz dengan getaran pelacakan, dinilai dengan benar (307 dari 307 kasus, termasuk HALO dengan jempol ditekan ke empat titik berbeda di tengah telapak). Itu menunjukkan logikanya konsisten, tetapi **belum** membuktikan pelacakan tangan PICO cukup akurat. Itu uji Minggu 12 (kontrak bagian 9).
