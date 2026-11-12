namespace FastBuddy.Core.Models;

/// <summary>
/// Orientační fáze půstu. Časy jsou průměrné a liší se podle člověka,
/// posledního jídla, pohybu a toho, jak je tělo na půst zvyklé.
/// </summary>
public sealed record FastStage(
    int Index,
    string Emoji,
    string Name,
    double StartHours,
    double? EndHours,
    string Description,
    string Tip)
{
    public TimeSpan Start => TimeSpan.FromHours(StartHours);
    public TimeSpan? End => EndHours is { } h ? TimeSpan.FromHours(h) : null;

    public string RangeText => EndHours is { } end ? $"{StartHours:0}–{end:0} h" : $"{StartHours:0}+ h";

    /// <summary>Postup uvnitř fáze 0..1 (poslední, otevřená fáze vrací 1).</summary>
    public double ProgressAt(TimeSpan elapsed)
    {
        if (End is not { } end) return elapsed >= Start ? 1 : 0;
        var p = (elapsed - Start) / (end - Start);
        return Math.Clamp(p, 0, 1);
    }
}

public static class FastStages
{
    public static IReadOnlyList<FastStage> All { get; } =
    [
        new(0, "🍽️", "Trávení", 0, 4,
            "Tělo zpracovává poslední jídlo. Cukr z jídla se dostává do krve a inzulin pomáhá ho uložit do zásob.",
            "Začátek je nejsnazší. Napij se vody a naplánuj si, čím zaměstnáš hlavu ve chvíli, kdy obvykle jíš."),
        new(1, "📉", "Pokles cukru", 4, 8,
            "Hladina cukru a inzulinu se vrací k normálu. Tělo začíná brát energii ze zásob glykogenu v játrech.",
            "Hlad teď často přichází ze zvyku, ne z potřeby. Obvykle odezní do 20 minut, pomůže sklenice vody nebo čaj."),
        new(2, "🔄", "Přechod", 8, 12,
            "Zásoby glykogenu se zmenšují a tělo postupně víc využívá tuky. Někdo může cítit únavu nebo slabší soustředění.",
            "Neslazená voda, čaj nebo černá káva jsou v pořádku. Na lehkou únavu často pomůže i špetka soli do vody."),
        new(3, "🔥", "Spalování tuků", 12, 18,
            "Tuky se stávají hlavním zdrojem energie a játra začínají tvořit ketony. Hlad bývá v téhle fázi slabší.",
            "Tady končí plán 16:8. Pokud se cítíš dobře, můžeš zkusit pokračovat, ale nemusíš."),
        new(4, "⚡", "Ketóza", 18, 24,
            "Ketonů v krvi přibývá a mozek je začíná využívat jako palivo. Část lidí popisuje jasnější hlavu.",
            "Při ketóze se může objevit kovová pachuť v ústech nebo jiný dech. Je to běžné, pij dostatek vody."),
        new(5, "🧹", "Autofagie", 24, 48,
            "Buňky ve zvýšené míře recyklují poškozené části. U zvířat je to dobře popsané, u lidí přesné načasování zatím známé není.",
            "Půsty delší než 24 hodin nejsou pro každého. Když nemáš zkušenost, nespěchej a prodlužuj postupně."),
        new(6, "💪", "Hluboká ketóza", 48, 72,
            "Ketóza se prohlubuje a stoupá hladina růstového hormonu, který pomáhá šetřit svaly.",
            "Hlídej minerály (sodík, draslík, hořčík). Při závratích nebo bušení srdce půst ukonči."),
        new(7, "🩺", "Dlouhý půst", 72, null,
            "Velmi dlouhý půst. Přínosy i rizika rostou a návrat k jídlu je potřeba dobře naplánovat.",
            "Takhle dlouhé půsty dělej jen po poradě s lékařem. Jídlo po nich začni lehce a v malých porcích."),
    ];

    /// <summary>Fáze, ve které je půst po uplynulé době.</summary>
    public static FastStage Current(TimeSpan elapsed)
    {
        for (var i = All.Count - 1; i >= 0; i--)
            if (elapsed >= All[i].Start)
                return All[i];
        return All[0];
    }

    public static FastStage? Next(FastStage stage) =>
        stage.Index + 1 < All.Count ? All[stage.Index + 1] : null;

    /// <summary>Kolik zbývá do další fáze (null v poslední fázi).</summary>
    public static TimeSpan? UntilNext(TimeSpan elapsed) =>
        Next(Current(elapsed)) is { } next ? next.Start - elapsed : null;

    public const string SafetyNote =
        "Časy fází jsou orientační a u každého se liší. Půst není vhodný v těhotenství a při kojení, " +
        "pro lidi s poruchou příjmu potravy, cukrovkou nebo užívající léky, které vyžadují jídlo. " +
        "Pokud se ti zatočí hlava, je ti špatně nebo cítíš výraznou slabost, půst ukonči.";
}
