using UnityEngine.Localization.Settings;

namespace Wingsuit;

// Every word the mod shows, in the player's own game language (English when the game's language is not here).
static class Lang
{
    public const int Title = 0, Desc = 1, Open = 2, Speed = 3, Turn = 4, Tuck = 5, Flare = 6, Close = 7;

    static readonly Dictionary<string, string[]> Packs = new()
    {
        ["en"] = new[] { "Wingsuit", "A suit with cloth wings between the arms and legs. Keep it in your backpack: fall from anywhere high and open it to fly.", "Open wings", "Dive / slow down", "Turn", "Tuck (faster)", "Flare (hold to land)", "Close wings" },
        ["es"] = new[] { "Traje aéreo", "Un traje con alas de tela entre los brazos y las piernas. Llévalo en la mochila: cae desde cualquier altura y ábrelo para volar.", "Abrir alas", "Picar / frenar", "Girar", "Plegarse (más rápido)", "Frenar (mantén para aterrizar)", "Cerrar alas" },
        ["de"] = new[] { "Wingsuit", "Ein Anzug mit Stoffflügeln zwischen Armen und Beinen. Trag ihn im Rucksack: Fall von irgendwo hoch oben und öffne ihn, um zu fliegen.", "Flügel öffnen", "Sinken / bremsen", "Drehen", "Anlegen (schneller)", "Abfangen (halten zum Landen)", "Flügel schließen" },
        ["fr"] = new[] { "Wingsuit", "Une combinaison avec des ailes de toile entre les bras et les jambes. Garde-la dans ton sac : tombe de haut et ouvre-la pour voler.", "Ouvrir les ailes", "Piquer / ralentir", "Tourner", "Se replier (plus vite)", "Arrondir (maintenir pour atterrir)", "Fermer les ailes" },
        ["it"] = new[] { "Tuta alare", "Una tuta con ali di tela tra braccia e gambe. Tienila nello zaino: cadi da un punto alto e aprila per volare.", "Apri le ali", "Picchiata / rallenta", "Gira", "Raccogliti (più veloce)", "Richiamata (tieni per atterrare)", "Chiudi le ali" },
        ["pt"] = new[] { "Wingsuit", "Um traje com asas de tecido entre os braços e as pernas. Leve-o na mochila: caia de qualquer lugar alto e abra-o para voar.", "Abrir asas", "Mergulhar / frear", "Virar", "Encolher (mais rápido)", "Arredondar (segure para pousar)", "Fechar asas" },
        ["ru"] = new[] { "Вингсьют", "Костюм с тканевыми крыльями между руками и ногами. Держи его в рюкзаке: прыгни с высоты и раскрой его, чтобы лететь.", "Раскрыть крылья", "Пикировать / тормозить", "Поворот", "Сложиться (быстрее)", "Выравнивание (держать для посадки)", "Сложить крылья" },
        ["pl"] = new[] { "Kombinezon lotniczy", "Kombinezon z materiałowymi skrzydłami między rękami a nogami. Noś go w plecaku: spadnij z wysoka i rozłóż go, by lecieć.", "Rozłóż skrzydła", "Nurkuj / zwolnij", "Skręt", "Złóż się (szybciej)", "Wyrównaj (przytrzymaj, by wylądować)", "Złóż skrzydła" },
        ["ja"] = new[] { "ウイングスーツ", "腕と脚の間に布の翼がついたスーツ。バックパックに入れておき、高い所から落ちたら開いて飛ぼう。", "翼を開く", "降下 / 減速", "旋回", "体をたたむ（加速）", "フレア（長押しで着地）", "翼を閉じる" },
        ["ko"] = new[] { "윙슈트", "팔과 다리 사이에 천 날개가 달린 슈트. 배낭에 넣어 두었다가 높은 곳에서 떨어질 때 펼쳐서 날아라.", "날개 펼치기", "급강하 / 감속", "선회", "몸 접기 (가속)", "플레어 (길게 눌러 착지)", "날개 접기" },
        ["zh"] = new[] { "翼装", "手臂和双腿之间带布翼的飞行服。放在背包里：从高处落下时展开即可飞行。", "展开翼", "俯冲 / 减速", "转向", "收拢（加速）", "拉平（按住以着陆）", "收起翼" },
        ["zh-Hant"] = new[] { "翼裝", "手臂和雙腿之間帶布翼的飛行服。放在背包裡：從高處落下時展開即可飛行。", "展開翼", "俯衝 / 減速", "轉向", "收攏（加速）", "拉平（按住以著陸）", "收起翼" },
        ["tr"] = new[] { "Kanat elbisesi", "Kollar ve bacaklar arasında kumaş kanatları olan bir elbise. Sırt çantanda taşı: yüksek bir yerden düş ve uçmak için aç.", "Kanatları aç", "Dalış / yavaşla", "Dön", "Toplan (daha hızlı)", "Yükselt (inmek için basılı tut)", "Kanatları kapat" },
        ["cs"] = new[] { "Wingsuit", "Oblek s látkovými křídly mezi rukama a nohama. Měj ho v batohu: spadni z výšky a roztáhni ho, abys letěl.", "Roztáhnout křídla", "Klesat / zpomalit", "Zatáčet", "Sbalit se (rychleji)", "Vyrovnat (držet pro přistání)", "Složit křídla" },
        ["sv"] = new[] { "Vingdräkt", "En dräkt med tygvingar mellan armar och ben. Ha den i ryggsäcken: fall från något högt och öppna den för att flyga.", "Öppna vingarna", "Dyk / bromsa", "Sväng", "Krypa ihop (snabbare)", "Flare (håll för att landa)", "Stäng vingarna" },
        ["fi"] = new[] { "Siipipuku", "Puku, jossa on kangassiivet käsien ja jalkojen välissä. Pidä sitä repussa: putoa korkealta ja avaa se lentääksesi.", "Avaa siivet", "Syöksy / hidasta", "Käänny", "Kokoon (nopeammin)", "Loivenna (pidä laskeutuaksesi)", "Sulje siivet" },
    };

    public static string[] English => Packs["en"];

    static string[] _cached;
    static string _cachedCode;

    public static string[] Current
    {
        get
        {
            string code;
            try { code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "en"; }
            catch { code = "en"; }
            if (code == _cachedCode && _cached != null) return _cached;
            _cachedCode = code;
            var key = code.StartsWith("zh") && (code.Contains("Hant") || code.EndsWith("TW") || code.EndsWith("HK")) ? "zh-Hant" : code.Split('-')[0];
            return _cached = Packs.TryGetValue(code, out var p) || Packs.TryGetValue(key, out p) ? p : Packs["en"];
        }
    }

    public static string T(int i)
    {
        var p = Current;
        return i < p.Length ? p[i] : Packs["en"][i];
    }
}
