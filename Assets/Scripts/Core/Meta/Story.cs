using System.Collections.Generic;

namespace SuruSavasi.Core.Meta
{
    public struct Line { public string who, text; public Line(string w, string t) { who = w; text = t; } }

    /// <summary>Konuşmacılar: ayaz, kaya, mira (kahramanlar), nuri (köy muhtarı), boss (o bölümün patronu), lord (Boşluk Lordu).</summary>
    public class Scene { public string id, title; public List<Line> lines = new List<Line>(); }

    /// <summary>Hikâye: 10 bölüm (her biri 10 seviye, sonunda patron). Her bölümün açılışında, patrondan önce ve patron
    /// yenilince bir sahne oynar. Görülen sahneler kayıtta tutulur, tekrar gösterilmez (Bölümler ekranından yeniden izlenebilir).</summary>
    public static class Story
    {
        public static readonly string[] ChapterNames =
        {
            Dil.T("Son Sığınak"), Dil.T("Çamurlu Yollar"), Dil.T("Ölülerin Toprağı"), Dil.T("Kum ve Taş"), Dil.T("Dağların Sırrı"),
            Dil.T("Beyaz Sessizlik"), Dil.T("Ateşin Kalbi"), Dil.T("Çürüyen Şehir"), Dil.T("Gölgelerin Vadisi"), Dil.T("Boşluğun Kapısı"),
        };

        static readonly Dictionary<string, Scene> scenes = Build();

        public static string SpeakerName(string who, int level)
        {
            switch (who)
            {
                case "ayaz": return Dil.T("Ayaz");
                case "kaya": return Dil.T("Kaya");
                case "mira": return Dil.T("Mira");
                case "nuri": return Dil.T("Muhtar Nuri");
                case "lord": return Dil.T("Boşluk Lordu");
                case "boss": return Battle.BattleData.BossNames[System.Math.Max(0, System.Math.Min(9, (level - 1) / 10))];
                default: return who;
            }
        }

        public static int Chapter(int level) => System.Math.Max(0, System.Math.Min(9, (level - 1) / 10));

        /// <summary>Seviyeye başlamadan önce oynanacak sahne (bölüm açılışı veya patron öncesi). Görülmüşse null.</summary>
        public static Scene Before(SaveData d, int level)
        {
            int ch = Chapter(level);
            if (level % 10 == 1) { var s = Get($"intro{ch}"); if (s != null && !Seen(d, s.id)) return s; }
            if (level % 10 == 0) { var s = Get($"boss{ch}"); if (s != null && !Seen(d, s.id)) return s; }
            return null;
        }

        /// <summary>Seviye kazanıldıktan sonra oynanacak sahne (patron yenildi / final). Görülmüşse null.</summary>
        public static Scene After(SaveData d, int level)
        {
            if (level % 10 != 0) return null;
            var s = Get($"win{Chapter(level)}");
            return s != null && !Seen(d, s.id) ? s : null;
        }

        public static Scene Get(string id) => scenes.TryGetValue(id, out var s) ? s : null;
        public static bool Seen(SaveData d, string id) => d.seenScenes != null && d.seenScenes.Contains(id);
        public static void MarkSeen(SaveData d, string id) { if (d.seenScenes == null) d.seenScenes = new List<string>(); if (!d.seenScenes.Contains(id)) d.seenScenes.Add(id); }

        static Dictionary<string, Scene> Build()
        {
            var D = new Dictionary<string, Scene>();
            void S(string id, string title, params string[] lines)
            {
                var sc = new Scene { id = id, title = title };
                foreach (var l in lines) { int i = l.IndexOf('|'); sc.lines.Add(new Line(l.Substring(0, i), l.Substring(i + 1))); }
                D[id] = sc;
            }

            // 1. Bölüm — Son Sığınak (Çayır, Orman) — Şapkalı Zombi
            S("intro0", Dil.T("1. Bölüm: Son Sığınak"),
                Dil.T("nuri|Uyan evlat! Kuzeyden bir sürü geliyor. Binlercesi... Köyümüz bu ovada kalan son sığınak."),
                Dil.T("ayaz|Sesleri duyuyorum, muhtar. Boşluğun soğuğu onlarla birlikte geliyor."),
                Dil.T("nuri|Askerlerimiz az ama yürekleri büyük. Yolda fıçıları topla, her fıçı yeni bir savaşçı demek."),
                Dil.T("ayaz|O zaman yola çıkalım. Bu köy düşmeyecek."));
            S("boss0", Dil.T("Ormanın Kenarında"),
                Dil.T("boss|Hıııh... Yeni etler! Şapkam da benim kadar aç!"),
                Dil.T("ayaz|Şu şapkayı da seni de buraya gömeceğiz."));
            S("win0", Dil.T("İlk Zafer"),
                Dil.T("nuri|Başardın! Köyde herkes senin adını konuşuyor."),
                Dil.T("ayaz|Bu sadece öncüydü. Sürüyü biri yönetiyor... Bunu hissediyorum."),
                Dil.T("nuri|Güneydeki yolda zırhlı bir komutanın askerleriyle sıkıştığı söyleniyor. Ona yardım edersen bize katılabilir."));

            // 2. Bölüm — Çamurlu Yollar (Köy Yolu, Bataklık) — Zırhlı Dev
            S("intro1", Dil.T("2. Bölüm: Çamurlu Yollar"),
                Dil.T("kaya|Sen de kimsin? Ah... Muhtar Nuri'nin büyücüsü! Tam zamanında geldin."),
                Dil.T("ayaz|Ayaz. Adamlarınla birlikte köye gel, Kaya. Orada surlarımız var."),
                Dil.T("kaya|Bataklığı geçmeden olmaz. Orada bir dev var; yarısı zırh, yarısı çürük et."),
                Dil.T("ayaz|Önce o zaman."));
            S("boss1", Dil.T("Bataklığın Devi"),
                Dil.T("boss|KIRAR... EZERİM... ZIRHIM DELİNMEZ!"),
                Dil.T("kaya|Her zırhın bir dikiş yeri vardır. Askerler, dağılın ve ateş!"));
            S("win1", Dil.T("Kaya Katıldı"),
                Dil.T("kaya|Bu devin zırhında bir işaret var: mor bir göz. Hepsinde aynı damga."),
                Dil.T("ayaz|Boşluğun işareti. Biri ölüleri ordu gibi kullanıyor."),
                Dil.T("kaya|O zaman ordumuz onlarınkinden daha büyük olmalı. Kışlayı büyütün, asker eğitelim!"));

            // 3. Bölüm — Ölülerin Toprağı (Mezarlık, Çöl Kenarı) — Zehir Kraliçesi
            S("intro2", Dil.T("3. Bölüm: Ölülerin Toprağı"),
                Dil.T("mira|Kıpırdama. Okum başının yanındaki zombiye nişanlı... Tamam, artık kıpırdayabilirsin."),
                Dil.T("kaya|Ha! Keskin gözlü Mira. Mezarlığın bekçisi olarak tanınırsın."),
                Dil.T("mira|Bekçilik bitti. Mezarlar boşaldı. Hepsi doğuya, çöle doğru yürüyor."),
                Dil.T("ayaz|Bizimle gel. Birlikte daha güçlüyüz."));
            S("boss2", Dil.T("Zehirli Taht"),
                Dil.T("boss|Tatlı kokulu dirilerim... Zehrimin bir damlası, hepinizi benim yapar."),
                Dil.T("mira|Uzaktan vururum. Damlan bana ulaşamaz."));
            S("win2", Dil.T("Mira Katıldı"),
                Dil.T("mira|Kraliçe ölürken bir isim fısıldadı: \"Lord\". Boşluk Lordu."),
                Dil.T("ayaz|Demek o. Eski kitaplarda adı geçer. Ölüleri boşluktan çağıran bir büyücü."),
                Dil.T("nuri|Köy büyüdükçe daha çok saldırı gelecek. Surları güçlendirin, Karargâh'ı büyütün!"));

            // 4. Bölüm — Kum ve Taş (Çöl, Harabeler) — Buz Golemi
            S("intro3", Dil.T("4. Bölüm: Kum ve Taş"),
                Dil.T("kaya|Bu sıcakta zombiler bile terler herhalde."),
                Dil.T("mira|Harabelerde eski bir kale var. Lord'un ilk kalesi olduğu söylenir."),
                Dil.T("ayaz|Çölün ortasında soğuk bir esinti var... Bu doğal değil."));
            S("boss3", Dil.T("Kumların Altındaki Buz"),
                Dil.T("boss|...BUZ... SONSUZ... UYKU..."),
                Dil.T("ayaz|Çölde bir buz golemi. Lord onu buraya saklamış. Ateş edin, eriyene kadar!"));
            S("win3", Dil.T("Kalenin Sırrı"),
                Dil.T("mira|Golemin içinde bir harita vardı. Dağ geçidini gösteriyor."),
                Dil.T("kaya|Lord'un orduları oradan geçiyor. Geçidi tutarsak sürünün yarısını keseriz."));

            // 5. Bölüm — Dağların Sırrı (Kayalık, Dağ Geçidi) — Mezar Bekçisi
            S("intro4", Dil.T("5. Bölüm: Dağların Sırrı"),
                Dil.T("kaya|Geçit dar. Burada sayı değil, cesaret kazanır."),
                Dil.T("ayaz|Kayaların arasından fısıltılar geliyor. Bekçi bizi bekliyor."));
            S("boss4", Dil.T("Geçidin Bekçisi"),
                Dil.T("boss|Bu geçidi yüz yıldır kimse geçmedi. Siz de geçemeyeceksiniz."),
                Dil.T("kaya|Yüz yıl yeter. Emekliliğin geldi!"));
            S("win4", Dil.T("Geçit Bizim"),
                Dil.T("nuri|Geçidin tutulduğu haberi geldi! Köye kaçan aileler akın akın geliyor."),
                Dil.T("ayaz|Yarı yoldayız. Ama Lord'un gücü giderek artıyor; kuzeyde kar fırtınaları başladı."));

            // 6. Bölüm — Beyaz Sessizlik (Kar Ovası, Buzul) — Alev Canavarı
            S("intro5", Dil.T("6. Bölüm: Beyaz Sessizlik"),
                Dil.T("mira|Karda izleri saklamak imkânsız. Zombiler de biz de görünürüz."),
                Dil.T("kaya|Buz ovasında bir ateş görüyorum... Kar onu söndüremiyor."),
                Dil.T("ayaz|Lord'un alev canavarı. Kuzeyi eritip yolu açmaya çalışıyor."));
            S("boss5", Dil.T("Buzdaki Alev"),
                Dil.T("boss|YANSIN! HEPSİ YANSIN! KAR, BUZ, SİZ!"),
                Dil.T("ayaz|Benim büyüm boşluğun soğuğundan gelir. Alevin bile donar."));
            S("win5", Dil.T("Sessizlik Döndü"),
                Dil.T("kaya|Buzul yeniden dondu. Kuzey yolu kapandı."),
                Dil.T("mira|Ama güneyde, yanardağın eteğinde bir ordu toplanıyor. Kara zırhlı bir şövalye komuta ediyor."));

            // 7. Bölüm — Ateşin Kalbi (Yanardağ Eteği, Lav Nehri) — Karanlık Şövalye
            S("intro6", Dil.T("7. Bölüm: Ateşin Kalbi"),
                Dil.T("kaya|O şövalyeyi tanıyorum. Bir zamanlar krallığın en iyi kılıcıydı."),
                Dil.T("ayaz|Lord onu da almış. Belki içinde hâlâ bir parça insan kalmıştır."),
                Dil.T("kaya|Kalmışsa, onu ben kurtaracağım."));
            S("boss6", Dil.T("Lav Köprüsü"),
                Dil.T("boss|Kaya... Eski dostum. Diz çök ve Lord'a katıl."),
                Dil.T("kaya|Ben dizimi yalnızca düşenleri kaldırmak için çökerim. Hazırlan!"));
            S("win6", Dil.T("Eski Bir Dost"),
                Dil.T("kaya|Son nefesinde gülümsedi. Teşekkür etti... Lanetten kurtuldu."),
                Dil.T("mira|Zırhının içinde bir anahtar vardı. Üzerinde terk edilmiş şehrin arması var."));

            // 8. Bölüm — Çürüyen Şehir (Terk Şehir, Fabrika) — Çürük Dev
            S("intro7", Dil.T("8. Bölüm: Çürüyen Şehir"),
                Dil.T("mira|Şehir boş. Ama fabrikadan duman çıkıyor."),
                Dil.T("ayaz|Zombileri orada üretiyorlar. Bütün bu sürünün kaynağı burası olabilir."),
                Dil.T("kaya|O zaman fabrikayı yerle bir edelim."));
            S("boss7", Dil.T("Fabrikanın Kalbi"),
                Dil.T("boss|BEN... ÜRETİLDİM... SİZ... HAMMADDE..."),
                Dil.T("mira|Ne kadar büyükse, o kadar kolay hedef."));
            S("win7", Dil.T("Kaynak Kurudu"),
                Dil.T("nuri|Fabrika yıkıldı! Saldırılar yarıya indi, köyde ilk kez bayram yapıldı."),
                Dil.T("ayaz|Lord bunu affetmeyecek. Gölge avcısını üzerimize salacak."));

            // 9. Bölüm — Gölgelerin Vadisi (Zehirli Çorak, Ölüm Vadisi) — Gölge Avcı
            S("intro8", Dil.T("9. Bölüm: Gölgelerin Vadisi"),
                Dil.T("mira|Biri bizi izliyor. Günlerdir."),
                Dil.T("kaya|Ben de hissediyorum. Gece nöbetlerini ikiye katlayın."),
                Dil.T("ayaz|Vadiden geçeceğiz. Boşluğun kapısı vadinin sonunda."));
            S("boss8", Dil.T("Avcı ve Av"),
                Dil.T("boss|Haftalardır sizi izliyorum. En zayıfınız kim, biliyorum."),
                Dil.T("mira|Ben de seni izliyordum. Ve ben ıskalamam."));
            S("win8", Dil.T("Kapının Önünde"),
                Dil.T("ayaz|İşte Boşluğun Kapısı. Lord'un ötede bizi beklediğini hissediyorum."),
                Dil.T("kaya|Ne olursa olsun, birlikte gireceğiz."),
                Dil.T("mira|Birlikte çıkacağız da."));

            // 10. Bölüm — Boşluğun Kapısı (Gölge Diyarı, Boşluk) — Boşluk Lordu
            S("intro9", Dil.T("10. Bölüm: Boşluğun Kapısı"),
                Dil.T("lord|Demek sonunda geldiniz. Köyünüz, surlarınız, askerleriniz... Hepsi boşluğun içinde bir toz tanesi."),
                Dil.T("ayaz|Bir zamanlar sen de bir köyü korumak için büyü öğrendin. Ne oldu sana?"),
                Dil.T("lord|Gördüm. Her şeyin sonunu gördüm. Ben yalnızca kaçınılmaz olanı hızlandırıyorum."),
                Dil.T("kaya|Biz de kaçınılmaz olanı erteliyoruz. Hem de çok uzun bir süre!"));
            S("boss9", Dil.T("Son Savaş"),
                Dil.T("lord|Gelin o zaman. Boşluğun gerçek yüzünü görün!"),
                Dil.T("ayaz|Herkes yerine! Bu, son savaş!"));
            S("win9", Dil.T("Son: Şafak"),
                Dil.T("lord|İmkânsız... Boşluk... beni... geri çağırıyor..."),
                Dil.T("ayaz|Kapı kapanıyor. Sürü dağılıyor!"),
                Dil.T("nuri|Köyden haber var: zombiler toz olup savruldu. Çocuklar sokaklarda oynuyor!"),
                Dil.T("kaya|Şimdi ne yapacağız, büyücü?"),
                Dil.T("ayaz|Şimdi mi? Yeniden inşa edeceğiz. Ve bir dahaki sürüye hazır olacağız."));
            return D;
        }
    }
}
