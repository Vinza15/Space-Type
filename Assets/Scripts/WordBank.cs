using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum WordDifficulty
{
    Short,
    Medium,
    Long
}

[CreateAssetMenu(fileName = "WordBank", menuName = "TypingTD/WordBank")]
public class WordBank : ScriptableObject
{
    [Header("Daftar Kata (Huruf Kecil)")]
    [Tooltip("Kata pendek 3-5 huruf")]
    [SerializeField] private List<string> shortWords = new List<string>();

    [Tooltip("Kata sedang 6-8 huruf")]
    [SerializeField] private List<string> mediumWords = new List<string>();

    [Tooltip("Kata panjang 9+ huruf")]
    [SerializeField] private List<string> longWords = new List<string>();

    [Tooltip("Kata khusus untuk Planetoid / Boss (1 kata per tahap)")]
    [FormerlySerializedAs("sideritWords")]
    [SerializeField] private List<string> planetoidWords = new List<string>();

    private void Reset()
    {
        PopulateDefaultWords();
    }

    private void OnEnable()
    {
        // Isi otomatis jika aset baru belum memiliki kata agar langsung siap pakai saat dites
        if (shortWords.Count == 0 || mediumWords.Count == 0 || longWords.Count == 0 || planetoidWords.Count == 0)
        {
            PopulateDefaultWords();
        }

        SanitizeList(shortWords);
        SanitizeList(mediumWords);
        SanitizeList(longWords);
        SanitizeList(planetoidWords);
    }

    public string GetRandomWord(WordDifficulty difficulty, HashSet<char> usedFirstChars = null, HashSet<string> excludedWords = null)
    {
        List<string> sourceList = GetListByDifficulty(difficulty);
        return PickWordAvoidingFirstChar(sourceList, usedFirstChars, excludedWords);
    }

    public string GetRandomPlanetoidWord(HashSet<char> usedFirstChars = null, HashSet<string> excludedWords = null)
    {
        return PickWordAvoidingFirstChar(planetoidWords, usedFirstChars, excludedWords);
    }

    private List<string> GetListByDifficulty(WordDifficulty difficulty)
    {
        switch (difficulty)
        {
            case WordDifficulty.Short: return shortWords;
            case WordDifficulty.Medium: return mediumWords;
            case WordDifficulty.Long: return longWords;
            default: return shortWords;
        }
    }

    private string PickWordAvoidingFirstChar(List<string> list, HashSet<char> usedFirstChars, HashSet<string> excludedWords)
    {
        if (TryFindUniqueFirstCharWord(list, usedFirstChars, excludedWords, out string found))
        {
            return found;
        }

        // Jika seluruh huruf awal di daftar utama sedang terpakai, cari dari daftar lain agar tetap unik
        if (list != shortWords && TryFindUniqueFirstCharWord(shortWords, usedFirstChars, excludedWords, out found))
        {
            return found;
        }

        if (list != mediumWords && TryFindUniqueFirstCharWord(mediumWords, usedFirstChars, excludedWords, out found))
        {
            return found;
        }

        if (list != longWords && TryFindUniqueFirstCharWord(longWords, usedFirstChars, excludedWords, out found))
        {
            return found;
        }

        // Fallback tanpa cek huruf awal, tapi tetap hindari kata yang sudah pernah dipakai di rantai musuh ini
        if (TryFindUniqueFirstCharWord(list, null, excludedWords, out found))
        {
            return found;
        }

        if (list == null || list.Count == 0)
        {
            return "kata";
        }

        return list[UnityEngine.Random.Range(0, list.Count)];
    }

    private bool TryFindUniqueFirstCharWord(List<string> list, HashSet<char> usedFirstChars, HashSet<string> excludedWords, out string result)
    {
        result = null;
        if (list == null || list.Count == 0)
        {
            return false;
        }

        // Mulai dari indeks acak lalu scan linear agar tidak mengalokasikan List baru
        int startIndex = UnityEngine.Random.Range(0, list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            string candidate = list[(startIndex + i) % list.Count];
            if (string.IsNullOrEmpty(candidate))
            {
                continue;
            }

            if (excludedWords != null && excludedWords.Contains(candidate))
            {
                continue;
            }

            if (usedFirstChars == null || !usedFirstChars.Contains(candidate[0]))
            {
                result = candidate;
                return true;
            }
        }

        return false;
    }

    private void SanitizeList(List<string> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (string.IsNullOrWhiteSpace(list[i]))
            {
                list.RemoveAt(i);
                continue;
            }

            list[i] = list[i].Trim().ToLowerInvariant();
        }
    }

    [ContextMenu("Isi Daftar Kata Default (Indonesia)")]
    private void PopulateDefaultWords()
    {
        if (shortWords.Count == 0)
        {
            shortWords = new List<string>
            {
                // 3 huruf
                "air", "api", "aku", "bus", "dua", "ibu", "jam", "kue", "tas", "ubi",
                // 4 huruf
                "atap", "ayam", "baju", "buku", "bola", "bumi", "cuci", "daun", "desa", "foto",
                "gigi", "gula", "guru", "hari", "ikan", "jari", "kaca", "kaki", "kopi", "kuda",
                "lagu", "laut", "meja", "mata", "nasi", "obat", "pagi", "roti", "sapi", "susu",
                "tahu", "tamu", "toko", "topi", "uang", "ular", "vila", "yoga", "zona",
                // 5 huruf
                "angin", "bapak", "batik", "bunga", "cepat", "dapur", "gelas", "hujan", "jalan",
                "jeruk", "kamar", "kapal", "kelas", "kerja", "kotak", "kursi", "lampu", "malam",
                "mandi", "marah", "minum", "mobil", "musik", "orang", "pagar", "pasar", "pintu",
                "pohon", "pulau", "putih", "rumah", "sabun", "sakit", "sawah", "tidur", "waktu",
                "warna", "zebra"
            };
        }

        if (mediumWords.Count == 0)
        {
            mediumWords = new List<string>
            {
                // 6 huruf
                "bangun", "banyak", "bantal", "berani", "berita", "bicara", "bilang", "cantik",
                "datang", "dingin", "dokter", "dompet", "gratis", "hangat", "jangan", "jumlah",
                "kantor", "karena", "kelapa", "kemeja", "kenapa", "kepala", "kereta", "keluar",
                "kulkas", "lambat", "lemari", "mangga", "mentah", "mereka", "minggu", "nyaman",
                "pensil", "piring", "pulang", "rumput", "sayang", "sekali", "selalu", "sendok",
                "sepatu", "setuju", "sungai", "tangan", "tenang", "terima", "tetapi", "tinggi",
                "tolong", "tukang", "wanita", "warung",
                // 7-8 huruf
                "bahagia", "belajar", "belanja", "bekerja", "bermain", "bersama", "gembira",
                "kembali", "kemarin", "kerupuk", "ketupat", "liburan", "makanan", "membaca",
                "menulis", "minuman", "pakaian", "pekerja", "pelajar", "pesawat", "rencana",
                "sarapan", "sekolah", "bangunan", "berjalan", "keluarga", "pasangan", "sekarang",
                "tetangga"
            };
        }

        if (longWords.Count == 0)
        {
            longWords = new List<string>
            {
                "apartemen", "aktivitas", "berangkat", "berbicara", "bernyanyi", "bersepeda",
                "dengarkan", "elektronik", "fasilitas", "fotografi", "gelombang", "informasi",
                "istirahat", "kendaraan", "kesehatan", "kemampuan", "kesempatan", "kebersihan",
                "lingkungan", "mahasiswa", "mendengar", "menggambar", "memberikan", "pekerjaan",
                "pelajaran", "perhatian", "pertanyaan", "perjalanan", "pendidikan", "sepanjang",
                "selamanya", "sebenarnya", "sederhana", "sendirian", "teknologi", "tersenyum",
                "terlambat", "universitas", "wawancara", "wirausaha"
            };
        }

        if (planetoidWords.Count == 0)
        {
            planetoidWords = new List<string>
            {
                "aktivitas", "bersahabat", "dokumentasi", "elektronik", "fasilitas", "gelombang",
                "informasi", "jangkauan", "kebahagiaan", "kemerdekaan", "lingkungan", "masyarakat",
                "nusantara", "pemandangan", "rekomendasi", "sebenarnya", "teknologi", "universitas",
                "vaksinasi", "wawancara"
            };
        }
    }
};
