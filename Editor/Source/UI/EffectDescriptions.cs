using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Gp200.Replica;

/// <summary>Pure visual metadata: category colors, fallback mini-pedals, style labels,
/// and localized tonal descriptions. Does not fabricate presets or device state.</summary>
internal static class EffectDescriptions
{
    internal static readonly string[] StyleNames =
    [
        "Metal", "Rock", "Pop", "Blues", "Jazz",
        "Country", "Acoustic", "Funk", "Fusion", "Ambient",
        "Bass", "Clean", "Crunch", "Lead", "Solo",
        "Vintage", "Modern", "Alternative", "Classic", "Other"
    ];

    internal static string StyleName(int index) =>
        index >= 0 && index < StyleNames.Length ? StyleNames[index] : "-";

    internal static string Describe(AlgorithmInfo? algorithm, string moduleLabel)
    {
        if (algorithm == null)
            return UiText.L(
                "Select a block from the signal chain to inspect its model and parameters.",
                "Selecciona un bloque de la cadena de señal para inspeccionar su modelo y parámetros.",
                "Selecione um bloco na cadeia de sinal para inspecionar seu modelo e parâmetros.");
        if (algorithm.IsNone)
            return UiText.L(
                "This slot is currently empty. Select a family and model from the list to insert an effect.",
                "Esta ranura está vacía. Selecciona una familia y un modelo de la lista para insertar un efecto.",
                "Este slot está vazio. Selecione uma família e um modelo na lista para inserir um efeito.");

        string n = algorithm.Name.ToLowerInvariant();
        if (n.Contains("boost") && !n.Contains("micro") && !n.Contains("ac") && !n.Contains("fat"))
            return UiText.L(
                "Based on famous clean boost pedal circuitry. Provides up to +20dB of pure lift, strong low-end body, and crisp high frequency sparkle — making clean and driven tones cut smoothly through the mix.",
                "Basado en un famoso circuito de pedal clean boost. Ofrece hasta +20 dB de realce puro, graves sólidos y agudos brillantes, haciendo que los tonos limpios y saturados destaquen en la mezcla.",
                "Baseado em um famoso circuito de pedal clean boost. Oferece até +20 dB de ganho limpo, graves encorpados e agudos definidos — fazendo timbres limpos e saturados cortarem suavemente na mixagem.");
        if (n.Contains("micro boost"))
            return UiText.L(
                "Compact single-knob transparent level boost modeled after a classic studio preamp pedal. Pushes tube amps into natural saturation without coloring your core guitar voice.",
                "Boost compacto y transparente de un solo mando inspirado en un clásico pedal de previo de estudio. Empuja amplificadores a válvulas hacia una saturación natural sin colorear tu guitarra.",
                "Boost compacto e transparente de um único controle inspirado em um clássico pedal de pré-amplificador de estúdio. Empurra amplificadores valvulados para saturação natural sem alterar o timbre original.");
        if (n.Contains("comp"))
            return UiText.L(
                "Smooth studio/pedal compression that evens out picking dynamics, adds sustain, and tightens transient attack for clean chords and lead lines.",
                "Compresión suave de estudio/pedal que equilibra la dinámica de la púa, añade sustain y define el ataque para acordes limpios y solos.",
                "Compressão suave de estúdio/pedal que equilibra a dinâmica da palhetada, aumenta o sustain e dá firmeza ao ataque em acordes limpos e solos.");
        if (n.Contains("gate"))
            return UiText.L(
                "Fast-responding noise gate designed to suppress hum and hiss between notes while preserving natural decay and picking sensitivity.",
                "Puerta de ruido de respuesta rápida diseñada para suprimir zumbidos y siseos entre notas conservando el decaimiento natural y la sensibilidad.",
                "Noise gate de resposta rápida projetado para eliminar chiados e ruídos entre as notas, preservando o decaimento natural e a sensibilidade do toque.");
        if (n.Contains("volume"))
            return UiText.L(
                "Transparent linear/taper volume block positioned in the signal chain for swells, level balancing, and expression pedal control.",
                "Bloque de volumen transparente en la cadena de señal para swells, ajuste de nivel y control mediante pedal de expresión.",
                "Bloco de volume transparente posicionado na cadeia de sinal para swells, equilíbrio de nível e controle por pedal de expressão.");
        if (n.Contains("wah"))
            return UiText.L(
                "Expressive inductor-based wah filter with vocal midrange sweep. Assign an expression pedal to sweep from warm lows to biting highs in real time.",
                "Filtro wah expresivo con barrido de medios vocal. Asigna un pedal de expresión para recorrer desde graves cálidos hasta agudos intensos en tiempo real.",
                "Filtro wah expressivo com varredura vocal nos médios. Atribua um pedal de expressão para variar de graves quentes até agudos incisivos em tempo real.");
        if (n.Contains("green od") || n.Contains("od 9"))
            return UiText.L(
                "Classic Japanese midrange-focused overdrive. Tightens low frequencies and pushes amp front-ends with singing harmonic sustain.",
                "Clásico overdrive japonés enfocado en medios. Ajusta los graves y empuja el amplificador con un sustain armónico cantabile.",
                "Clássico overdrive japonês focado nos médios. Firma os graves e empurra o pré do amplificador com sustain harmônico expressivo.");
        if (n.Contains("ev 51"))
            return UiText.L(
                "High-gain American lead amplifier voiced for aggressive palm mutes, dense harmonic saturation, and articulate modern rock and metal leads.",
                "Amplificador americano de alta ganancia diseñado para palm mutes agresivos, saturación armónica densa y solos articulados de rock y metal moderno.",
                "Amplificador americano de alto ganho ajustado para palm mutes agressivos, saturação harmônica densa e solos articulados de rock e metal moderno.");
        if (n.Contains("mess"))
            return UiText.L(
                "Iconic multi-stage high-gain tone delivering thick low-end punch, focused midrange presence, and responsive dynamics for heavy riffs and leads.",
                "Icónico tono de alta ganancia multietapa con graves potentes, medios presentes y gran dinámica para riffs pesados y solos.",
                "Timbre icônico de alto ganho em múltiplos estágios com graves fortes, médios presentes e ótima dinâmica para riffs pesados e solos.");
        if (n.Contains("chorus"))
            return UiText.L(
                "Lush analog-style modulation chorus adding stereo width, gentle pitch shimmer, and classic liquid movement to clean and rhythm tones.",
                "Exuberante chorus analógico que añade amplitud estéreo, brillo sutil y movimiento clásico a tonos limpios y rítmicos.",
                "Chorus analógico envolvente que adiciona abertura estéreo, leve brilho de afinação e movimento clássico a timbres limpos e bases.");
        if (n.Contains("phase"))
            return UiText.L(
                "Warm multi-stage phaser sweeping notched harmonic peaks for psychedelic cleans and subtle rhythmic motion.",
                "Phaser cálido multietapa que barre picos armónicos para limpios psicodélicos y movimiento rítmico sutil.",
                "Phaser quente em múltiplos estágios que varre picos harmônicos para limpos psicodélicos e movimento rítmico sutil.");
        if (n.Contains("plate"))
            return UiText.L(
                "Classic studio plate reverb producing dense, smooth ambient tails that sit effortlessly behind guitars without muddying articulation.",
                "Clásica reverb plate de estudio con colas densas y suaves que acompañan la guitarra sin enturbiar la articulación.",
                "Clássico reverb plate de estúdio com caudas densas e suaves que envolvem a guitarra sem embolar a articulação.");
        if (n.Contains("room") || n.Contains("hall"))
            return UiText.L(
                "Natural acoustic space emulation recreating realistic early reflections and decay from tight tracking rooms to expansive concert halls.",
                "Emulación natural de espacios acústicos con reflexiones tempranas realistas desde salas compactas hasta grandes auditorios.",
                "Emulação natural de ambientes acústicos com reflexões iniciais realistas, de salas compactas até grandes salas de concerto.");
        if (n.Contains("eq"))
            return UiText.L(
                "Precision graphic/parametric equalizer for sculpting low-end tightness, vocal midrange clarity, and upper-harmonic air.",
                "Ecualizador gráfico/paramétrico de precisión para esculpir graves ajustados, medios claros y aire en los agudos.",
                "Equalizador gráfico/paramétrico de precisão para moldar graves firmes, médios definidos e brilho nos harmônicos agudos.");
        if (n.Contains("cab") || moduleLabel == "CAB")
            return UiText.L(
                "High-resolution speaker cabinet impulse response capturing microphone placement, enclosure resonance, and speaker breakup character.",
                "Respuesta al impulso de pantalla de alta resolución que captura la colocación del micrófono, la resonancia y el carácter del altavoz.",
                "Resposta de impulso (IR) de caixa de alta resolução capturando posicionamento de microfone, ressonância e caráter do falante.");
        if (n.Contains("dly") || moduleLabel == "DLY")
            return UiText.L(
                "Tempo-synced delay processor with adjustable mix, feedback, and tonal filtering for rhythmic echoes and ambient trails.",
                "Procesador de delay sincronizado con el tempo con mezcla, realimentación y filtrado tonal ajustables para ecos rítmicos y ambientes.",
                "Processador de delay sincronizado ao tempo com mix, feedback e filtragem tonal ajustáveis para ecos rítmicos e ambiências.");
        if (moduleLabel == "AMP")
            return UiText.L(
                $"Modeled {algorithm.Name} amplifier stage with interactive gain, tone stack, and master volume dynamics tuned for responsive playing feel.",
                $"Etapa de amplificador modelada {algorithm.Name} con ganancia, ecualización y volumen maestro interactivos para una sensación dinámica.",
                $"Estágio de amplificador modelado {algorithm.Name} com ganho, equalização e volume master interativos para resposta natural ao toque.");
        return UiText.L(
            $"Valeton GP-200 {moduleLabel} module model: {algorithm.Name}. Use the interactive controls on the left to shape your tone, or choose another model from the list.",
            $"Modelo del módulo {moduleLabel} de GP-200: {algorithm.Name}. Usa los controles de la izquierda para moldear tu tono o elige otro modelo de la lista.",
            $"Modelo do módulo {moduleLabel} da GP-200: {algorithm.Name}. Use os controles à esquerda para ajustar seu timbre ou escolha outro modelo na lista.");
    }

    internal static Color CategoryColor(string module) => module switch
    {
        "NR"  => Color.FromRgb(220, 226, 234),
        "VOL" => Color.FromRgb(126, 76, 230),
        "PRE" => Color.FromRgb(42, 92, 188),
        "WAH" => Color.FromRgb(186, 146, 52),
        "DST" => Color.FromRgb(176, 40, 48),
        "AMP" => Color.FromRgb(64, 70, 80),
        "CAB" => Color.FromRgb(46, 52, 62),
        "EQ"  => Color.FromRgb(32, 198, 174),
        "MOD" => Color.FromRgb(36, 134, 152),
        "DLY" => Color.FromRgb(198, 52, 108),
        "RVB" => Color.FromRgb(234, 142, 34),
        _     => Color.FromRgb(74, 128, 232)
    };

    internal static FrameworkElement MiniPedalFallback(string module, double size = 46)
    {
        var accent = CategoryColor(module);
        return new Border
        {
            Width = size * 0.72,
            Height = size,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(accent),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = module,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = module == "NR" ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }
}
