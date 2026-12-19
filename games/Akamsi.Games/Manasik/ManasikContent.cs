using Akamsi.Core;
using Akamsi.Gameplay;

namespace Akamsi.Games.Manasik;

/// <summary>A doa or dhikr: Latin transliteration (raylib fonts have no Arabic shaping) plus its meaning.</summary>
public sealed record Doa(string Transliteration, Line Meaning);

public sealed record QuizQuestion(Line Question, Line[] Options, int Correct, Line Explanation);

/// <summary>
/// Manasik content. It follows the common guidance taught in Indonesian manasik classes (Kemenag / KBIHU). The
/// game is an educational simulation: players should still follow their official guides and their own madzhab.
/// </summary>
public static class ManasikContent
{
    public static readonly Line Disclaimer = new(
        "Simulasi edukasi manasik. Ikuti bimbingan resmi Kemenag, KBIHU dan pembimbing ibadah Anda.",
        "An educational manasik simulation. Follow the official guidance of your ministry, group and religious guide.");

    public static readonly Doa NiatUmrah = new("Labbaika Allahumma 'umratan.", new("Aku penuhi panggilan-Mu ya Allah untuk berumrah.", "Here I am, O Allah, for umrah."));
    public static readonly Doa NiatHaji = new("Labbaika Allahumma hajjan.", new("Aku penuhi panggilan-Mu ya Allah untuk berhaji.", "Here I am, O Allah, for hajj."));
    public static readonly Doa Talbiyah = new(
        "Labbaik Allahumma labbaik, labbaika la syarika laka labbaik, innal hamda wan ni'mata laka wal mulk, la syarika lak.",
        new("Aku penuhi panggilan-Mu ya Allah. Tiada sekutu bagi-Mu. Segala puji, nikmat dan kerajaan milik-Mu. Tiada sekutu bagi-Mu.",
            "Here I am, O Allah, here I am. You have no partner. All praise, blessing and dominion are Yours. You have no partner."));
    public static readonly Doa Istilam = new("Bismillahi wallahu akbar.", new("Dengan nama Allah, Allah Maha Besar.", "In the name of Allah, Allah is the Greatest."));
    public static readonly Doa RabbanaAtina = new(
        "Rabbana atina fid dunya hasanah wa fil akhirati hasanah wa qina 'adzaban nar.",
        new("Ya Tuhan kami, berilah kami kebaikan di dunia dan di akhirat, dan lindungilah kami dari siksa neraka.",
            "Our Lord, grant us good in this world and the next, and protect us from the punishment of the Fire."));
    public static readonly Doa SafaAyat = new(
        "Innash shafa wal marwata min sya'airillah. Abda'u bima bada'allahu bihi.",
        new("Sesungguhnya Shafa dan Marwah termasuk syiar Allah. Aku memulai dengan apa yang Allah mulai.",
            "Indeed Safa and Marwah are among the symbols of Allah. I begin with what Allah began with."));
    public static readonly Doa Arafah = new(
        "La ilaha illallahu wahdahu la syarika lah, lahul mulku wa lahul hamdu wa huwa 'ala kulli syai'in qadir.",
        new("Tiada Tuhan selain Allah, Yang Esa, tiada sekutu bagi-Nya. Milik-Nya kerajaan dan pujian, dan Dia Maha Kuasa atas segala sesuatu.",
            "There is no god but Allah alone, without partner. His is the dominion and the praise, and He has power over all things."));
    public static readonly Doa Lontar = new("Bismillahi Allahu akbar.", new("Dengan nama Allah, Allah Maha Besar.", "In the name of Allah, Allah is the Greatest."));
    public static readonly Doa Zamzam = new(
        "Allahumma inni as'aluka 'ilman nafi'an wa rizqan wasi'an wa syifa'an min kulli da'.",
        new("Ya Allah, aku memohon ilmu yang bermanfaat, rezeki yang luas, dan kesembuhan dari segala penyakit.",
            "O Allah, I ask You for beneficial knowledge, abundant provision and healing from every illness."));

    /// <summary>Short, practical tips shown on the HUD, keyed by situation.</summary>
    public static class Tips
    {
        public static readonly Line Ihram = new(
            "Ihram pria: dua kain putih tanpa jahitan, kepala terbuka. Wanita: pakaian menutup aurat, wajah dan telapak tangan terbuka.",
            "Men's ihram: two seamless white cloths, head uncovered. Women: modest clothing, face and hands uncovered.");
        public static readonly Line Larangan = new(
            "Selama ihram: jangan memakai wewangian, memotong kuku/rambut, berburu, atau bertengkar.",
            "In ihram: no perfume, no cutting nails or hair, no hunting, no quarrelling.");
        public static readonly Line Tawaf = new(
            "Mulai sejajar Hajar Aswad (lampu hijau di dinding). Ka'bah di sebelah kiri, putar berlawanan arah jarum jam 7 kali.",
            "Start in line with the Black Stone (green light on the wall). Keep the Kaaba on your left, circle anticlockwise 7 times.");
        public static readonly Line Raml = new(
            "Pria disunnahkan berjalan cepat (raml) pada 3 putaran pertama dan idhtiba (bahu kanan terbuka). Jangan memaksa saat padat.",
            "Men are encouraged to walk briskly (raml) for the first 3 rounds with the right shoulder bare (idhtiba). Don't force it in crowds.");
        public static readonly Line Istilam = new(
            "Tidak perlu mencium Hajar Aswad saat padat: cukup lambaikan tangan kanan ke arahnya (istilam).",
            "No need to kiss the Black Stone in crowds: just raise your right hand toward it (istilam).");
        public static readonly Line Sai = new(
            "Sa'i 7 kali: Shafa ke Marwah dihitung 1, kembali ke Shafa dihitung 2. Selesai di Marwah.",
            "Sa'i is 7 trips: Safa to Marwah counts 1, back to Safa counts 2. It ends at Marwah.");
        public static readonly Line MilAkhdar = new(
            "Di antara lampu hijau, pria disunnahkan berlari kecil. Wanita berjalan biasa.",
            "Between the green lights, men are encouraged to jog lightly. Women walk normally.");
        public static readonly Line Heat = new(
            "Panas ekstrem! Minum sebelum haus, pakai payung, berteduh, dan jangan memaksakan diri.",
            "Extreme heat! Drink before you're thirsty, use an umbrella, find shade, and don't overexert yourself.");
        public static readonly Line Wukuf = new(
            "Wukuf adalah rukun haji terpenting: hadir di Arafah dari tergelincir matahari hingga maghrib. Perbanyak doa dan dzikir.",
            "Wukuf is the most essential pillar of hajj: be present in Arafah from noon until sunset. Make plenty of doa and dhikr.");
        public static readonly Line JabalRahmah = new(
            "Mendaki Jabal Rahmah bukan bagian dari wukuf. Doa bisa di mana saja di Arafah, termasuk di tenda.",
            "Climbing Jabal Rahmah is not part of wukuf. Doa can be made anywhere in Arafah, including in your tent.");
        public static readonly Line Muzdalifah = new(
            "Mabit di Muzdalifah: shalat Maghrib dan Isya dijamak, istirahat, dan kumpulkan kerikil sebesar biji kacang.",
            "At Muzdalifah: combine Maghrib and Isha, rest, and gather pebbles about the size of a chickpea.");
        public static readonly Line Jumrah = new(
            "Lempar satu per satu, 7 kali, sambil bertakbir. Kerikil harus masuk ke kolam jamrah. Jangan melempar sandal!",
            "Throw one at a time, 7 times, saying takbir. The pebble must land in the basin. Never throw sandals!");
        public static readonly Line Tasyrik = new(
            "Hari tasyrik: lontar Ula, lalu Wustha, lalu Aqabah, masing-masing 7 kali. Berdoa setelah Ula dan Wustha.",
            "Days of tashriq: stone Ula, then Wustha, then Aqabah, 7 each. Make doa after Ula and Wustha.");
        public static readonly Line Lost = new(
            "Terpisah dari rombongan? Tetap tenang, tunjukkan gelang/kartu identitas, dan datangi petugas PPIH atau pos informasi.",
            "Separated from your group? Stay calm, show your ID bracelet or card, and go to a PPIH officer or information point.");
        public static readonly Line Adzan = new(
            "Adzan berkumandang. Jamaah berhenti dan bersiap shalat berjamaah. Berdirilah diam sejenak untuk ikut shalat.",
            "The adhan is called. Pilgrims stop and get ready to pray together. Stand still for a moment to join the prayer.");
    }

    public static readonly QuizQuestion[] Quiz =
    [
        new(new("Apa niat yang diucapkan untuk umrah?", "What is the intention spoken for umrah?"),
            [new("Labbaika Allahumma 'umratan", "Labbaika Allahumma 'umratan"), new("Labbaika Allahumma hajjan", "Labbaika Allahumma hajjan"), new("Bismillahi Allahu akbar", "Bismillahi Allahu akbar")], 0,
            new("Benar: niat umrah adalah \"Labbaika Allahumma 'umratan\".", "Right: the umrah intention is \"Labbaika Allahumma 'umratan\".")),
        new(new("Tawaf dimulai dari mana?", "Where does tawaf start?"),
            [new("Rukun Yamani", "The Yemeni corner"), new("Sejajar Hajar Aswad", "In line with the Black Stone"), new("Pintu Ka'bah", "The Kaaba door")], 1,
            new("Tawaf dimulai dan diakhiri sejajar Hajar Aswad, ditandai lampu hijau di dinding.", "Tawaf starts and ends in line with the Black Stone, marked by a green light on the wall.")),
        new(new("Sa'i berakhir di bukit mana?", "Which hill does sa'i end at?"),
            [new("Shafa", "Safa"), new("Marwah", "Marwah"), new("Arafah", "Arafah")], 1,
            new("Sa'i dimulai di Shafa dan putaran ketujuh berakhir di Marwah.", "Sa'i starts at Safa and the seventh trip ends at Marwah.")),
        new(new("Apa rukun haji yang paling utama?", "What is the most essential pillar of hajj?"),
            [new("Wukuf di Arafah", "Standing at Arafah (wukuf)"), new("Mendaki Jabal Rahmah", "Climbing Jabal Rahmah"), new("Belanja oleh-oleh", "Souvenir shopping")], 0,
            new("\"Al-hajju 'Arafah\": haji adalah (hadir di) Arafah.", "\"Al-hajju 'Arafah\": hajj is (being at) Arafah.")),
        new(new("Berapa kerikil untuk Jumrah Aqabah pada 10 Dzulhijjah?", "How many pebbles for Jumrah Aqabah on 10 Dhul Hijjah?"),
            [new("3", "3"), new("7", "7"), new("21", "21")], 1,
            new("Tujuh kerikil, dilempar satu per satu sambil bertakbir.", "Seven pebbles, thrown one at a time with takbir.")),
        new(new("Apa yang sebaiknya dilakukan saat terpisah dari rombongan?", "What should you do if separated from your group?"),
            [new("Panik dan berlari mencari", "Panic and run around"), new("Tenang, datangi petugas PPIH", "Stay calm, go to a PPIH officer"), new("Ikut rombongan negara lain", "Follow another country's group")], 1,
            new("Tetap tenang dan minta bantuan petugas. Selalu pakai gelang/kartu identitas.", "Stay calm and ask an officer for help. Always wear your ID bracelet or card.")),
    ];
}
