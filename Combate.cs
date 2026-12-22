using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

internal sealed partial class Dex {
    int turnoDetectado;
    DateTime ultimaExploracion,turnoVisualHasta,proximoDialogo;
    string rivalActivo;
    DateTime proximaLecturaChat;
    DateTime proximoAviso;
    DateTime vigenciaCombate;
    int nivelRival;
    bool salvajeConfirmado,pvpConfirmado,combateEntrenador,alfaEnCombate;
    static bool MarcaAlfa(string nombre){return Regex.IsMatch(Normalizar(nombre),@"\b(?:alfa|alpha)\b");}
    static string SinMarcaAlfa(string nombre){return Regex.Replace(Normalizar(nombre),@"\b(?:alfa|alpha)\b", " ").Trim(' ', '[', ']', '(', ')', ':', '-', '!', '¡');}
    static bool AlfaEnTexto(string texto,string rival){
        if(string.IsNullOrEmpty(rival))return false;
        string nombre=Regex.Escape(Normalizar(rival));
        return Regex.IsMatch(Normalizar(texto),@"\b(?:(?:alfa|alpha)\s+"+nombre+"|"+nombre+@"\s*\(?\s*(?:alfa|alpha))\b");
    }
    DateTime posibleBarraSinNombreDesde;
    int maximoRivales;
    bool recontarAlVolver;
    Point[] censoAnterior=new Point[0];
    DateTime horaCensoAnterior;
    bool combateMultiple;
    bool capturaVisual;
    bool estadoPorIcono;
    int lecturasSinIcono;
    Rectangle zonaNombreVisual,ultimoNombreVisual;
    string especieNombreVisual;
    DateTime ultimaPesca;
    bool pescaCombate;
    static bool EsPvP(string texto){
        return Regex.IsMatch(Normalizar(texto),@"\b(?:combate pvp|pvp battle|repeticion pvp|jugador contra jugador|player vs player)\b");
    }

    const string ClaseEntrenador = @"(?:nadador[a]?|pescador[a]?|montaner[oa]|entrenador[a]?|as|criador[a]?|camperista|dominguero|joven|ornitologo|ornitologa|bird keeper)";
    static bool EsCombateNoSalvaje(string texto){
        var normal=Normalizar(texto);
        bool bloqueado=false;
        foreach(string linea in normal.Split('\n')){
            if(FinCombate.IsMatch(linea)||EsInicioSalvaje(linea)){bloqueado=false;continue;}
            if(EsPvP(linea)||Regex.IsMatch(linea,@"^\s*[¡!i|]?\s*" + ClaseEntrenador + @"\s+[\p{L}\p{N}][^\r\n]{0,65}[!¡]\s*$")||Regex.IsMatch(linea,
                @"\b(?:te desaf[ií]a(?: a combatir)?|quiere combatir|para un desafio a manos de|no puedes huir de un combate contra un entrenador|can.t run from a trainer battle|" + ClaseEntrenador + @"\s+[\p{L}\s'.-]{1,36}\s+(?:saca a|envio a|ha enviado a)|challenges you to a battle|would like to battle|trainer battle|combate de entrenador)\b"))
                bloqueado=true;
        }
        return bloqueado;
    }
    void MostrarCombateNoSalvaje(){
        if(combateEntrenador)panel.Datos("Combate de entrenador","",new string[0][],"No se puede capturar en este combate.",true);
        else panel.MomentoPvP();
    }

    static Rectangle AreaRelativa(Rectangle juego,double x,double y,double ancho,double alto){
        return new Rectangle(juego.Left+(int)(juego.Width*x),juego.Top+(int)(juego.Height*y),
            Math.Max(1,(int)(juego.Width*ancho)),Math.Max(1,(int)(juego.Height*alto)));
    }
    static int TurnoChat(string texto){
        int ultimo=0;
        foreach(string linea in Normalizar(texto).Split('\n')){
            if(FinCombate.IsMatch(linea)||EsInicioSalvaje(linea))ultimo=0;
            var m=Regex.Match(linea,@"\b(?:turn[o0]?)[\s:.]*([0-9]{1,3}|[il|])\s*(?:comen[zs]|start|ha comenz)",RegexOptions.IgnoreCase);
            if(m.Success)ultimo=int.Parse(Regex.Replace(m.Groups[1].Value,"[il|]","1"));
        }
        return ultimo;
    }
    string RivalVisible(string texto,bool tolerarRuido=false){
        var m=Regex.Match(UnirNivelOcr(texto),@"^\s*(.+?)\s*(?:N\s*v|Nivel|Niv|L\s*v)[\s\p{P}\p{S}\p{C}]{0,9}\d{1,3}\b",RegexOptions.IgnoreCase|RegexOptions.Multiline);
        if(!m.Success)return null;
        string nombre=QuitarMarcadoresRival(m.Groups[1].Value);
        string rival;
        if(nombresCombate.TryGetValue(Normalizar(nombre),out rival))return rival;
        if(MarcaAlfa(nombre)&&nombresCombate.TryGetValue(SinMarcaAlfa(nombre),out rival))return rival;
        string sinIcono=Regex.Replace(Normalizar(nombre),@"^\W*[\p{L}\d]{1,2}\W+","");
        if(nombresCombate.TryGetValue(sinIcono,out rival))return rival;
        if(sinIcono.Length>=6&&nombresCombate.TryGetValue(sinIcono.Substring(1),out rival))return rival;
        if(tolerarRuido){
            string limpio=Regex.Replace(Normalizar(nombre),@"[^a-z0-9]","");
            if(limpio.Length>=5){
                var aproximados=nombresCombate.Where(p=>{
                    string candidato=Regex.Replace(p.Key,@"[^a-z0-9]","");
                    return candidato.Length>0&&candidato[0]==limpio[0]&&UnaEdicionDeNombre(limpio,candidato);
                }).Select(p=>p.Value).Distinct().Take(2).ToArray();
                if(aproximados.Length==1)return aproximados[0];
            }
        }
        return null;
    }
    static bool UnaEdicionDeNombre(string leido,string esperado){
        if(leido.Length==esperado.Length)return leido==esperado||UnaLetraDistinta(leido,esperado);
        if(Math.Abs(leido.Length-esperado.Length)!=1)return false;
        string larga=leido.Length>esperado.Length?leido:esperado;
        string corta=leido.Length>esperado.Length?esperado:leido;
        int i=0;
        while(i<corta.Length&&larga[i]==corta[i])i++;
        return larga.Remove(i,1)==corta;
    }
    static string QuitarMarcadoresRival(string texto){
        return Regex.Replace(texto,@"[\u2640\u2642\u2605\u2606]+"," ").Trim(' ', '\t', '[', ']', '(', ')', ':', '-', '!', '¡');
    }
    const string NombreEnAviso=@"(?<especie>[\p{L}\u2640\u2642\u2605\u2606 .''-]{1,48}?)";
    static readonly Regex InicioSalvajeEs=new Regex(
        @"^\s*[¡!i|]?\s*(?<intro>(?:(?:ha\s+)?apareci(?:do|[oó])|aparece)\s+)?"
        +@"(?<articulo>(?:[il]{0,2}(?:una|un|n)|iljn)\s+)?"+NombreEnAviso
        +@"\s+salva[jil]e(?:\s+(?:ha\s+)?apareci(?:do|o))?[.!¡\s]*$");
    static readonly Regex InicioSalvajeEn=new Regex(
        @"^\s*(?<intro>a\s+wild\s+)"+NombreEnAviso+@"\s+appeared[.!\s]*$");
    static readonly Regex InicioSalvajePt=new Regex(
        @"^\s*(?<intro>(?:apareceu\s+)?(?:um|uma)\s+)"+NombreEnAviso
        +@"\s+selvagem(?:\s+apareceu)?[.!\s]*$");
    static Match LeerInicioSalvaje(string linea){
        string limpio=Regex.Replace(Normalizar(linea),@"^\s*\[(?:combate|battle|batalha)\]\s*","");
        var m=InicioSalvajeEs.Match(limpio);
        if(!m.Success)m=InicioSalvajeEn.Match(limpio);
        if(!m.Success)m=InicioSalvajePt.Match(limpio);
        return m;
    }
    string RivalDelAviso(string texto){
        foreach(var linea in texto.Split('\n')){
            var aviso=LeerInicioSalvaje(linea);
            string especie;
            if(aviso.Success&&nombresCombate.TryGetValue(SinMarcaAlfa(QuitarMarcadoresRival(aviso.Groups["especie"].Value)),out especie))
                return especie;
        }
        return null;
    }
    static readonly Regex FinCombate=new Regex(@"\b(?:escapas sin problemas|got away safely|has atrapado a|you caught)\b|\bya esta\b.{0,55}\batrapad[oa]\b");
    static bool EsInicioSalvaje(string linea){
        var inicio=LeerInicioSalvaje(linea);
        return inicio.Success&&(inicio.Groups["intro"].Success||inicio.Groups["articulo"].Success);
    }
    string RivalDelChat(string texto){
        string rival=null;
        foreach(var linea in Normalizar(texto).Split('\n')){
            if(FinCombate.IsMatch(linea)){rival=null;continue;}
            string mensaje=Regex.Replace(linea,@"^.{0,12}?[\])>]\s*","");
            var aviso=Regex.Match(mensaje,@"^\W*(?:[\p{L}\d]{1,5}\s+)?([\p{L} .’'♂♀-]+?)\s+salva[jil]e[\s\W]*$");
            string nombre;
            if(aviso.Success&&nombresCombate.TryGetValue(aviso.Groups[1].Value.Trim(),out nombre)){rival=nombre;continue;}
            var accion=Regex.Match(mensaje,@"^\W*i?(?:el|la)\s+([\p{L} .’'♂♀-]+?)\s+salva[jil]e\s+(?:ha |se ha |esta |sufre |tambien )");
            if(accion.Success&&nombresCombate.TryGetValue(accion.Groups[1].Value.Trim(),out nombre)){rival=nombre;continue;}
            nombre=RivalDelAviso(Regex.Replace(linea,@"^\s*\[[^\]]+\]\s*",""));
            if(nombre!=null)rival=nombre;
        }
        return rival;
    }
    Rectangle AreaChat(Rectangle juego){
        Rectangle chat;
        return zonas.TryGetValue("turnos",out chat)&&juego.Contains(chat)?chat:AreaRelativa(juego,0,.72,.295,.232);
    }
    void ActivarRival(string rival,double salud){
        if(rivalActivo!=rival){
            if(rivalActivo==null){
                pescaCombate=DateTime.UtcNow-ultimaPesca<=TimeSpan.FromSeconds(5);
                ultimaPesca=DateTime.MinValue;
            }
            alfaEnCombate=false;
            rivalActivo=rival;nivelRival=0;turnoDetectado=0;proximaLecturaChat=DateTime.MinValue;
            turno.Value=1;estado.SelectedIndex=0;
            salvajeConfirmado=false;pvpConfirmado=false;capturaVisual=false;
            estadoPorIcono=false;lecturasSinIcono=0;lecturasIconoCandidato=0;
            turnoVisualHasta=proximoDialogo=DateTime.MinValue;
        }
        valido=tasas.ContainsKey(rival);
        if(valido)especie.SelectedItem=rival;
        hp.Value=Math.Round((decimal)salud,1);
    }
    string chatVerificado="";
    bool psEnPausa;
    bool AlfaEnInicioDeChat(string texto,string rival){
        bool alfa=false;
        foreach(var linea in texto.Split('\n')){
            if(FinCombate.IsMatch(Normalizar(linea))){alfa=false;continue;}
            var m=LeerInicioSalvaje(linea);
            if(m.Success)alfa=RivalDelAviso(linea)==rival&&AlfaEnTexto(m.Groups["especie"].Value,rival);
        }
        return alfa;
    }
    void LimpiarCombate(){
        ReiniciarSafari();alfaEnCombate=false;
        espectadorConfirmado=false;rivalActivo=null;nivelRival=0;turnoDetectado=0;
        proximaLecturaChat=DateTime.MinValue;vigenciaCombate=DateTime.MinValue;
        salvajeConfirmado=pvpConfirmado=combateEntrenador=false;chatVerificado="";
        posibleBarraSinNombreDesde=DateTime.MinValue;
        marcoIndividualAnterior=marcoIntentoIndividual=Rectangle.Empty;
        vistaIndividual=proximoIntentoIndividual=DateTime.MinValue;
        maximoRivales=0;censoAnterior=new Point[0];horaCensoAnterior=DateTime.MinValue;combateMultiple=capturaVisual=false;
        recontarAlVolver=false;
        estadoPorIcono=false;lecturasSinIcono=0;lecturasIconoCandidato=0;
        pescaCombate=false;
        ultimoNombreVisual=Rectangle.Empty;especieNombreVisual=null;
        turnoVisualHasta=proximoDialogo=DateTime.MinValue;
    }
    int? EstadoDelRival(string chat,string rival){
        var patron=@"^\W*(?:i?(?:(?:el|la)\s+)|(?:the\s+)?wild\s+)?"+Regex.Escape(Normalizar(rival))+@"(?:\s+salvaje)?\s+";
        int? detectado=null;
        foreach(string linea in Normalizar(chat).Split('\n')){
            if(FinCombate.IsMatch(linea)||EsInicioSalvaje(linea)){detectado=null;continue;}
            string mensaje=Regex.Replace(linea,@"^\s*\[[^\]]+\]\s*","");
            var marca=Regex.Match(mensaje,patron);
            if(!marca.Success)continue;
            string accion=mensaje.Substring(marca.Index+marca.Length);
            if(Regex.IsMatch(accion,@"^(?:se (?:ha )?desperto|se ha despertado|ha despertado|se (?:ha )?descongelo|se ha descongelado|ya no (?:esta|sufre)|se (?:ha )?curado|woke up|thawed out|was cured)"))detectado=0;
            else if(Regex.IsMatch(accion,@"^(?:se (?:ha dormido|durmio|ha congelado|congelo)|esta (?:dormid|congelad)|sigue dormid|is fast asleep|fell asleep|is frozen|was frozen)"))detectado=1;
            else if(Regex.IsMatch(accion,@"^(?:sufre paralisis|(?:esta |ha sido |fue |se ha )(?:gravemente |malamente )?(?:paralizad|envenenad|quemad)|is paralyzed|was (?:badly )?poisoned|was burned)"))detectado=2;
        }
        return detectado;
    }
    async Task<string> LeerCabeceraRival(Rectangle area,Rectangle juego,Action<int?> icono){
        int margen=Math.Min(area.Left-juego.Left,area.Height);
        var amplia=new Rectangle(area.Left-margen,area.Top,area.Width+margen,area.Height);
        if(!juego.Contains(amplia)||panel.Visible&&panel.Bounds.IntersectsWith(amplia))return "";
        if(Lectura.RotuloTapado(amplia))return "";
        using(var imagen=CapturarArea(amplia)){
            if(imagen==null)return "";
            using(var recorte=imagen.Clone(new Rectangle(margen,0,area.Width,area.Height),imagen.PixelFormat)){
            return await Lectura.Texto(recorte,3,false,(lectura,sx,sy)=>{
                foreach(var linea in lectura.Lines){
                    string rival=RivalVisible(linea.Text);
                    if(rival==null)continue;
                    var palabra=linea.Words.FirstOrDefault(w=>Normalizar(w.Text.Trim('[',']','(',')'))==Normalizar(rival.Split(' ')[0]));
                    if(palabra==null)continue;
                    var limites=palabra.BoundingRect;
                    var nombre=new Rectangle(margen+(int)Math.Round(limites.X*sx),(int)Math.Round(limites.Y*sy),
                        (int)Math.Round(limites.Width*sx),(int)Math.Round(limites.Height*sy));
                    ultimoNombreVisual=nombre;
                    zonaNombreVisual=amplia;
                    especieNombreVisual=rival;
                    icono(EstadoVisual.Leer(imagen,nombre));
                    return;
                }
                if(rivalActivo!=null&&rivalActivo==especieNombreVisual&&zonaNombreVisual==amplia)
                    icono(EstadoVisual.Leer(imagen,ultimoNombreVisual));
            });
            }
        }
    }
    async Task<string> LeerNombreContrastado(Rectangle area,Rectangle juego,bool marcoOscuro=false){
        int margen=(area.Left-juego.Left)<juego.Width*.17?area.Width/9:area.Width/6;
        if(!marcoOscuro)area.Inflate(-margen,0);
        if(!juego.Contains(area)||panel.Visible&&panel.Bounds.IntersectsWith(area))return "";
        if(Lectura.RotuloTapado(area))return "";
        using(var imagen=CapturarArea(area)){
            if(imagen==null)return "";
            return await Lectura.TextoClaro(imagen,175);
        }
    }
    int iconoCandidato,lecturasIconoCandidato;
    void AplicarIcono(int? icono,bool leido){
        if(!leido)return;
        if(icono.HasValue){
            lecturasSinIcono=0;
            if(iconoCandidato!=icono.Value){iconoCandidato=icono.Value;lecturasIconoCandidato=0;}
            if(lecturasIconoCandidato<2)lecturasIconoCandidato++;
            if(lecturasIconoCandidato==2){
                estadoPorIcono=true;
                estado.SelectedIndex=icono.Value;
            }
        }else{
            lecturasIconoCandidato=0;
            if(estadoPorIcono&&++lecturasSinIcono>=2)estado.SelectedIndex=0;
        }
    }
    async Task<string> LeerChatCombate(Rectangle chat,Rectangle juego,bool contraste){
        if(!juego.Contains(chat)||panel.Visible&&panel.Bounds.IntersectsWith(chat))return "";
        using(var imagen=CapturarArea(chat)){
            if(!zonas.ContainsKey("turnos")){
                int borde=(int)(juego.Width*.146);
                int alto=Math.Min(imagen.Height,Math.Max(0,juego.Top+(int)(juego.Height*.746)-chat.Top));
                if(borde<imagen.Width&&alto>0)
                    using(var gr=Graphics.FromImage(imagen))gr.FillRectangle(Brushes.Black,borde,0,imagen.Width-borde,alto);
            }
            return await Lectura.Texto(imagen,2,contraste);
        }
    }
    bool SigueEnJuego(Rectangle juego,int version){
        return version==revision&&!IsDisposed&&ObtenerAreaJuego()==juego;
    }
    double? LeerBarra(Rectangle barra,bool calibrada){
        using(var imagen=CapturarArea(barra))
            return calibrada?Lectura.Salud(imagen):Lectura.SaludEnHUD(imagen);
    }
    bool CensoEstable(BarraRival[] vivos,Rectangle juego){
        int tolerancia=Math.Max(3,juego.Height/180);
        var puntos=vivos.Select(b=>b.Marco.Location).ToArray();
        var ahora=DateTime.UtcNow;
        bool coincide=ahora-horaCensoAnterior<=TimeSpan.FromMilliseconds(1100)&&
            puntos.Length>0&&puntos.Length==censoAnterior.Length&&
            puntos.All(p=>censoAnterior.Any(a=>Math.Abs(a.X-p.X)<=tolerancia&&Math.Abs(a.Y-p.Y)<=tolerancia));
        censoAnterior=puntos;horaCensoAnterior=ahora;
        return coincide;
    }
    void MostrarCenso(Rectangle juego,Rectangle banda,Rectangle menu,Rectangle chat,int vivos,bool confirmado){
        if(pvpConfirmado)MostrarCombateNoSalvaje();
        else if(safariCombate)MostrarSafari();
        else if(salvajeConfirmado&&rivalActivo!=null&&!combateMultiple&&maximoRivales<=1&&!recontarAlVolver&&vivos<=1){
            psEnPausa=true;
            RenderizarCaptura();
        }
        else{
            string tipo=maximoRivales>=4?"Horda ×5":maximoRivales==3?"Horda ×3":maximoRivales==2?"Combate múltiple":"Combate";
            string detalle=confirmado&&vivos>1?"Rivales en pie · "+vivos:"Recontando rivales";
            if(!panel.CombateProvisional(tipo,detalle,combateMultiple?"Captura disponible cuando quede uno.":"Verificando el rival y sus PS…",DateTime.UtcNow))return;
        }
        panel.Anclar(juego,banda,menu,chat);
    }
    async Task<string> LeerDialogoDeBatalla(Rectangle juego){
        var dialogo=AreaRelativa(juego,.148,.611,.65,.130);
        if(!juego.Contains(dialogo))return "";
        if(Lectura.RotuloTapado(dialogo)||panel.Visible&&panel.Bounds.IntersectsWith(dialogo))return "";
        using(var imagen=CapturarArea(dialogo)){
            var normal=await Lectura.Texto(imagen,2,false);
            if(EsCombateNoSalvaje(normal)||RivalDelAviso(normal)!=null||FinCombate.IsMatch(Normalizar(normal)))return normal;
            var alterno=await Lectura.TextoClaro(imagen,166);
            return EsCombateNoSalvaje(alterno)||RivalDelAviso(alterno)!=null||FinCombate.IsMatch(Normalizar(alterno))?alterno:normal;
        }
    }
    bool espectadorConfirmado;
    DateTime hastaEspectador, volverALeerPvP;
    static bool TieneVersusPvP(string texto){
        return Regex.IsMatch(Normalizar(texto),@"\b(?:vs|v5)\b");
    }
    static bool TieneMarcadorPvP(string cabecera,string contador){
        return TieneVersusPvP(cabecera)
            &&Regex.IsMatch(Normalizar(contador),@"\b(?:turno|turn)\b")
            &&Regex.IsMatch(Normalizar(contador),@"\b(?:tiempo|time)\s*[:.]?\s*\d{1,2}\s*[:.]\s*\d{2}\b");
    }
    static bool PuedeCerrarEspectador(string texto){
        return Regex.IsMatch(Normalizar(texto),@"\b(?:cerrar|close)\s*[.!]?\s*$");
    }
    async Task<int> LeerMarcadorPvP(Rectangle juego){
        var zonaContador=AreaRelativa(juego,.768,.118,.088,.065);
        string contador;
        using(var recorte=CapturarArea(zonaContador)){
            contador=await Lectura.TextoClaro(recorte,176);
        }
        bool marcadorCompleto=false;
        if(Regex.IsMatch(Normalizar(contador),@"\b(?:turno|turn)\b")){
            var zonaVs=AreaRelativa(juego,.32,.045,.38,.048);
            using(var recorte=CapturarArea(zonaVs)){
                marcadorCompleto=TieneMarcadorPvP(await Lectura.TextoClaro(recorte,175),contador);
            }
        }
        var zonaBoton=AreaRelativa(juego,.77,.69,.077,.054);
        using(var recorte=CapturarArea(zonaBoton)){
            var cerrar=await Lectura.TextoClaro(recorte,174);
            if(!PuedeCerrarEspectador(cerrar))return marcadorCompleto?1:0;
        }
        if(marcadorCompleto)return 2;
        var zonaVersus=AreaRelativa(juego,.475,.046,.052,.045);
        using(var recorte=CapturarArea(zonaVersus)){
            if(!TieneVersusPvP(await Lectura.TextoClaro(recorte,174)))return 0;
        }
        var zonaReloj=AreaRelativa(juego,.182,.046,.053,.045);
        using(var recorte=CapturarArea(zonaReloj)){
            var reloj=await Lectura.TextoClaro(recorte,174);
            return Regex.IsMatch(Normalizar(reloj),@"^\s*\d{1,2}\s*[:.]\s*[0-5]\d\s*$")?2:0;
        }
    }

    static bool EsTituloComercio(string texto){
        return Regex.IsMatch(Normalizar(texto??""),@"\b(?:servidor\s+de\s+comer[cg][i1l]o|global\s+trade\s+link)\b");
    }
    async Task<bool> VerComercioAbierto(Rectangle juego){
        var cabecera=AreaRelativa(juego,.06,.08,.62,.14);
        if(cabecera.IsEmpty)return false;
        if(Lectura.RotuloTapado(cabecera)||panel.Visible&&panel.Bounds.IntersectsWith(cabecera))return false;
        using(var imagen=CapturarArea(cabecera))return EsTituloComercio(await Lectura.Texto(imagen,2,false));
    }
    Rectangle marcoIndividualAnterior;
    DateTime vistaIndividual,proximoIntentoIndividual;
    Rectangle marcoIntentoIndividual;
    static bool EsMarcoIndividual(BarraRival rival,Rectangle juego,Rectangle banda){
        int x=banda.Left+rival.Marco.Left-juego.Left;
        int y=banda.Top+rival.Marco.Top-juego.Top;
        if(rival.TemaOscuro)
            return x>=juego.Width*.159&&x<=juego.Width*.204&&y>=juego.Height*.163&&y<=juego.Height*.191;
        // The light individual plate sits flush with the left edge of the
        // battle viewport. Horde plates are narrower or occupy other slots.
        return x>=juego.Width*.137&&x<=juego.Width*.173&&
            y>=juego.Height*.156&&y<=juego.Height*.200&&
            rival.Marco.Width>=juego.Width*.181&&rival.Marco.Width<=juego.Width*.216;
    }
    static Rectangle MarcoEnPantalla(BarraRival rival,Rectangle banda){
        var marco=rival.Marco;
        marco.Offset(banda.Location);
        return marco;
    }
    static bool CoincideMarcoIndividual(Rectangle actual,Rectangle anterior,Rectangle juego){
        return !anterior.IsEmpty&&Math.Abs(actual.X-anterior.X)<=juego.Width*.013&&
            Math.Abs(actual.Y-anterior.Y)<=juego.Height*.012&&Math.Abs(actual.Width-anterior.Width)<=juego.Width*.022;
    }
    async Task<string> LeerRivalEnPosicionIndividual(BarraRival[] vivos,Rectangle juego,Rectangle banda){
        foreach(var rival in vivos){
            int x=banda.Left+rival.Marco.Left-juego.Left;
            int y=banda.Top+rival.Marco.Top-juego.Top;
            if(!EsMarcoIndividual(rival,juego,banda))continue;
            int px=Math.Max(1,(int)Math.Round(juego.Height/1111.0*10));
            var rotulo=new Rectangle(juego.Left+x-px,juego.Top+y-px*4-1,
                (int)Math.Round(rival.Marco.Width*.7),Math.Max(16,(int)Math.Round(juego.Height*.022)));
            if(!rival.TemaOscuro){
                int alto=Math.Max(12,(int)(juego.Height*.042));
                rotulo=Rectangle.Intersect(juego,new Rectangle(juego.Left+x,juego.Top+y-alto,
                    rival.Marco.Width,Math.Max(8,alto-(int)(juego.Height*.012))));
            }
            if(!juego.Contains(rotulo)||Lectura.RotuloTapado(rotulo)||
                panel.Visible&&panel.Bounds.IntersectsWith(rotulo))continue;
            using(var imagen=CapturarArea(rotulo)){
                string texto=await Lectura.Texto(imagen,3);
                if(RivalVisible(texto,true)!=null)return texto;
                if(!rival.TemaOscuro){
                    texto=await Lectura.TextoClaro(imagen,175);
                    if(RivalVisible(texto,true)!=null)return texto;
                }
            }
        }
        return null;
    }
    async Task<bool> MostrarCombate(Rectangle juego,int version){
        var barra=AreaRelativa(juego,.178,.162,.143,.028);
        var rotulo=AreaRelativa(juego,.176,.132,.16,.033);
        var chat=AreaChat(juego);
        var menu=AreaRelativa(juego,.168,.622,.252,.114);
        var banda=AreaRelativa(juego,.12,.092,.76,.184);
        BarraRival[] marcos;
        using(var imagen=CapturarArea(banda))marcos=BarrasRivales.Leer(imagen,juego.Width,juego.Height);
        bool tapado=Lectura.ZonaDeRivalesTapada(juego)||(panel.Visible&&panel.Bounds.IntersectsWith(banda));
        if(tapado)
            marcos=marcos.Where(b=>!Lectura.MarcoDeRivalTapado(MarcoEnPantalla(b,banda))&&(!panel.Visible||!panel.Bounds.IntersectsWith(MarcoEnPantalla(b,banda)))).ToArray();
        if(!SigueEnJuego(juego,version))return true;
        var vivos=marcos.Where(b=>b.PS>0).ToArray();
        if(vivos.Length>0||maximoRivales>1||rivalActivo!=null||pvpConfirmado){
            bool comercio=await VerComercioAbierto(juego);
            if(!SigueEnJuego(juego,version))return true;
            if(comercio){LimpiarCombate();return false;}
        }
        var instantePvP=DateTime.UtcNow;
        if((espectadorConfirmado||vivos.Length>0)&&instantePvP>=volverALeerPvP
            &&(!salvajeConfirmado||capturaVisual||espectadorConfirmado)){
            volverALeerPvP=instantePvP.AddMilliseconds(250);
            int modo=await LeerMarcadorPvP(juego);
            if(!SigueEnJuego(juego,version))return true;
            if(modo==2){
                if(!espectadorConfirmado)LimpiarCombate();
                espectadorConfirmado=true;hastaEspectador=DateTime.UtcNow.AddMilliseconds(900);
                panel.Hide();return true;
            }
            if(modo==1&&!espectadorConfirmado){
                if(!pvpConfirmado||combateEntrenador)LimpiarCombate();
                pvpConfirmado=true;combateEntrenador=false;valido=false;
                vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
                MostrarCombateNoSalvaje();panel.Anclar(juego,banda,menu,chat);return true;
            }
        }
        if(espectadorConfirmado){
            if(DateTime.UtcNow<hastaEspectador){panel.Hide();return true;}
            espectadorConfirmado=false;LimpiarCombate();
        }
        if(!pvpConfirmado&&(vivos.Length>0||rivalActivo!=null)&&!safariCombate&&DateTime.UtcNow>=proximoSafari){
            proximoSafari=DateTime.UtcNow.AddMilliseconds(850);
            await LeerSafari(juego,version);
            if(!SigueEnJuego(juego,version))return true;
        }
        string dialogoInicial="";
        if(rivalActivo!=null&&salvajeConfirmado&&DateTime.UtcNow>=proximoDialogo){
            proximoDialogo=DateTime.UtcNow.AddMilliseconds(650);
            dialogoInicial=await LeerDialogoDeBatalla(juego);
            if(!SigueEnJuego(juego,version))return true;
            if(FinCombate.IsMatch(Normalizar(dialogoInicial))||safariCombate&&Regex.IsMatch(Normalizar(dialogoInicial),@"\b(?:ha huido|salvaje huyo|fled from battle|ran away)\b")){LimpiarCombate();return false;}
        }
        if(!pvpConfirmado&&(!salvajeConfirmado||capturaVisual)&&vivos.Length>0&&DateTime.UtcNow>=proximoDialogo){
            proximoDialogo=DateTime.UtcNow.AddMilliseconds(550);
            dialogoInicial=await LeerDialogoDeBatalla(juego);
            if(!SigueEnJuego(juego,version))return true;
            if(EsCombateNoSalvaje(dialogoInicial)){
                pvpConfirmado=true;salvajeConfirmado=false;combateEntrenador=!EsPvP(dialogoInicial);
                vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
                MostrarCombateNoSalvaje();panel.Anclar(juego,banda,menu,chat);return true;
            }
        }
        // A previously confirmed horde stays in the census. A left-side bar
        // alone is not permission to replace its headcount with one.
        var candidatosIndividuales=vivos.Where(b=>EsMarcoIndividual(b,juego,banda)&&
            vivos.Length==1&&maximoRivales<=1&&!combateMultiple).ToArray();
        var candidatoIndividual=candidatosIndividuales.FirstOrDefault();
        var marcoIndividual=candidatoIndividual==null?Rectangle.Empty:MarcoEnPantalla(candidatoIndividual,banda);
        var ahoraIndividual=DateTime.UtcNow;
        bool mismoIndividual=candidatoIndividual!=null&&salvajeConfirmado&&rivalActivo!=null&&
            ahoraIndividual-vistaIndividual<TimeSpan.FromSeconds(3)&&
            CoincideMarcoIndividual(marcoIndividual,marcoIndividualAnterior,juego);
        string rivalIndividual=mismoIndividual?rivalActivo:null;
        string cabeceraIndividual="";
        if(candidatoIndividual==null){
            marcoIntentoIndividual=Rectangle.Empty;
            proximoIntentoIndividual=DateTime.MinValue;
        }else if(!mismoIndividual&&!pvpConfirmado&&
            (ahoraIndividual>=proximoIntentoIndividual||!CoincideMarcoIndividual(marcoIndividual,marcoIntentoIndividual,juego))){
            // Keep the normal asynchronous frame cadence. If OCR missed this
            // plate, try it again shortly without restarting or busy-waiting.
            marcoIntentoIndividual=marcoIndividual;
            cabeceraIndividual=await LeerRivalEnPosicionIndividual(candidatosIndividuales,juego,banda)??"";
            rivalIndividual=RivalVisible(cabeceraIndividual,true);
            if(!SigueEnJuego(juego,version))return true;
            proximoIntentoIndividual=DateTime.UtcNow.AddMilliseconds(380);
        }
        if(rivalIndividual!=null&&candidatoIndividual!=null){
            vivos=new[]{candidatoIndividual};
            maximoRivales=1;recontarAlVolver=false;tapado=false;
            if(!mismoIndividual){marcoIndividualAnterior=marcoIndividual;vistaIndividual=DateTime.UtcNow;}
        }else if(candidatoIndividual!=null&&vivos.Length==1&&!combateMultiple&&!recontarAlVolver){
            marcoIndividualAnterior=marcoIndividual;vistaIndividual=DateTime.UtcNow;
        }
        maximoRivales=Math.Max(maximoRivales,vivos.Length);
        bool estable=!tapado&&vivos.Length>0&&CensoEstable(vivos,juego);
        if(recontarAlVolver&&estable)recontarAlVolver=false;
        combateMultiple=maximoRivales>1;
        if((combateMultiple||recontarAlVolver||tapado)&&vivos.Length>0&&(vivos.Length!=1||!estable)){
            vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
            MostrarCenso(juego,banda,menu,chat,vivos.Length,!tapado);
            if(pvpConfirmado)return true;
            if(DateTime.UtcNow>=proximaLecturaChat){
                proximaLecturaChat=DateTime.UtcNow.AddMilliseconds(700);
                string texto=await LeerChatCombate(chat,juego,false);
                if(SigueEnJuego(juego,version)&&EsCombateNoSalvaje(texto)){
                    pvpConfirmado=true;
                    combateEntrenador=!EsPvP(texto);
                    MostrarCombateNoSalvaje();
                    panel.Anclar(juego,banda,menu,chat);
                }
            }
            return true;
        }
        bool hudDesplazado=vivos.Length==1&&(!vivos[0].TemaOscuro||combateMultiple||banda.Left+vivos[0].Marco.Left>juego.Left+juego.Width*.225);
        if(hudDesplazado){
            var marco=vivos[0].Marco;
            int alto=Math.Max(12,(int)(juego.Height*.042));
            rotulo=Rectangle.Intersect(juego,new Rectangle(banda.Left+marco.Left,
                banda.Top+marco.Top-alto,marco.Width,Math.Max(8,alto-(int)(juego.Height*.012))));
        }
        Rectangle calibrada;
        bool hayBarraMarcada=zonas.TryGetValue("ps",out calibrada)&&juego.Contains(calibrada);
        Rectangle rotuloMarcado;
        bool hayNombreMarcado=zonas.TryGetValue("nombre",out rotuloMarcado)&&juego.Contains(rotuloMarcado);


        double? salud;
        bool marcoPS,marcoOscuro=false;
        if(hudDesplazado){marcoPS=true;salud=vivos[0].PS;}
        else using(var imagen=CapturarArea(barra)){
            int fila=Lectura.FilaDeBarra(imagen);
            marcoPS=fila>=0;
            salud=Lectura.SaludEnHUD(imagen,fila);
            if(!marcoPS||!salud.HasValue){
                double? oscuro=Lectura.SaludEnMarcoOscuro(imagen);
                if(oscuro.HasValue){marcoPS=marcoOscuro=true;salud=oscuro;}
            }
        }
        if(!hudDesplazado&&!marcoOscuro&&(!marcoPS||!salud.HasValue)){
            var busqueda=AreaRelativa(juego,.178,.125,.143,.13);
            if(!panel.Visible||!panel.Bounds.IntersectsWith(busqueda)){
                int fila;
                double? oscuro;
                using(var imagen=CapturarArea(busqueda))oscuro=Lectura.BuscarMarcoOscuro(imagen,out fila);
                if(oscuro.HasValue){
                    int relleno=busqueda.Top+fila;
                    int alto=Math.Max(16,barra.Width*36/274);
                    int margen=Math.Max(2,barra.Width*5/274);
                    rotulo=new Rectangle(rotulo.Left,relleno-margen-alto,rotulo.Width,alto);
                    barra=new Rectangle(barra.Left,relleno-margen,barra.Width,barra.Height);
                    marcoPS=marcoOscuro=true;
                    salud=oscuro;
                }
            }
        }
        if(!salud.HasValue&&vivos.Length==1){marcoPS=true;salud=vivos[0].PS;}
        if(!salud.HasValue&&hayBarraMarcada&&!panel.Bounds.IntersectsWith(calibrada))
            salud=LeerBarra(calibrada,true);
        int? icono=null;
        bool iconoLeido=false;
        string cabecera=salud.HasValue||marcoPS?await LeerCabeceraRival(rotulo,juego,valor=>{icono=valor;iconoLeido=true;}):"";
        if(!SigueEnJuego(juego,version))return true;
        string rivalHud=RivalVisible(cabecera,marcoOscuro||!marcoPS&&salud.HasValue)??rivalIndividual;
        if(rivalHud==null&&(hudDesplazado||salud.HasValue)){
            cabecera=await LeerNombreContrastado(rotulo,juego,!hudDesplazado);
            if(!SigueEnJuego(juego,version))return true;
            rivalHud=RivalVisible(cabecera,true);
        }
        if(rivalHud==rivalIndividual&&!string.IsNullOrEmpty(cabeceraIndividual)&&
            (RivalVisible(cabecera,true)==null||AlfaEnTexto(cabeceraIndividual,rivalIndividual)))cabecera=cabeceraIndividual;
        if(rivalHud==null&&marcoOscuro){
            var estrecha=new Rectangle(rotulo.Left+1,rotulo.Top+rotulo.Height*2/9,
                Math.Max(12,(int)(rotulo.Width*.62)),Math.Max(8,(int)(rotulo.Height*.70)));
            foreach(int ajuste in new[]{0,1}){
                var recorte=estrecha;recorte.Offset(0,ajuste);recorte.Height-=ajuste;
                if(Lectura.RotuloTapado(recorte)||panel.Bounds.IntersectsWith(recorte))break;
                using(var imagen=CapturarArea(recorte)){
                    foreach(int umbral in new[]{195,175}){
                        string alterno=await Lectura.TextoClaro(imagen,umbral);
                        if(!SigueEnJuego(juego,version))return true;
                        rivalHud=RivalVisible(alterno,true);
                        if(rivalHud!=null){cabecera=alterno;break;}
                    }
                }
                if(rivalHud!=null)break;
            }
        }
        if(rivalHud==null&&marcoOscuro){
            var sinNivel=Regex.Match(Normalizar(UnirNivelOcr(cabecera)),@"^\s*([^\d]+?)\s+(\d{1,3})\b");
            string exacto;
            int nivel;
            if(sinNivel.Success&&int.TryParse(sinNivel.Groups[2].Value,out nivel)&&nivel>=1&&nivel<=100
                &&nombresCombate.TryGetValue(Regex.Replace(sinNivel.Groups[1].Value,@"[^\p{L} .’'♂♀-]","").Trim(),out exacto)){
                rivalHud=exacto;cabecera=exacto+" Nv. "+nivel;
            }
        }
        bool individualOscuro=marcoOscuro&&!tapado&&!combateMultiple&&(rivalHud!=null||salvajeConfirmado&&rivalActivo!=null);
        if(individualOscuro&&recontarAlVolver)
            recontarAlVolver=!CensoEstable(new[]{new BarraRival(new Rectangle(barra.X-banda.X,barra.Y-banda.Y,barra.Width,1),salud.Value)},juego);
        if(rivalHud==null&&salud.HasValue&&hayNombreMarcado){
            string alterno=await LeerArea(rotuloMarcado,juego,3);
            if(!SigueEnJuego(juego,version))return true;
            rivalHud=RivalVisible(alterno);
            string encontrado;
            if(rivalHud==null&&nombresCombate.TryGetValue(Normalizar(alterno.Trim()),out encontrado))rivalHud=encontrado;
        }
        bool barraSinNombre=marcoPS&&salud.HasValue&&rivalHud==null&&vivos.Length==0;
        if(!barraSinNombre)posibleBarraSinNombreDesde=DateTime.MinValue;
        else if(posibleBarraSinNombreDesde==DateTime.MinValue)posibleBarraSinNombreDesde=DateTime.UtcNow;
        bool batallaVisible=rivalHud!=null||vivos.Length>0||barraSinNombre&&
            (rivalActivo!=null||DateTime.UtcNow-posibleBarraSinNombreDesde<TimeSpan.FromSeconds(1));
        if(rivalHud==null&&marcoPS&&rivalActivo!=null)AplicarIcono(icono,iconoLeido);
        string textoMenu=dialogoInicial;
        if(!batallaVisible&&DateTime.UtcNow>=proximoAviso){
            proximoAviso=DateTime.UtcNow.AddMilliseconds(360);
            var dialogoAncho=AreaRelativa(juego,.157,.615,.59,.127);
            textoMenu=await LeerArea(dialogoAncho,juego,2);
            if(!SigueEnJuego(juego,version))return true;
            batallaVisible=Regex.IsMatch(Normalizar(textoMenu),@"\b(?:mochila|lucha|huida|selecciona un movimiento|usar un objeto|choose a move|fight|bag|run away)\b")||
                RivalDelAviso(textoMenu)!=null||EsCombateNoSalvaje(textoMenu);
            if(batallaVisible&&!safariCombate&&!pvpConfirmado&&vivos.Length==0&&DateTime.UtcNow>=proximoSafari){
                proximoSafari=DateTime.UtcNow.AddMilliseconds(850);
                await LeerSafari(juego,version);
                if(!SigueEnJuego(juego,version))return true;
            }

        }
        if(!batallaVisible){
            if(DateTime.UtcNow<vigenciaCombate){
                if(combateMultiple||recontarAlVolver)MostrarCenso(juego,banda,menu,chat,0,false);
                else if(rivalActivo!=null&&salvajeConfirmado&&!pvpConfirmado){
                    psEnPausa=true;
                    RenderizarCaptura();
                }
                return true;
            }
            if(rivalActivo!=null||salvajeConfirmado||pvpConfirmado||combateMultiple||recontarAlVolver||safariCombate)LimpiarCombate();
            return false;
        }
        if((recontarAlVolver||combateMultiple||tapado&&rivalActivo==null)
            &&(!estable||vivos.Length!=1)&&!(individualOscuro&&!recontarAlVolver)
            &&!(marcoPS&&rivalHud!=null&&!combateMultiple&&!recontarAlVolver)){
            vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
            MostrarCenso(juego,banda,menu,chat,vivos.Length,!tapado);
            return true;
        }

        if(!barraSinNombre||rivalActivo!=null)vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
        if(DateTime.UtcNow>=proximaLecturaChat){
            proximaLecturaChat=DateTime.UtcNow.AddMilliseconds(340);
            string normal=await LeerChatCombate(chat,juego,false);
            if(!SigueEnJuego(juego,version))return true;
            if(RivalDelChat(normal)!=null&&TurnoChat(normal)>0)chatVerificado=normal;
            else{
                string contraste=await LeerChatCombate(chat,juego,true);
                if(!SigueEnJuego(juego,version))return true;
                chatVerificado=new[]{normal,contraste}.OrderByDescending(t=>(RivalDelChat(t)!=null?3:0)+(TurnoChat(t)>0?1:0)).First();
                if(chatVerificado!=normal&&rivalActivo!=null&&EstadoDelRival(normal,rivalActivo).HasValue)
                    chatVerificado+="\n"+normal;
            }
            if(EsCombateNoSalvaje(normal)&&RivalDelAviso(textoMenu)==null)textoMenu=normal;
        }
        if(!pvpConfirmado&&(!salvajeConfirmado||capturaVisual||turnoDetectado==0)&&textoMenu.Length==0&&DateTime.UtcNow>=proximoDialogo){
            proximoDialogo=DateTime.UtcNow.AddMilliseconds(480);
            textoMenu=await LeerDialogoDeBatalla(juego);
            if(!SigueEnJuego(juego,version))return true;
        }
        if(safariCombate&&rivalHud==null&&vivos.Length<=1){
            rivalHud=await LeerNombreSafari(juego);
            if(!SigueEnJuego(juego,version))return true;
            if(rivalHud!=null&&!salud.HasValue){salud=100;marcoPS=true;}
        }
        var aparece=RivalDelAviso(textoMenu);
        var encuentro=aparece??RivalDelChat(textoMenu)??RivalDelChat(chatVerificado);
        bool introduccion=aparece!=null;
        int turnoLeido=Math.Max(TurnoChat(chatVerificado),TurnoChat(textoMenu));
        bool anuncioNoSalvaje=EsCombateNoSalvaje(textoMenu)||!introduccion&&EsCombateNoSalvaje(chatVerificado);
        if((pvpConfirmado&&!introduccion)||anuncioNoSalvaje){
            if(anuncioNoSalvaje)combateEntrenador=!EsPvP(textoMenu)&&!EsPvP(chatVerificado);
            pvpConfirmado=true;salvajeConfirmado=false;
            MostrarCombateNoSalvaje();panel.Anclar(juego,barra,rotulo,menu,chat);return true;
        }
        if(introduccion&&rivalHud!=null&&rivalHud!=aparece){
            rivalHud=null;
            salud=null;
            cabecera="";
        }
        if(rivalHud!=null&&salud.HasValue&&(marcoPS||vivos.Length==1)){
            bool rivalNuevo=rivalActivo==null;
            ActivarRival(rivalHud,salud.Value);
            AplicarIcono(icono,iconoLeido);
            var ahora=DateTime.UtcNow;
            if(rivalNuevo&&!combateMultiple&&salud.Value>=98&&ahora-ultimaExploracion<=TimeSpan.FromSeconds(3))
                turnoVisualHasta=ahora.AddSeconds(15);
            capturaVisual=capturaVisual||!salvajeConfirmado;
            salvajeConfirmado=true;
        }
        string rival=introduccion?aparece:rivalHud??rivalActivo??encuentro;
        bool confirmado=encuentro!=null&&encuentro==rival||salvajeConfirmado&&rivalActivo==rival;
        if(rival==null||!confirmado||!salud.HasValue&&!introduccion&&rivalActivo!=rival){
            if(safariCombate)MostrarSafari();
            else if(!panel.CombateProvisional(rival??"Combate","","Leyendo rival y PS.",DateTime.UtcNow))return true;
            panel.Anclar(juego,barra,rotulo,menu,chat);
            return true;
        }

        if(rivalHud==null&&combateMultiple&&vivos.Length==1&&rivalActivo!=null){
            MostrarCenso(juego,banda,menu,chat,1,false);
            return true;
        }
        psEnPausa=!salud.HasValue&&!introduccion;
        ActivarRival(rival,salud??(introduccion?100:(double)hp.Value));
        if(salud.HasValue&&salud.Value<98)turnoVisualHasta=DateTime.MinValue;
        salvajeConfirmado=true;
        vigenciaCombate=DateTime.UtcNow.AddSeconds(3);
        if(encuentro==rival)capturaVisual=false;
        alfaEnCombate=alfaEnCombate||AlfaEnTexto(cabecera,rival)||AlfaEnTexto(textoMenu,rival)||AlfaEnTexto(dialogoInicial,rival)||
            AlfaEnInicioDeChat(chatVerificado,rival);
        if(alfaEnCombate)Actualizar();
        pvpConfirmado=combateEntrenador=false;
        if(turnoLeido>0&&!introduccion){
            turnoDetectado=Math.Max(turnoLeido,turnoDetectado);
            turno.Value=Math.Min(turno.Maximum,turnoDetectado);
        }
        if(introduccion&&turnoDetectado==0)turnoVisualHasta=DateTime.UtcNow.AddSeconds(15);
        else if(Regex.IsMatch(Normalizar(textoMenu),@"\b(?:ha usado|has usado|used|se debilito|fainted|ha lanzado|broke free|se escapo|ha escapado)\b"))
            turnoVisualHasta=DateTime.MinValue;
        var condicion=introduccion?(int?)null:EstadoDelRival(chatVerificado,rival);
        if(!estadoPorIcono&&condicion.HasValue)estado.SelectedIndex=condicion.Value;
        ActualizarNivelRival(cabecera);
        RegionPorRival(rival,nivelRival);
        RenderizarCaptura();
        panel.Anclar(juego,banda,barra,rotulo,menu,chat);
        return true;
    }
    static string UnirNivelOcr(string cabecera){
        return Regex.Replace(cabecera, @"(?<=[0-9])\s*['’´•]\s*(?=[0-9])", "");
    }
    void ActualizarNivelRival(string cabecera){
        if(nivelRival!=0)return;
        var nivel=Regex.Match(UnirNivelOcr(cabecera),@"(?:N\s*v|Niv|L\s*v|Nivel)[\s\p{P}\p{S}\p{C}]{0,9}([0-9]{1,3})",RegexOptions.IgnoreCase);
        int leido;
        if(nivel.Success&&int.TryParse(nivel.Groups[1].Value,out leido)&&leido>=1&&leido<=100)nivelRival=leido;
    }
    const string MensajeCapturaAlfa="No hay porcentaje confirmado durante los Alfas.";
    void RenderizarCaptura(){
        if(pvpConfirmado){MostrarCombateNoSalvaje();return;}
        if(!salvajeConfirmado){
            panel.CombateProvisional("Combate","","Verificando el encuentro.",DateTime.UtcNow);
            return;
        }
        if(safariCombate){MostrarSafari();return;}
        if(alfaEnCombate){
            panel.Datos(rivalActivo+" Alfa",hp.Value+"% PS",new string[0][],MensajeCapturaAlfa,true);
            return;
        }
        bool estimado=turnoDetectado==0&&DateTime.UtcNow<turnoVisualHasta;
        int numTurno=turnoDetectado>0?turnoDetectado:estimado?1:0;
        var filas=tasas.ContainsKey(rivalActivo)?Probabilidades(numTurno,true):new string[0][];
        panel.Datos(rivalActivo,hp.Value+"% PS"+
            (numTurno>0?" · Turno "+numTurno+(estimado?" estimado":""):"")+(estado.SelectedIndex==1?" · Sueño / hielo":estado.SelectedIndex==2?" · Estado alterado":"")+(psEnPausa?" · Últimos PS":"")+
            (capturaVisual?" · Estimación visual":""),filas,"Tasa base sin verificar",true);
        if(filas.Length>0)panel.RiesgosCaptura(rivalActivo,nivelRival);
    }
    bool? TipoDeMalla(string especie){
        bool aplica;
        return tiposMalla.TryGetValue(especie,out aplica)?(bool?)aplica:null;
    }
    string[][] Probabilidades(int numTurno,bool vistaCombate=false){
        if(alfaEnCombate)return new string[0][];
        double status=estado.SelectedIndex==1?2:estado.SelectedIndex==2?1.5:1;
        var nombres=new[]{"Poké Ball","Super Ball","Ultra Ball","Veloz Ball","Turno Ball","Ocaso Ball",
            "Honor Ball","Sana Ball","Lujo Ball","Nido Ball","Malla Ball","Buceo Ball",
            "Acopio Ball","Ensueño Ball","Amor Ball","Cebo Ball","Luna Ball","Peso Ball","Nivel Ball","Rapid Ball","Safari Ball","Gloria Ball","Amiga Ball"};
        bool enCombate=rivalActivo!=null;
        int entorno=entornoCaptura.SelectedIndex;
        bool pescando=entorno==3||entorno==0&&enCombate&&pescaCombate;
        bool enAgua=pescando||entorno==2||entorno==0&&enCombate&&
            (lecturaZona.Ciudad??"").StartsWith("Bajo el agua",StringComparison.Ordinal);
        bool esNoche=noche.Checked||enCombate&&(lecturaZona.Hora==7||EsSubterraneo(lecturaZona.Ciudad));
        bool? aplicaMalla=TipoDeMalla(enCombate?rivalActivo:especie.Text);
        double?[] factores={1,1.5,2,numTurno==1?5:1,Math.Min(4,1+0.3*(numTurno-1)),esNoche?2.5:1,
            1,1,1,nivelRival>0?(double?)Math.Min(4,Math.Max(1,7-.2*(nivelRival-1))):null,
            aplicaMalla.HasValue?(double?)(aplicaMalla.Value?3.5:1):null,
            enAgua?3.5:1,
            null,null,null,pescando?(double?)4:entorno>0?1:(double?)null,null,null,null,null,null,1,null};
        var bolas=nombres.Select((nombre,i)=>{
            bool velozSinTurno=numTurno==0&&i==3;
            bool faltaTurno=numTurno==0&&i==4;
            bool safari=nombre=="Safari Ball";
            double? valor=faltaTurno||safari?(double?)null:
                Chance((double)hp.Value,(double)tasa.Value,factores[i]??1,status);
            string condicional=velozSinTurno?"T1 "+Chance((double)hp.Value,(double)tasa.Value,5,status).ToString("0.#")+"% · Luego "+valor.Value.ToString("0.#")+"%":null;
            return new{Nombre=nombre,Valor=valor,Base=!factores[i].HasValue,Mensaje=safari?"Solo Safari":"Turno pendiente",Condicional=condicional};
        });
        if(vistaCombate)bolas=bolas.OrderByDescending(b=>b.Valor.GetValueOrDefault(-1));
        return bolas.Select(b=>new[]{b.Nombre,b.Condicional??(b.Valor.HasValue?b.Valor.Value.ToString("0.0")+" %"+(b.Base?" · base":""):b.Mensaje)}).ToArray();
    }
}
