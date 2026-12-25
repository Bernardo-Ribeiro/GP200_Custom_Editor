using System.Text.RegularExpressions;
using System.Windows;
namespace Gp200.Replica;
public static class UiText
{
    public static string Language { get; set; } = "en";
    static readonly Dictionary<string,string> English = Load();
    static Dictionary<string,string> Load()
    {
        var result=Pairs.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(s=>s.TrimEnd('\r').Split('|',2)).ToDictionary(p=>p[0].Replace("\\n","\n"),p=>p[1].Replace("\\n","\n"));
        foreach(var pair in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","ui-en-extra.json")))!)result[pair.Key]=pair.Value;
        return result;
    }
    internal static IReadOnlyDictionary<string,string> EnglishCatalog=>English;
    static readonly KeyValuePair<string,string>[] Patterns=English.Where(p=>p.Key.Contains("{0}")).OrderByDescending(p=>Regex.Replace(p.Key,@"\{\d+}","").Length).ToArray();
    public static string L(string en, string es, string pt) => Language switch
    {
        "pt-BR" => pt,
        "es" => es,
        _ => en
    };
    public static string Filter(string filter)=>string.Join("|",filter.Split('|').Select((part,i)=>i%2==0?T(part):part));
    public static string T(string text)
    {
        if(Language=="pt-BR")
        {
            if(Portuguese.TryGetValue(text,out var pt))return pt;
            foreach(var pair in PtPatterns)
            {
                string pattern="^"+Regex.Replace(Regex.Escape(pair.Key),@"\\\{\d+}","(.*?)")+"$";
                var match=Regex.Match(text,pattern,RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
                if(match.Success)return Regex.Replace(pair.Value,@"\{(\d+)}",m=>match.Groups[int.Parse(m.Groups[1].Value)+1].Value);
            }
            return text;
        }
        if(Language!="en")
        {
            if(Spanish.TryGetValue(text,out var spanish))return spanish;
            foreach(var pair in EsPatterns)
            {
                string pattern="^"+Regex.Replace(Regex.Escape(pair.Key),@"\\\{\d+}","(.*?)")+"$";
                var match=Regex.Match(text,pattern,RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
                if(match.Success)return Regex.Replace(pair.Value,@"\{(\d+)}",m=>match.Groups[int.Parse(m.Groups[1].Value)+1].Value);
            }
            return text;
        }
        if(English.TryGetValue(text,out var value))return value;
        foreach(var pair in Patterns)
        {
            string pattern="^"+Regex.Replace(Regex.Escape(pair.Key),@"\\\{\d+}","(.*?)")+"$";
            var match=Regex.Match(text,pattern,RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
            if(match.Success)return Regex.Replace(pair.Value,@"\{(\d+)}",m=>match.Groups[int.Parse(m.Groups[1].Value)+1].Value);
        }
        return text;
    }
    static readonly Dictionary<string,string> Portuguese=LoadPortuguese();
    static readonly KeyValuePair<string,string>[] PtPatterns=Portuguese.Where(p=>p.Key.Contains("{0}")).OrderByDescending(p=>Regex.Replace(p.Key,@"\{\d+}","").Length).ToArray();
    static Dictionary<string,string> LoadPortuguese()
    {
        var result=PortugueseBuiltIn();
        string extraPath=Path.Combine(AppContext.BaseDirectory,"Data","ui-pt-BR-extra.json");
        if(File.Exists(extraPath))
            foreach(var pair in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(extraPath))!)result[pair.Key]=pair.Value;
        return result;
    }
    static Dictionary<string,string> PortugueseBuiltIn()=>new()
    {
        // Basic words & commands
        ["Nombre"]="Nome",["Name"]="Nome",["Autor"]="Autor",["Author"]="Autor",
        ["Volumen"]="Volume",["Volume"]="Volume",["Estilo"]="Estilo",["Style"]="Estilo",
        ["Notas"]="Notas",["Notes"]="Notas",["Note"]="Nota",
        ["Guardar"]="Salvar",["Save"]="Salvar",["Guardar activo"]="Salvar ativo",["Guardar en GP-200"]="Salvar na GP-200",
        ["Cancelar"]="Cancelar",["Cancel"]="Cancelar",["Close"]="Fechar",
        ["Deshacer"]="Desfazer",["Undo"]="Desfazer",["Rehacer"]="Refazer",["Redo"]="Refazer",
        ["Copiar"]="Copiar",["Copy"]="Copiar",["Copiar preset"]="Copiar preset",
        ["Pegar…"]="Colar…",["Paste…"]="Colar…",["Pegar preset aquí…"]="Colar preset aqui…",
        ["Recargar"]="Atualizar",["Refresh"]="Atualizar",
        ["Renombrar"]="Renomear",["Rename"]="Renomear",["Renombrar slot"]="Renomear slot",["Renombrar tipo"]="Renomear tipo",
        ["Exportar…"]="Exportar…",["Export…"]="Exportar…",["Exportar copia…"]="Exportar cópia…",["Exportar preset…"]="Exportar preset…",
        ["Importar…"]="Importar…",["Import…"]="Importar…",["Importar PRST…"]="Importar PRST…",
        ["Abrir presets"]="Abrir presets",["Abrir manual"]="Abrir manual",
        ["Bancos y presets"]="Bancos e presets",["Tu preset"]="Seu preset",
        ["Leer GP-200"]="Ler GP-200",["Read GP-200"]="Ler GP-200",
        ["Leer 256 presets"]="Ler 256 presets",["Leer banco IR"]="Ler banco IR",
        ["Leer slots"]="Ler slots",["Read slots"]="Ler slots",
        ["Buscar"]="Buscar",["Search"]="Buscar",
        ["Buscar algoritmo"]="Buscar algoritmos",["Search model"]="Buscar modelo",
        ["Buscar por nombre o posición"]="Buscar por nome ou posição",
        ["Aplicar parámetros"]="Aplicar parâmetros",["Acceso rápido"]="Acesso rápido",
        ["Asignaciones CTRL"]="Atribuições CTRL",["Expresión"]="Expressão",
        ["Función"]="Função",["Rango"]="Faixa",["Orden de bloques"]="Ordem dos blocos",
        ["Archivo WAV"]="Arquivo WAV",["WAV file"]="Arquivo WAV",
        ["Seleccionar WAV…"]="Selecionar WAV…",["Select WAV…"]="Selecionar WAV…",
        ["Gestionar slots…"]="Gerenciar slots…",["Manage slots…"]="Gerenciar slots…",
        ["IR Name · máximo 16 caracteres"]="Nome do IR · máx. 16 caracteres",
        ["IR Name · 16 characters maximum"]="Nome do IR · máx. 16 caracteres",
        ["Ningún WAV seleccionado"]="Nenhum WAV selecionado",["No WAV selected"]="Nenhum WAV selecionado",
        ["Selecciona un WAV y su posición de destino."]="Selecione um WAV e sua posição de destino.",
        ["Selecciona archivo, slot y nombre."]="Selecione arquivo, slot e nome.",
        ["Importando IR…"]="Importando IR…",["IR importado correctamente."]="IR importado com sucesso.",
        ["Importación confirmada · USER IR {0} · {1} muestras."]="Importação confirmada · USER IR {0} · {1} amostras.",
        ["Catálogo IR incompleto."]="Catálogo IR incompleto.",
        ["Reemplazar USER IR {0} · {1}?"]="Substituir USER IR {0} · {1}?",
        ["Reemplazar IR"]="Substituir IR",
        ["Cambios directos al preset activo. Guardar en GP-200 conserva los cambios."]="Alterações diretas no preset ativo. Salve na GP-200 para manter permanentemente.",
        ["Cambios sin guardar"]="Alterações não salvas",
        ["Hay cambios locales sin exportar. ¿Cerrar?"]="Há alterações locais não exportadas. Fechar?",
        ["Parámetro conservado sin etiqueta"]="Parâmetro preservado sem rótulo",
        ["Arrastra verticalmente o usa la rueda; también puedes escribir el valor."]="Arraste na vertical ou use a roda do mouse; você também pode digitar o valor.",
        ["{0} · {1}\nArrastra el bloque a otra posición."]=" {0} · {1}\nArraste o bloco para outra posição.",
        ["Módulo {0}"]="Módulo {0}",["Para {0}"]="Para {0}",["Acceso {0}"]="Acesso {0}",
        ["Algoritmo desconocido"]="Algoritmo desconhecido",
        ["CTRL Setting"]="Config. de CTRL",["EXP Setting"]="Config. de EXP",["Quick Access"]="Acesso Rápido",["FX Loop"]="FX Loop",
        ["Mode"]="Modo",["Parallel"]="Paralelo",["Series"]="Série",
        ["Patch Volume"]="Volume do Preset",["Patch Tempo"]="Tempo do Preset",
        ["Las casillas eligen los bloques de la asignación CTRL; no son sus interruptores de activación."]="As caixas selecionam os blocos atribuídos ao CTRL; elas não ligam nem desligam os blocos.",
        ["Espera a que termine la edición pendiente."]="Aguarde a edição pendente terminar.",
        ["Cambio aplicado. El guardado permanente se realiza desde la pantalla principal."]="Alteração aplicada. Salve permanentemente pela tela principal.",
        ["Cambio aplicado a la copia local. Puedes deshacerlo o exportar otro archivo."]="Alteração aplicada à cópia local. Você pode desfazer ou exportar outro arquivo.",
        ["Cambio rehecho."]="Alteração refeita.",["Cambio deshecho."]="Alteração desfeita.",
        ["Conecta primero la edición en vivo del preset activo. Para importar una copia local usa Importar."]="Conecte primeiro a edição ao vivo do preset ativo. Para importar uma cópia local, use Importar.",
        ["Conecta la GP-200 antes de pegar."]="Conecte a GP-200 antes de colar.",
        ["Conecta la GP-200 para seleccionar esta posición."]="Conecte a GP-200 para selecionar esta posição.",
        ["Copia primero un preset y elige una posición de la GP-200."]="Copie primeiro um preset e escolha uma posição da GP-200.",
        ["Guardar GP-200"]="Salvar na GP-200",["Pegar preset"]="Colar preset",["Importar presets"]="Importar presets",
        ["Conexión interrumpida: "]="Conexão interrompida: ",
        ["GP-200 · Estado actualizado desde la pedalera."]="GP-200 · Estado atualizado pela pedaleira.",
        ["Guardado y verificado en GP-200."]="Salvo e verificado na GP-200.",
        ["Guardado y verificado en GP-200. "]="Salvo e verificado na GP-200. ",
        [". Copia anterior: "]=". Backup anterior: ",
        ["Conexión GP-200"]="Conexão GP-200",
        ["Edición en vivo"]="Edição ao vivo",
        ["Edición interrumpida · vuelve a conectar"]="Edição interrompida · reconecte",
        ["Enviando edición en tiempo real…"]="Enviando edição em tempo real…",
        ["Enviando y verificando edición en GP-200…"]="Enviando e verificando edição na GP-200…",
        ["GP-200 · Edición confirmada por lectura. Pendiente de guardar en memoria."]="GP-200 · Edição confirmada por leitura. Pendente de salvar na memória.",
        ["GP-200 · Edición confirmada por lectura del preset activo. Sin guardar en memoria."]="GP-200 · Edição confirmada por leitura do preset ativo. Não salvo na memória.",
        ["Manual local del equipo, documentación de la réplica e inspección de archivos de firmware."]="Manual local do equipamento, documentação da réplica e inspeção de arquivos de firmware.",
        ["Ayuda, preferencias e información"]="Ajuda, preferências e informações",
        ["GP-200 · Ayuda y preferencias"]="GP-200 · Ajuda e preferências",
        ["Elegir manual…"]="Escolher manual…",["Informe de progreso"]="Relatório de progresso",
        ["Fuentes y evidencias"]="Fontes e evidências",["Inspeccionar firmware BIN…"]="Inspecionar firmware BIN…",
        ["Ver firmware aportado"]="Ver firmware fornecido",["Guardar informe…"]="Salvar relatório…",
        ["Escala de interfaz:"]="Escala da interface:",["Idioma:"]="Idioma:",
        ["Idioma guardado. Reinicia la aplicación para aplicarlo."]="Idioma salvo. Reinicie o aplicativo para aplicar.",
        ["Banda {0} · Hz"]="Banda {0} · Hz",["Banda {0} · dB"]="Banda {0} · dB",["Banda {0} · Q"]="Banda {0} · Q",
        ["Low Cut (19 = extremo mínimo)"]="Corte de graves (19 = mínimo)",
        ["High Cut (20001 = extremo máximo)"]="Corte de agudos (20001 = máximo)",
        ["Reset template…"]="Restaurar modelo…",["Reset footswitch template"]="Restaurar modelo de footswitch",
        ["Input / Output Settings"]="Entrada / Saída",["USB Audio Settings"]="Áudio USB",
        ["Auto Cab Match"]="CAB Automático",["Device Display"]="Tela do Equipamento",
        ["Dry"]="Seco",["Wet"]="Processado",["Line"]="Linha",["Wait"]="Aguardar",["Initial"]="Inicial",
        ["Tuner"]="Afinador",["Drum"]="Bateria",["Patch Mode"]="Modo Preset",["Stomp Mode"]="Modo Pedal",["User Mode"]="Modo Usuário",
        ["Bank"]="Banco",["Bank +"]="Banco +",["Bank −"]="Banco −",["Bank -"]="Banco -",
        ["Patch"]="Preset",["Patch +"]="Preset +",["Patch −"]="Preset −",
        ["Patch A"]="Preset A",["Patch B"]="Preset B",["Patch C"]="Preset C",["Patch D"]="Preset D",
        ["Internal"]="Interno",["External"]="Externo",["DIN Only"]="Somente DIN",["USB Only"]="Somente USB",["Mixed"]="Misto",
        ["Sin asignar"]="Não atribuído",["Tipo {0:00}"]="Tipo {0:00}",["Banco {0:00}"]="Banco {0:00}",
        ["Archivos locales"]="Arquivos locais",["GP-200 · 256 posiciones"]="GP-200 · 256 posições",
        ["Todos los bancos"]="Todos os bancos",["All"]="Todos"
    };
    static readonly Dictionary<string,string> Spanish=LoadSpanish();
    static readonly KeyValuePair<string,string>[] EsPatterns=Spanish.Where(p=>p.Key.Contains("{0}")).OrderByDescending(p=>Regex.Replace(p.Key,@"\{\d+}","").Length).ToArray();
    static Dictionary<string,string> LoadSpanish()
    {
        var result=SpanishBuiltIn();
        foreach(var pair in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","ui-es-extra.json")))!)result[pair.Key]=pair.Value;
        return result;
    }
    static Dictionary<string,string> SpanishBuiltIn()=>new()
    {
        ["Input / Output Settings"]="Entrada / salida",["USB Audio Settings"]="Audio USB",["Input Level (dB)"]="Nivel de entrada (dB)",["Input Mode"]="Modo de entrada",
        ["USB Rec Level (dB)"]="Nivel de grabación USB (dB)",["USB Rec Mode L"]="Modo de grabación USB L",["USB Rec Mode R"]="Modo de grabación USB R",["USB Monitor (dB)"]="Monitor USB (dB)",
        ["Auto Cab Match"]="CAB automático",["Device Display"]="Pantalla del equipo",["Signal Chain"]="Cadena de señal",["Patch"]="Preset",
        ["MIDI In Source"]="Fuente de entrada MIDI",["Input CH DIN"]="Canal de entrada DIN",["Input CH USB"]="Canal de entrada USB",["Output CH DIN"]="Canal de salida DIN",["Output CH USB"]="Canal de salida USB",
        ["Clock Source"]="Fuente de reloj",["Clock Out DIN"]="Salida de reloj DIN",["Clock Out USB"]="Salida de reloj USB",["DIN Only"]="Solo DIN",["USB Only"]="Solo USB",["Mixed"]="Mixto",["External"]="Externo",["Internal"]="Interno",
        ["About"]="Acerca de",["Help"]="Ayuda",["Release Notes"]="Notas de versión",["General"]="General",["Mode"]="Modo",["Parallel"]="Paralelo",["Series"]="Serie",["Dry"]="Sin procesar",["Wet"]="Procesado",["Line"]="Línea",
        ["Single Footswitch"]="Pulsador simple",["Double Footswitch"]="Pulsador doble",["None"]="Ninguno",["Initial"]="Inicial",["Wait"]="Esperar",["Tuner"]="Afinador",["Drum"]="Ritmos",["Bank"]="Banco",
        ["Bank +"]="Banco +",["Bank −"]="Banco −",["Patch +"]="Preset +",["Patch −"]="Preset −",["Patch A"]="Preset A",["Patch B"]="Preset B",["Patch C"]="Preset C",["Patch D"]="Preset D",
        ["Drum Patch +"]="Patrón +",["Drum Patch −"]="Patrón −",["Patch Mode"]="Modo preset",["Stomp Mode"]="Modo pedal",["User Mode"]="Modo usuario",
        ["CTRL Setting"]="Asignaciones CTRL",["EXP Setting"]="Asignaciones EXP",["Quick Access"]="Acceso rápido",["Patch Volume"]="Volumen del preset",["Patch Tempo"]="Tempo del preset",["Reset template…"]="Restablecer plantilla…",["Reset footswitch template"]="Restablecer plantilla de footswitch"
    };
    const string Pairs="""
Banda {0} · Hz|Band {0} · Hz
Banda {0} · dB|Band {0} · dB
Banda {0} · Q|Band {0} · Q
Low Cut (19 = extremo mínimo)|Low Cut (19 = minimum)
High Cut (20001 = extremo máximo)|High Cut (20001 = maximum)
Pulsa Leer GP-200 para cargar los ajustes actuales.|Click Read GP-200 to load the current settings.
Pulsa Leer 256 presets. Puedes abrir copias sin cambiar el preset activo de la GP-200.|Click Read 256 presets. You can open copies without changing the active GP-200 preset.
Abre tus presets para explorar bloques, parámetros y asignaciones.|Open presets to explore blocks, parameters and assignments.
Manual local del equipo, documentación de la réplica e inspección de archivos de firmware.|Local device manual, replica documentation and firmware file inspection.
Las casillas eligen los bloques de la asignación CTRL; no son sus interruptores de activación.|Checkboxes select blocks for the CTRL assignment; they do not enable or disable the blocks.
Arrastra un bloque en la cadena superior hasta otro bloque o hueco. También puedes seleccionarlo y usar estas flechas.|Drag a block in the upper chain to another block or position. You can also select it and use these arrows.
Quick Access · tres mandos|Quick Access · three controls
Nombre|Name
Autor|Author
Volumen|Volume
Estilo|Style
Notas|Notes
Guardar|Save
Guardar activo|Save active
Guardar en GP-200|Save to GP-200
Cancelar|Cancel
Deshacer|Undo
Rehacer|Redo
Copiar|Copy
Copiar preset|Copy preset
Pegar…|Paste…
Pegar preset aquí…|Paste preset here…
Recargar|Refresh
Renombrar|Rename
Renombrar slot|Rename slot
Renombrar tipo|Rename type
Exportar…|Export…
Exportar copia…|Export copy…
Exportar preset…|Export preset…
Exportar biblioteca…|Export library…
Importar…|Import…
Importar PRST…|Import PRST…
Importar WAV al slot…|Import WAV to slot…
Abrir presets|Open presets
Abrir copia local|Open local copy
Abrir copia editable|Open editable copy
Abrir manual|Open manual
Bancos y presets|Banks and presets
Banco leído.|Bank loaded.
Tu preset|Your preset
Tipos de preset|Preset types
Leer tipos|Read types
Leer slots|Read slots
Leer GP-200|Read GP-200
Leer 256 presets|Read 256 presets
Leer banco IR|Read IR bank
Leer banco seleccionado|Read selected bank
Seleccionar · edición|Select · edit
Buscar algoritmo|Search algorithms
Buscar por nombre o posición|Search by name or position
Cambiar algoritmo y cargar valores iniciales|Change algorithm and load default values
Cambiar también al CAB recomendado por el AMP|Also select the CAB recommended for the AMP
Bloque activado|Block enabled
Aplicar parámetros|Apply parameters
Acceso rápido|Quick access
Asignaciones CTRL|CTRL assignments
Expresión|Expression
Función|Function
Rango|Range
Para {0}|For {0}
Módulo {0}|Module {0}
Acceso {0}|Access {0}
{0} · parámetro {1}|{0} · parameter {1}
{0} · destino {1}|{0} · destination {1}
Orden de bloques|Block order
← Mover bloque|← Move block
Mover bloque →|Move block →
Mover send|Move send
Mover return|Move return
Nodos de FX loop|FX loop nodes
Arrastra este nodo a otro hueco de la cadena.|Drag this node to another position in the chain.
{0} · {1}\nArrastra el bloque a otra posición.|{0} · {1}\nDrag the block to another position.
CADENA · arrastra para reordenar · interruptor para activar|CHAIN · drag to reorder · switch to enable
Cambios locales|Local changes
Cambios directos al preset activo. Guardar en GP-200 conserva los cambios.|Changes apply directly to the active preset. Save to GP-200 stores them permanently.
Preset activo · cambios directos, guardar es una acción separada.|Active preset · immediate changes; save separately.
Entrada MIDI|MIDI input
Salida MIDI|MIDI output
Reloj MIDI|MIDI clock
Lista MIDI|MIDI chart
Ritmos|Drums
Patrón|Pattern
Tempo BPM|Tempo BPM
Ayuda · preferencias|Help · preferences
Ayuda, preferencias e información|Help, preferences and information
Manual y preferencias…|Manual and preferences…
Escala de interfaz:|Interface scale:
Idioma:|Language:
Idioma guardado. Reinicia la aplicación para aplicarlo.|Language saved. Restart the application to apply it.
Elegir manual…|Choose manual…
Informe de progreso|Progress report
Fuentes y evidencias|Sources and evidence
Guardar informe…|Save report…
Guardar evidencia…|Save evidence…
Inspeccionar firmware BIN…|Inspect firmware BIN…
Ver firmware aportado|View supplied firmware
Archivo WAV|WAV file
Seleccionar WAV…|Select WAV…
Gestionar slots…|Manage slots…
Ningún WAV seleccionado|No WAV selected
Selecciona archivo, slot y nombre.|Select a file, slot and name.
Selecciona un WAV y su posición de destino.|Select a WAV and its destination slot.
Comprobar carga|Check upload
Importando IR…|Uploading IR…
IR Name · máximo 16 caracteres|IR Name · 16 characters maximum
20 slots User IR · 1024 muestras|20 User IR slots · 1024 samples
Eliminar contenido del slot…|Delete slot contents…
Nombre (ASCII, máximo 16)|Name (ASCII, 16 maximum)
Nombre verificado en el catálogo.|Name verified in the catalog.
Nombre verificado mediante lectura del banco IR.|Name verified by reading the IR bank.
Slot IR vacío confirmado mediante lectura del catálogo.|Empty IR slot confirmed by catalog readback.
Importación confirmada · USER IR {0} · {1} muestras.|Upload confirmed · USER IR {0} · {1} samples.
Recibidos {0}/20 slots. Estado leído del dispositivo.|Received {0}/20 slots. State read from the device.
Recibidos {0}/10 slots.|Received {0}/10 slots.
Conectar · edición en vivo|Connect · live editing
Desconectar edición en vivo|Disconnect live editing
Comunicando con GP-200…|Communicating with GP-200…
Conectando y leyendo el preset activo…|Connecting and reading the active preset…
Enviando edición en tiempo real…|Sending live changes…
Enviando y verificando edición en GP-200…|Sending and verifying GP-200 changes…
Cargando biblioteca GP-200 · {0}/256|Loading GP-200 library · {0}/256
Biblioteca GP-200 cargada · 64 bancos / 256 presets.|GP-200 library loaded · 64 banks / 256 presets.
GP200 Replica · Editor local|GP200 Replica · Local editor
GP200 Replica · GP-200 conectada|GP200 Replica · GP-200 connected
GP-200 · Estado actualizado desde la pedalera.|GP-200 · State updated from the device.
GP-200 · Edición confirmada por lectura. Pendiente de guardar en memoria.|GP-200 · Changes verified by readback. Save to store permanently.
GP-200 · Edición confirmada por lectura del preset activo. Sin guardar en memoria.|GP-200 · Changes verified by active preset readback. Not stored permanently.
Espera a que termine la edición pendiente.|Wait for the pending edit to finish.
Espera a que termine la lectura o verificación en curso.|Wait for the current read or verification to finish.
Conecta la GP-200 antes de pegar.|Connect the GP-200 before pasting.
Conecta la GP-200 para seleccionar esta posición.|Connect the GP-200 to select this position.
Copia primero un preset y elige una posición de la GP-200.|Copy a preset first, then select a GP-200 destination.
Copiar → destino|Copy → destination
Mover → destino|Move → destination
Intercambiar ↔ destino|Swap ↔ destination
Copiar banco → destino|Copy bank → destination
Destino:|Destination:
Guardar activo → destino|Save active → destination
Vaciar preset…|Clear preset…
Cancelar lectura|Cancel reading
64 bancos · 4 presets por banco|64 banks · 4 presets per bank
20 tipos compartidos entre presets|20 types shared across presets
256 presets leídos. No se ha cambiado el sonido activo.|256 presets read. Active sound unchanged.
Leyendo {0}/256 · {1}%|Reading {0}/256 · {1}%
Importando {0}/{1}|Importing {0}/{1}
Copiando banco {0}/4|Copying bank {0}/4
Copia abierta para edición local.|Copy opened for local editing.
Copia exportada: {0}|Copy exported: {0}
{0} presets abiertos. Los originales se conservan.|{0} presets opened. Original files preserved.
{0} presets exportados en {1}|{0} presets exported to {1}
Introduce un valor entre {0} y {1}.|Enter a value between {0} and {1}.
Curva orientativa · arrastra los puntos; Q y Master Volume se ajustan debajo.|Illustrative curve · drag the points; adjust Q and Master Volume below.
Current State · lectura no disponible|Current State · readback unavailable
Valores conservados · avanzado|Preserved values · advanced
Detalles del archivo|File details
Un espacio para tu sonido|A space for your sound
TU SONIDO, A TU MANERA|YOUR SOUND, YOUR WAY
Editor independiente · interfaz basada en los flujos del editor oficial.|Independent editor · interface based on the official editor workflows.
GP-200 · Ayuda y preferencias|GP-200 · Help and preferences
GP-200 · Banco User IR|GP-200 · User IR bank
GP-200 · Bancos y presets|GP-200 · Banks and presets
GP-200 · Tipos de preset|GP-200 · Preset types
GP-200 · Slots SnapTone existentes|GP-200 · Existing SnapTone slots
GP200 · Ajustes, EQ, footswitch y ritmos|GP200 · Settings, EQ, footswitch and drums
Omni recibe en todos los canales. DIN Only, USB Only y External usan reloj externo; en esos modos TAP Tempo no controla el tempo. Clock Out habilita la salida de reloj del equipo.|Omni receives on all channels. DIN Only, USB Only and External use external clock; TAP Tempo does not control tempo in those modes. Clock Out enables the device clock output.
""";
}
public static class UiDialogs
{
    public static MessageBoxResult Show(string text,string caption,MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage icon=MessageBoxImage.None)=>MessageBox.Show(UiText.T(text),UiText.T(caption),buttons,icon);
    public static MessageBoxResult Show(Window owner,string text,string caption,MessageBoxButton buttons=MessageBoxButton.OK,MessageBoxImage icon=MessageBoxImage.None)=>MessageBox.Show(owner,UiText.T(text),UiText.T(caption),buttons,icon);
}
