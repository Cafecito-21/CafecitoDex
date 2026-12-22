using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;

internal sealed partial class PanelJuego : Form {
    internal static readonly string[] Temas={"Rastreador","Bosque","Medianoche","Ciruela","Café tostado"};
    internal static readonly Color[] Fondos={Color.FromArgb(24,24,34),Color.FromArgb(23,38,31),Color.FromArgb(22,31,48),Color.FromArgb(40,28,42),Color.FromArgb(37,30,26)};
    internal static Color Tinta(int indice){return new[]{Color.FromArgb(202,198,225),Color.PaleGreen,Color.LightSteelBlue,Color.Plum,Color.Wheat}[indice];}
    readonly Font nombreEvento=new Font("Segoe UI",12,FontStyle.Bold);
    readonly Font tituloCorto=new Font("Segoe UI",11,FontStyle.Bold);
    readonly Font engranaje=new Font("Segoe UI Symbol",12);
    readonly Font titulo=new Font("Segoe UI",15,FontStyle.Bold), letra=new Font("Segoe UI",9), marca=new Font("Segoe UI",8,FontStyle.Bold);
    readonly IconosPokemon iconos=new IconosPokemon();
    readonly Timer relojSprites=new Timer {Interval=200};
    int faseSprites;
    void AnimarRutas(){
        if(!Visible||captura||compacto||tipoAbierto.HasValue||EstadoCompacto)return;
        if(modoEvs?listaEvs.Length==0:filas.Length==0)return;
        faseSprites=(faseSprites+1)%120;
        Invalidate(new Rectangle(10,modoEvs?InicioEvs:81,44,Math.Max(1,Height-(modoEvs?InicioEvs:81)-22)));
    }
    void DibujarPokemonRuta(Graphics g,string nombre,Rectangle cuadro){
        bool animado;
        var sprite=iconos.CuadroRuta(nombre,faseSprites+nombre.Length,out animado);
        if(sprite==null)return;
        if(!animado){
            int[] subida={0,0,1,2,2,1};
            cuadro.Offset(0,-subida[(faseSprites+nombre.Length)%subida.Length]);
        }
        DibujarSprite(g,sprite,cuadro);
    }
    internal bool PruebaSpritesRuta(){
        bool modDisponible=System.IO.File.Exists(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PokeMMO","data","mods","Pokemon Icon Expansion.mod"));
        foreach(string nombre in new[]{"Marill","Basculin","Stunfisk","Delibird"}){
            bool animado;
            var primero=iconos.CuadroRuta(nombre,0,out animado);
            var segundo=iconos.CuadroRuta(nombre,1,out animado);
            if(primero==null||segundo==null||(modDisponible&&!animado)||(animado&&ReferenceEquals(primero,segundo)))return false;
        }
        return true;
    }
    readonly IconosBalls iconosBalls=new IconosBalls();
    internal int CargarSpritesBalls(string raiz){int n=iconosBalls.Cargar(raiz);Invalidate();return n;}
    internal int CargarSpritesOriginales(string preferida){int cuantos=iconosBalls.BuscarRomLocal(preferida);Invalidate();return cuantos;}
    internal void CancelarIconosWeb(){iconosBalls.CancelarDescargas();}
    internal async void CargarIconosEncuentros(bool web){
        var carga=iconosBalls.CargarObjetos(web);
        Invalidate();
        await carga;
        if(!IsDisposed)Invalidate();
    }
    const int AltoFila=39;
    int tema,indice,filasPagina=9;
    bool arrastraBarra; bool compacto,arrastrando;
    bool captura, hordasPrimero, senueloActivo;
    Point origen, inicio; Rectangle marco;
    double fx, fy=.30;
    internal void PosicionInicial(){fx=0;fy=.30;}
    Rectangle[] zonasProtegidas=new Rectangle[0];
    AparicionActiva[] apariciones=new AparicionActiva[0];
    DateTime horaAvisos;
    ClaseAviso? tipoAbierto;
    int indiceAparicion;
    bool arrastraHistorial;
    const int AltoEvento=130, AltoMovimiento=29, AltoDetalle=179;
    AparicionActiva detalleEvento;
    int indiceMovimiento;
    string[] Repertorio(AparicionActiva evento){
        if(evento==null)return new string[0];
        var aviso=evento.Aviso;
        if(aviso.Ataques.Length>0)
            return aviso.Ataques.Where(a=>ClaseRiesgo(a,aviso.Especie)!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return RiesgosPorNivel(aviso.Especie,0);
    }
    static readonly HashSet<string> Retroceso=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "Derribo","Doble Filo","Sumisión","Placaje Eléctrico","Envite Ígneo","Pájaro Osado",
        "Mazazo","Testarazo","Voltio Cruel","Patada Salto","Patada Salto Alta"
    };
    static readonly HashSet<string> Sacrificio=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "Autodestrucción","Explosión","Legado","Deseo Cura","Danza Lunar","Sacrificio"
    };
    string ClaseRiesgo(string ataque,string especie){
        if(Retroceso.Contains(ataque))return ataque.StartsWith("Patada ",StringComparison.OrdinalIgnoreCase)?"Daño si falla":"Retroceso";
        if(Sacrificio.Contains(ataque))return "Se debilita al usarlo";
        if(string.Equals(ataque,"Canto Mortal",StringComparison.OrdinalIgnoreCase))return "Se debilita tras 3 turnos";
        if(string.Equals(ataque,"Maldición",StringComparison.OrdinalIgnoreCase)&&fantasmas.Contains(especie))return "Pierde la mitad de sus PS máximos";
        return null;
    }
    string[] RiesgosPorNivel(string especie,int nivel){
        string riesgos;
        if(!movimientos.TryGetValue(especie,out riesgos))return new string[0];
        var lista=new List<string>();
        foreach(string fila in riesgos.Split('·')){
            var partes=fila.Trim().Split(new[]{" nv. "},StringSplitOptions.None);
            int desde;
            if(partes.Length==2&&int.TryParse(partes[1],out desde)&&(nivel<=0||desde<=nivel)&&ClaseRiesgo(partes[0],especie)!=null)
                lista.Add(fila.Trim());
        }
        return lista.ToArray();
    }
    readonly HashSet<string> fantasmas=CargarFantasmas();
    static HashSet<string> CargarFantasmas(){
        string ruta=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pokemon-fantasma.tsv");
        return new HashSet<string>(File.Exists(ruta)?File.ReadLines(ruta):new string[0],StringComparer.OrdinalIgnoreCase);
    }
    string[] riesgosCaptura=new string[0];
    int altoRiesgos;
    internal void RiesgosCaptura(string especie,int nivel){
        var nuevos=nivel>0?RiesgosPorNivel(especie,nivel):new string[0];
        if(!riesgosCaptura.SequenceEqual(nuevos)){riesgosCaptura=nuevos;Invalidate();}
    }
    string DescribirRiesgo(string riesgo,string especie){
        string ataque=riesgo.Split(new[]{" nv. "},StringSplitOptions.None)[0];
        string motivo=ClaseRiesgo(ataque,especie);
        return riesgo+(motivo==null?"":" · "+motivo);
    }
    int altoDisponible;
    int CupoMovimientos {get{return Math.Max(1,Math.Min(10,(altoDisponible-67-AltoDetalle)/AltoMovimiento));}}
    int MaxMovimientos {get{return Math.Max(0,Repertorio(detalleEvento).Length-CupoMovimientos);}}
    int MaxDesplazamiento {get{return detalleEvento==null?MaxHistorial:MaxMovimientos;}}
    int IndiceDesplazamiento {get{return detalleEvento==null?indiceAparicion:indiceMovimiento;}}
    readonly Dictionary<string,string> movimientos=CargarMovimientos();
    static Dictionary<string,string> CargarMovimientos(){
        var resultado=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var ruta=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"movimientos-riesgo.tsv");
        if(File.Exists(ruta))foreach(var linea in File.ReadLines(ruta)){
            var columnas=linea.Split('\t');
            if(columnas.Length==2)resultado[columnas[0]]=columnas[1];
        }
        return resultado;
    }
    bool EstaVigente(AparicionActiva a){return a.Inicio<=horaAvisos&&a.Fin>horaAvisos;}
    AparicionActiva[] EventosVisibles {get{
        if(!tipoAbierto.HasValue)return new AparicionActiva[0];
        var lista=apariciones.Where(x=>x.Aviso.Clase==tipoAbierto.Value&&(!x.Aviso.Alfa||x.Aviso.Especie.Length>0||x.Fin>horaAvisos));
        if(tipoAbierto==ClaseAviso.Alfa)return lista.OrderByDescending(x=>x.Fin>horaAvisos).ThenByDescending(x=>x.Inicio).Take(1).ToArray();
        return lista.Where(x=>x.Inicio<=horaAvisos).OrderByDescending(EstaVigente).ThenByDescending(x=>x.Inicio).ToArray();
    }}
    int CupoEventos {get{return Math.Max(1,Math.Min(3,(altoDisponible-67-AltoAgenda)/AltoEvento));}}
    int MaxHistorial {get{return Math.Max(0,EventosVisibles.Length-CupoEventos);}}
    int AltoAgenda {get{return tipoAbierto==ClaseAviso.Alfa?67:0;}}
    int InicioHistorial {get{return detalleEvento!=null?37+AltoDetalle:37+AltoAgenda;}}
    Rectangle PistaHistorial {get{return new Rectangle(Width-15,InicioHistorial,8,Math.Max(1,Height-InicioHistorial-24));}}
    void MoverHistorial(int delta){
        int nuevo=Math.Max(0,Math.Min(MaxDesplazamiento,IndiceDesplazamiento+delta));
        if(detalleEvento==null)indiceAparicion=nuevo;else indiceMovimiento=nuevo;
        Invalidate();
    }
    internal ContextMenuStrip MenuTemas{get;set;}
    Rectangle ControlTemas{get{return new Rectangle(Width-57,4,26,25);}}
    Rectangle ControlReiniciar{get{return EstadoCompacto?new Rectangle(Width-33,8,26,30):Width>=300?new Rectangle(Width-84,4,25,25):Rectangle.Empty;}}
    int EspacioReiniciar{get{return Width>=300?27:0;}}
    internal Action Reiniciar;
    internal void Reiniciando(){
        if(!VistaElegida)compacto=false;
        indice=0;
        Datos(captura?"Combate":"Buscando ubicación","PokéMMO",new string[0][],"Volviendo a leer el juego…",captura);
    }
    int AltoContenido { get { return Height; } }
    Rectangle BotonAviso(bool alfa){
        int ancho=alfa?(Width<250?41:53):(Width<250?49:66);
        int derecha=alfa?BotonEvs.Left-4:BotonAviso(true).Left-4;
        return new Rectangle(derecha-ancho,5,ancho,24);
    }
    Rectangle BotonRutas {get{return new Rectangle(8,5,Math.Max(0,BotonAviso(false).Left-10),25);}}
    Rectangle CajaTitulo(){
        int derecha=Width-(captura?9:68);
        int izquierda=captura&&iconos.Buscar(encabezado)!=null?48:11;
        return new Rectangle(izquierda,31,derecha-izquierda,30);
    }
    string encabezado="Conectando…", detalle="PokéMMO", vacio="Leyendo la ubicación del juego.";
    string[][] filas=new string[0][];
    internal Action<bool> CambiarHordas;
    internal bool HordasPrimero{get{return hordasPrimero;}set{hordasPrimero=value;indice=0;Invalidate();}}
    Rectangle ControlHordas{get{return new Rectangle(Width-36,35,25,25);}}
    internal Action CambiarSenuelo;
    internal bool SenueloActivo{get{return senueloActivo;}}
    Rectangle ControlSenuelo{get{return new Rectangle(Width-64,35,25,25);}}
    internal PanelJuego(){
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;Opacity=.94;BackColor=Fondos[0];
        relojSprites.Tick+=(s,e)=>AnimarRutas();
        VisibleChanged+=(s,e)=>{if(Visible)relojSprites.Start();else relojSprites.Stop();};
        MouseWheel+=(s,e)=>{
            int salto=e.Delta<0?1:-1;
            if(!captura&&modoEvs)MoverEvs(salto);
            else if(!captura&&tipoAbierto.HasValue&&e.Y>=InicioHistorial)MoverHistorial(salto);
            else Desplazar(indice+salto);
        };AccessibleName="Rastreador de Cafecito Chill";
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
    internal void Tema(int i){tema=Math.Max(0,Math.Min(Temas.Length-1,i));BackColor=Fondos[tema];Invalidate();}
    int Limite {get{return Math.Max(0,filas.Length-filasPagina);}}
    void Desplazar(int nueva){indice=Math.Max(0,Math.Min(Limite,nueva));Invalidate();}
    Rectangle Pista {get{return new Rectangle(Width-15,82,8,Math.Max(1,AltoContenido-altoRiesgos-109));}}
    void MoverBarra(int y){
        var pista=Pista;
        Desplazar((int)Math.Round((y-pista.Top)/(double)pista.Height*Limite));
    }
    internal void Datos(string t,string d,string[][] f,string msg,bool esCaptura=false){
        provisionalDesde=DateTime.MinValue;
        AplicarDatos(t,d,f,msg,esCaptura);
    }
    void AplicarDatos(string t,string d,string[][] f,string msg,bool esCaptura){
        if(esCaptura==captura&&t==encabezado&&d==detalle&&msg==vacio&&f.Length==filas.Length&&f.Select((fila,i)=>fila.SequenceEqual(filas[i])).All(v=>v))return;
        if(esCaptura!=captura||t!=encabezado||filas.Length!=f.Length)indice=0;
        if(!esCaptura||f.Length==0||t!=encabezado)riesgosCaptura=new string[0];
        captura=esCaptura;encabezado=t;detalle=d;filas=f;vacio=msg;Invalidate();
    }
    DateTime provisionalDesde,ultimaProvisional;
    string provisionalTitulo;
    internal bool CombateProvisional(string t,string d,string msg,DateTime ahora){
        if(!captura&&zonaMostrada.Length>0){
            if(provisionalDesde==DateTime.MinValue||ahora<ultimaProvisional||
                ahora-ultimaProvisional>TimeSpan.FromSeconds(3)||t!=provisionalTitulo){
                provisionalDesde=ultimaProvisional=ahora;provisionalTitulo=t;
                return false;
            }
            ultimaProvisional=ahora;
            if(ahora-provisionalDesde<TimeSpan.FromMilliseconds(500))return false;
        }
        AplicarDatos(t,d,new string[0][],msg,true);
        return true;
    }
    const string AvisoRotuloTapado="Destapa la esquina superior izquierda.";
    const string UltimaZonaTapada="Última ubicación · Rótulo cubierto";
    string tituloZonaGuardado, detalleZonaGuardado, mensajeZonaGuardado;
    string[][] filasZonaGuardadas;
    bool rotuloCubierto;
    internal bool EnCaptura{get{return captura;}}
    internal void UbicacionCubierta(){
        provisionalDesde=DateTime.MinValue;
        zonaCandidata="";
        encuentrosInciertosDesde=DateTime.MinValue;
        if(!rotuloCubierto){rotuloCubierto=true;Invalidate();}
        if(tituloZonaGuardado!=null)
            AplicarDatos(tituloZonaGuardado,detalleZonaGuardado,filasZonaGuardadas,mensajeZonaGuardado,false);
        else AplicarDatos("Encuentros","",new string[0][],AvisoRotuloTapado,false);
    }
    string zonaMostrada="",zonaCandidata="";
    DateTime zonaCandidataDesde,encuentrosInciertosDesde;
    internal void ReiniciarPresentacionZona(){
        zonaMostrada=zonaCandidata="";
        rotuloCubierto=false;
        tituloZonaGuardado=detalleZonaGuardado=mensajeZonaGuardado=null;
        filasZonaGuardadas=null;
        provisionalDesde=DateTime.MinValue;
        zonaCandidataDesde=encuentrosInciertosDesde=DateTime.MinValue;
    }
    internal void DatosZona(string zona,string t,string d,string[][] f,string msg,DateTime ahora){
        provisionalDesde=DateTime.MinValue;
        if(zona==null){
            zonaCandidata="";
            if(encuentrosInciertosDesde==DateTime.MinValue)encuentrosInciertosDesde=ahora;
            if(!captura&&zonaMostrada.Length>0&&ahora-encuentrosInciertosDesde<TimeSpan.FromMilliseconds(2500))return;
        }else{
            encuentrosInciertosDesde=DateTime.MinValue;
            if(!captura&&zonaMostrada.Length>0&&zona!=zonaMostrada){
                if(zonaCandidata!=zona||ahora-zonaCandidataDesde>TimeSpan.FromSeconds(3)){
                    zonaCandidata=zona;zonaCandidataDesde=ahora;
                    return;
                }
                if(ahora-zonaCandidataDesde<TimeSpan.FromMilliseconds(300))return;
            }
            zonaMostrada=zona;
            zonaCandidata="";
            tituloZonaGuardado=t;detalleZonaGuardado=d;
            filasZonaGuardadas=f;mensajeZonaGuardado=msg;
        }
        if(rotuloCubierto){rotuloCubierto=false;Invalidate();}
        Datos(t,d,f,msg);
    }
    internal bool ProbarUbicacionCubierta(){
        var ahora=new DateTime(2026,12,18,6,36,30,DateTimeKind.Utc);
        var lista=new[]{new[]{"Poliwhirl","Surf · 95%"}};
        ReiniciarPresentacionZona();
        UbicacionCubierta();
        if(captura||!rotuloCubierto||vacio!=AvisoRotuloTapado||filas.Length!=0)return false;
        DatosZona("Johto|28","Ruta 28","Johto",lista,"",ahora);
        if(rotuloCubierto||filas!=lista)return false;
        Datos("Poliwhirl","100% PS",new[]{new[]{"Poké Ball","20%"}},"",true);
        UbicacionCubierta();
        if(captura||!rotuloCubierto||encabezado!="Ruta 28"||filas!=lista)return false;
        UbicacionCubierta();
        var nueva=new[]{new[]{"Magikarp","Surf · 100%"}};
        DatosZona("Kanto|12","Ruta 12","Kanto",nueva,"",ahora.AddSeconds(12));
        if(!rotuloCubierto||filas!=lista)return false;
        DatosZona("Kanto|12","Ruta 12","Kanto",nueva,"",ahora.AddMilliseconds(12400));
        return !rotuloCubierto&&encabezado=="Ruta 12"&&filas==nueva;
    }
    internal bool ProbarEncuentrosEstables(){
        var ahora=new DateTime(2026,12,15,6,39,0,DateTimeKind.Utc);
        var lista=new[]{new[]{"Tauros","Hierba"}};
        var vacias=new string[0][];
        ReiniciarPresentacionZona();
        DatosZona("Kanto|12","Ruta 12","Kanto",lista,"",ahora);
        var inicial=filas;
        DatosZona(null,"Encuentros","",vacias,"Actualizando ubicación.",ahora.AddMilliseconds(100));
        if(!ReferenceEquals(filas,inicial)||encabezado!="Ruta 12")return false;
        DatosZona("Kanto|1","Ruta 1","Kanto",vacias,"",ahora.AddMilliseconds(200));
        if(encabezado!="Ruta 12")return false;
        DatosZona("Kanto|12","Ruta 12","Kanto",lista,"",ahora.AddMilliseconds(300));
        DatosZona("Sinnoh|211","Ruta 211","Sinnoh",lista,"",ahora.AddMilliseconds(400));
        DatosZona("Sinnoh|211","Ruta 211","Sinnoh",lista,"",ahora.AddMilliseconds(450));
        if(encabezado!="Ruta 12")return false;
        DatosZona("Sinnoh|211","Ruta 211","Sinnoh",lista,"",ahora.AddMilliseconds(750));
        if(encabezado!="Ruta 211")return false;
        DatosZona(null,"Encuentros","",vacias,"Actualizando ubicación.",ahora.AddMilliseconds(900));
        DatosZona(null,"Encuentros","",vacias,"Actualizando ubicación.",ahora.AddSeconds(4));
        if(encabezado!="Encuentros"||filas.Length!=0)return false;
        Datos("Tauros","50% PS",lista,"",true);
        return captura&&encabezado=="Tauros";
    }
    internal bool ProbarCombateSinDestello(){
        var ahora=new DateTime(2026,12,15,6,40,0,DateTimeKind.Utc);
        var lista=new[]{new[]{"Goldeen","Surf"}};
        var mapa=new Rectangle(0,0,1000,720);
        ReiniciarPresentacionZona();
        DatosZona("Kanto|Ciudad Celeste","Ciudad Celeste","Kanto",lista,"",ahora);
        Anclar(mapa);
        var caja=Bounds;
        for(int i=0;i<40;i++){
            var lectura=ahora.AddMilliseconds(i*720);
            if(CombateProvisional("Combate","","Leyendo rival y PS.",lectura))return false;
            if(CombateProvisional("Combate","","Leyendo rival y PS.",lectura.AddMilliseconds(250)))return false;
            DatosZona("Kanto|Ciudad Celeste","Ciudad Celeste","Kanto",lista,"",lectura.AddMilliseconds(360));
            Anclar(mapa);
            if(captura||encabezado!="Ciudad Celeste"||Bounds!=caja||filas.Length!=1)return false;
        }
        if(CombateProvisional("Horda ×5","","Verificando rivales.",ahora.AddSeconds(35)))return false;
        if(!CombateProvisional("Horda ×5","","Verificando rivales.",ahora.AddMilliseconds(35550)))return false;
        DatosZona("Kanto|Ciudad Celeste","Ciudad Celeste","Kanto",lista,"",ahora.AddSeconds(37));
        Datos("Goldeen","50% PS",lista,"",true);
        return captura&&encabezado=="Goldeen";
    }
    const string MensajePvP="En combate. Buena suerte.";
    const string MensajeSafari="Combate en Zona Safari";
    bool VistaElegida {get{return modoEvs||tipoAbierto.HasValue;}}
    bool VistaElegidaVisible {get{return VistaElegida&&!captura;}}
    bool EstadoCompacto {get{return captura&&(encabezado==MensajePvP||encabezado==MensajeSafari);}}
    internal void RestaurarVistaExploracion(){
        if(!captura||!VistaElegida)return;
        AplicarDatos("Encuentros","",new string[0][],"Actualizando ubicación.",false);
        if(!marco.IsEmpty&&Visible)Anclar(marco,zonasProtegidas);
        Invalidate();
    }
    internal void MomentoSafari(){Datos(MensajeSafari,"",new string[0][],"",true);}
    internal void MomentoPvP(){Datos(MensajePvP,"",new string[0][],"",true);}
    internal void Anclar(Rectangle juego,params Rectangle[] evitar){
        marco=juego;zonasProtegidas=evitar;
        if(juego.Width<180||juego.Height<90){Hide();return;}
        int w=Math.Min(434,juego.Width);
        int x=juego.Left+Math.Min(juego.Width-w,(int)Math.Round(juego.Width*fx));
        int y=juego.Top+Math.Min(juego.Height-90,(int)Math.Round(juego.Height*fy));
        int fondo=juego.Bottom;
        foreach(var zona in evitar){
            if(zona.Right>x&&zona.Left<x+w&&zona.Top>=y+90)fondo=Math.Min(fondo,zona.Top);
        }
        altoDisponible=fondo-y;
        int visiblesRiesgo=captura&&!compacto&&filas.Length>0&&riesgosCaptura.Length>0
            ?Math.Max(0,Math.Min(riesgosCaptura.Length,(altoDisponible-102-AltoFila-46)/17)):0;
        altoRiesgos=visiblesRiesgo>0?46+visiblesRiesgo*17:0;
        filasPagina=Math.Max(1,Math.Min(9,(altoDisponible-102-altoRiesgos)/AltoFila));
        indice=Math.Min(indice,Limite);
        indiceAparicion=Math.Min(indiceAparicion,MaxHistorial);
        indiceMovimiento=Math.Min(indiceMovimiento,MaxMovimientos);
        int h=(EstadoCompacto?55:compacto?52:102+altoRiesgos+Math.Max(1,Math.Min(filasPagina,filas.Length))*AltoFila);
        if(!captura&&tipoAbierto.HasValue){
            int contenido=detalleEvento==null?AltoAgenda+Math.Max(1,Math.Min(CupoEventos,EventosVisibles.Length))*AltoEvento:
                AltoDetalle+Math.Max(1,Math.Min(CupoMovimientos,Repertorio(detalleEvento).Length))*AltoMovimiento;
            h=37+contenido+26;
        }
        if(!captura&&modoEvs)h=AltoPanelEv();
        var caja=new Rectangle(x,y,w,Math.Min(altoDisponible,h));
        if(!arrastrando&&Bounds!=caja)Bounds=caja;
        if(!Visible)Show();
    }
    internal static GraphicsPath Bordes(int w,int h,int r){
        var p=new GraphicsPath();
        p.AddArc(0,0,r,r,180,90);p.AddArc(w-r,0,r,r,270,90);p.AddArc(w-r,h-r,r,r,0,90);p.AddArc(0,h-r,r,r,90,90);p.CloseFigure();return p;
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(Width<12||Height<12)return;using(var path=Bordes(Width,Height,12)){var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}}
    internal static void Texto(Graphics g,string texto,Font f,Color c,Rectangle r,bool right=false){
        TextRenderer.DrawText(g,Idioma.T(texto),f,r,c,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|(right?TextFormatFlags.Right:TextFormatFlags.Left));
    }
    internal static void Bola(Graphics g,int x,int y,int size,Color color){
        var r=new Rectangle(x,y,size,size);
        using(var b=new SolidBrush(Color.FromArgb(232,231,238)))g.FillEllipse(b,r);
        using(var b=new SolidBrush(color))g.FillPie(b,r,180,180);
        using(var p=new Pen(Color.FromArgb(34,32,40),Math.Max(1,size/11f))){g.DrawEllipse(p,r);g.DrawLine(p,x+1,y+size/2,x+size-1,y+size/2);}
        int d=Math.Max(4,size/3);var centro=new Rectangle(x+(size-d)/2,y+(size-d)/2,d,d);
        g.FillEllipse(Brushes.WhiteSmoke,centro);g.DrawEllipse(Pens.Black,centro);
    }
    internal void MostrarApariciones(AparicionActiva[] activas,DateTime ahora){
        int cantidadAnterior=EventosVisibles.Length;
        bool cambio=apariciones.Length>0||activas.Length>0||tipoAbierto.HasValue;
        horaAvisos=ahora;
        apariciones=activas;
        bool detalleCerrado=false;
        if(detalleEvento!=null){
            detalleEvento=activas.FirstOrDefault(a=>a.Aviso.Clave==detalleEvento.Aviso.Clave&&a.Inicio==detalleEvento.Inicio)??detalleEvento;
            if(!activas.Any(a=>a.Aviso.Clave==detalleEvento.Aviso.Clave&&a.Inicio==detalleEvento.Inicio)){
                detalleEvento=null;indiceMovimiento=0;detalleCerrado=true;
            }
        }
        indiceAparicion=Math.Min(indiceAparicion,MaxHistorial);
        if(Visible&&(detalleCerrado||EventosVisibles.Length!=cantidadAnterior)&&(MenuTemas==null||!MenuTemas.Visible))Anclar(marco,zonasProtegidas);
        if(cambio)Invalidate();
    }
    bool SobreAviso(Point pos,bool alfa){return BotonAviso(alfa).Contains(pos);}
    void AbrirAviso(bool alfa){AbrirClase(alfa?ClaseAviso.Alfa:ClaseAviso.Swarm);}
    void AbrirClase(ClaseAviso clase){
        modoEvs=false;compacto=false;
        tipoAbierto=tipoAbierto==clase?(ClaseAviso?)null:clase;
        detalleEvento=null;
        indiceAparicion=0;
        MostrarApariciones(apariciones,horaAvisos==DateTime.MinValue?DateTime.UtcNow:horaAvisos);
        if(!marco.IsEmpty)Anclar(marco,zonasProtegidas);
        Invalidate();
    }
    static void Punto(Graphics g,Color color,int x,int y,int diametro){
        using(var tinta=new SolidBrush(color))g.FillEllipse(tinta,x,y,diametro,diametro);
    }
    string RelojEvento(DateTime hora){
        string dia=hora.ToLocalTime().Date==horaAvisos.ToLocalTime().Date?"":hora.ToLocalTime().ToString("dd/MM")+" ";
        return dia+Dex.Hora12(hora);
    }
    Rectangle BotonMovimientos(int y){return new Rectangle(Width-137,y+102,113,23);}
    void DibujarEvento(Graphics g,AparicionActiva registro,int y,int alto,Color acento,Color texto,string etiqueta,bool detalle=false){
        var aviso=registro.Aviso;
        bool activo=EstaVigente(registro);
        var estado=activo?Color.FromArgb(131,228,177):Color.FromArgb(255,156,161);
        using(var fondo=new SolidBrush(Color.FromArgb(activo?31:19,acento)))g.FillRectangle(fondo,10,y,Width-29,alto-5);
        int icono=alto<AltoEvento?35:64;
        int izquierda=20+icono;
        Punto(g,Color.FromArgb(32,acento),16,y+5,icono);
        if(alto>=AltoEvento){
            using(var suelo=new SolidBrush(Color.FromArgb(55,acento)))g.FillEllipse(suelo,26,y+49,44,15);
            using(var sombra=new SolidBrush(Color.FromArgb(70,BackColor)))g.FillEllipse(sombra,34,y+53,28,7);
        }
        int lado=alto<AltoEvento?28:48;
        DibujarSprite(g,iconos.BuscarEvento(aviso.Especie),
            new Rectangle(16+(icono-lado)/2,y+5+(icono-lado)/2,lado,lado));
        string nombre=aviso.Especie.Length==0?"Alfa sin identificar":aviso.Especie;
        if(alto<AltoEvento){
            Texto(g,etiqueta+" · "+nombre,tituloCorto,texto,new Rectangle(izquierda,y+1,Width-izquierda-18,20));
            Texto(g,aviso.Lugar,letra,acento,new Rectangle(izquierda,y+21,Width-izquierda-18,16));
            return;
        }
        int ancho=Width-izquierda-24;
        int anchoEstado=Width>=286?82:16;
        Texto(g,nombre,nombreEvento,texto,new Rectangle(izquierda,y+4,ancho-anchoEstado,22));
        Punto(g,estado,Width-24-anchoEstado,y+12,8);
        if(anchoEstado>16)Texto(g,activo?"Activo":"Finalizado",marca,estado,new Rectangle(Width-93,y+4,70,23));
        Texto(g,aviso.Region,tituloCorto,acento,new Rectangle(izquierda,y+26,ancho,20),true);
        Texto(g,aviso.Lugar,tituloCorto,texto,new Rectangle(izquierda,y+46,ancho,21));
        string hora=(registro.HoraPublicada?"Inicio ≈ ":"Visto a las ")+RelojEvento(registro.Inicio);
        Texto(g,hora,letra,texto,new Rectangle(izquierda,y+68,ancho,17));
        string fin=(activo?"Termina ≈ ":"Terminó ≈ ")+RelojEvento(registro.Fin);
        Texto(g,fin,letra,acento,new Rectangle(izquierda,y+85,ancho,17));
        int segundos=Math.Max(0,(int)Math.Ceiling((registro.Fin-horaAvisos).TotalSeconds));
        string pie=activo?string.Format("≈ {0:00}:{1:00} restantes",segundos/60,segundos%60):etiqueta;
        if(aviso.Evento.Length>0&&pie.Length==0)pie=aviso.Evento;
        int derecha=Width-22;
        if(!detalle&&Repertorio(registro).Length>0){
            var boton=BotonMovimientos(y);
            derecha=boton.Left-4;
            using(var tinta=new SolidBrush(Color.FromArgb(37,acento)))g.FillRectangle(tinta,boton);
            Texto(g,"Riesgos ›",marca,acento,new Rectangle(boton.X+7,boton.Y,boton.Width-10,boton.Height));
        }
        Texto(g,pie,marca,acento,new Rectangle(17,y+103,derecha-17,19));
    }
    AparicionActiva EventoEnBoton(Point punto){
        if(detalleEvento!=null||!tipoAbierto.HasValue||punto.Y<InicioHistorial)return null;
        int desplazamiento=punto.Y-InicioHistorial;
        if(desplazamiento/AltoEvento>=CupoEventos)return null;
        var evento=EventosVisibles.Skip(indiceAparicion+desplazamiento/AltoEvento).FirstOrDefault();
        return evento!=null&&Repertorio(evento).Length>0&&BotonMovimientos(InicioHistorial+(desplazamiento/AltoEvento)*AltoEvento).Contains(punto)?evento:null;
    }
    Rectangle VolverMovimientos {get{return new Rectangle(9,38,100,23);}}
    void VerMovimientos(AparicionActiva evento){
        detalleEvento=evento;indiceMovimiento=0;Anclar(marco,zonasProtegidas);Invalidate();
    }
    void DibujarAgendaAlfa(Graphics g,Color acento,Color texto){
        var ultimo=apariciones.FirstOrDefault(a=>a.Aviso.Alfa&&a.Aviso.Especie.Length>0);
        bool turnoReportado=ultimo!=null&&Dex.InicioTurnoAlfa(ultimo.Inicio)==Dex.InicioTurnoAlfa(horaAvisos);
        var apertura=Dex.AperturaAlfa(horaAvisos,turnoReportado);
        bool esperando=apertura>horaAvisos;
        var espera=apertura-horaAvisos;
        Texto(g,esperando?"Próxima ventana de alfa":"Ventana de alfa abierta",marca,acento,new Rectangle(15,37,Width-30,18));
        Texto(g,esperando?Dex.Hora12(apertura):"Hasta "+Dex.Hora12(apertura.AddMinutes(285)),tituloCorto,texto,new Rectangle(15,55,Width-30,22));
        string abajo=esperando?string.Format("Abre en {0} h {1:00} min {2:00} s",(int)espera.TotalHours,espera.Minutes,espera.Seconds):"Puede aparecer en cualquier momento";
        Texto(g,abajo,letra,acento,new Rectangle(15,78,Width-30,20));
    }
    void DibujarApariciones(Graphics g,Color acento,Color texto){
        foreach(bool alfa in new[]{false,true}){
            var clase=alfa?ClaseAviso.Alfa:ClaseAviso.Swarm;
            int n=apariciones.Count(a=>a.Aviso.Clase==clase&&EstaVigente(a));
            var boton=BotonAviso(alfa);
            using(var fondo=new SolidBrush(Color.FromArgb(!captura&&tipoAbierto==clase?62:22,acento)))g.FillRectangle(fondo,boton);
            string etiqueta=alfa?"Alfas":"Swarms";
            bool punto=n>0&&Width>=250;
            if(punto)Punto(g,Color.PaleGreen,boton.Right-9,boton.Top+9,5);
            Texto(g,etiqueta,marca,punto?Color.PaleGreen:acento,new Rectangle(boton.X+4,boton.Y,boton.Width-(punto?12:8),boton.Height));
        }
        if(captura||!tipoAbierto.HasValue)return;
        if(detalleEvento!=null){
            Texto(g,"‹  Volver",marca,acento,VolverMovimientos);
            DibujarEvento(g,detalleEvento,61,AltoEvento,acento,texto,"",true);
            var ataques=Repertorio(detalleEvento);
            bool confirmado=detalleEvento.Aviso.Ataques.Length>0;
            string tituloAtaques=confirmado?"Riesgos reportados":"Movimientos que puede usar";
            Texto(g,tituloAtaques,tituloCorto,acento,new Rectangle(17,191,Width-34,20));
            int yAtaque=InicioHistorial;
            if(ataques.Length==0)
                Texto(g,confirmado?"Sin riesgo en los ataques reportados.":"Sin riesgos por nivel en el catálogo.",letra,texto,new Rectangle(17,yAtaque,Width-34,AltoMovimiento));
            foreach(string ataque in ataques.Skip(indiceMovimiento).Take(CupoMovimientos)){
                using(var fondo=new SolidBrush(Color.FromArgb(22,acento)))g.FillRectangle(fondo,10,yAtaque,Width-29,AltoMovimiento-3);
                string nota=DescribirRiesgo(ataque,detalleEvento.Aviso.Especie);
                Texto(g,nota,letra,Color.Wheat,new Rectangle(18,yAtaque,Width-45,AltoMovimiento-3));
                yAtaque+=AltoMovimiento;
            }
            DibujarBarraEventos(g,acento,Repertorio(detalleEvento).Length,CupoMovimientos);
            return;
        }
        if(tipoAbierto==ClaseAviso.Alfa)DibujarAgendaAlfa(g,acento,texto);
        var lista=EventosVisibles;
        if(lista.Length==0)Texto(g,"Todavía no hay reportes.",letra,acento,new Rectangle(15,InicioHistorial+4,Width-30,28));
        int y=InicioHistorial;
        var ultimoKanto=lista.FirstOrDefault(a=>a.Aviso.Clase==ClaseAviso.Swarm&&a.Aviso.Region=="Kanto");
        foreach(var visto in lista.Skip(indiceAparicion).Take(CupoEventos)){
            string etiqueta=visto==ultimoKanto?"Último de Kanto":visto==lista[0]?"Último reporte":"";
            DibujarEvento(g,visto,y,AltoEvento,acento,texto,etiqueta);
            y+=AltoEvento;
        }
        DibujarBarraEventos(g,acento,lista.Length,CupoEventos);
    }
    void DibujarBarraEventos(Graphics g,Color acento,int total,int visibles){
        if(MaxDesplazamiento==0)return;
        var pista=PistaHistorial;
        int h=Math.Min(pista.Height,Math.Max(16,pista.Height*visibles/total));
        using(var fondo=new SolidBrush(Color.FromArgb(30,acento)))g.FillRectangle(fondo,pista);
        using(var manija=new SolidBrush(acento))g.FillRectangle(manija,pista.Left,
            pista.Top+(pista.Height-h)*IndiceDesplazamiento/MaxDesplazamiento,pista.Width,h);
    }
    internal bool ProbarApariciones(){
        Anclar(new Rectangle(0,0,1000,720));
        bool ok=SobreAviso(BotonAviso(false).Location,false)&&SobreAviso(BotonAviso(true).Location,true)
            &&BotonRutas.Right<BotonAviso(false).Left
            &&BotonAviso(false).Right<BotonAviso(true).Left&&BotonAviso(true).Right<BotonEvs.Left&&BotonEvs.Right<ControlTemas.Left;
        AbrirAviso(false);
        ok=ok&&EventosVisibles.Any(a=>a.Aviso.Region=="Teselia")&&EventosVisibles.Any(a=>a.Aviso.Region=="Kanto")
            &&EventosVisibles.Any(EstaVigente)&&EventosVisibles.Any(a=>!EstaVigente(a));
        using(var imagen=new Bitmap(Width,Height))DrawToBitmap(imagen,ClientRectangle);
        AbrirAviso(true);
        ok=ok&&EventosVisibles.Any(a=>a.Aviso.Alfa)&&movimientos["Venusaur"].Contains("Derribo");
        tipoAbierto=null;Hide();
        return ok;
    }
    internal bool ProbarCaducidad(AparicionActiva[] muestra,DateTime fin){
        Anclar(new Rectangle(0,0,1000,720));
        if(tipoAbierto!=ClaseAviso.Swarm)AbrirClase(ClaseAviso.Swarm);
        MostrarApariciones(muestra,fin.AddMilliseconds(-1));
        var monferno=EventosVisibles.FirstOrDefault(a=>a.Aviso.Especie=="Monferno");
        if(monferno==null)return false;
        VerMovimientos(monferno);
        MostrarApariciones(muestra,fin);
        bool ok=detalleEvento!=null&&!EstaVigente(detalleEvento)
            &&EventosVisibles.Select(a=>a.Aviso.Especie).SequenceEqual(new[]{"Plusle","Monferno"})
            &&EventosVisibles.Where(EstaVigente).Select(a=>a.Aviso.Especie).SequenceEqual(new[]{"Plusle"});
        MostrarApariciones(muestra,fin.AddMinutes(7));
        ok=ok&&EventosVisibles.Where(EstaVigente).Select(a=>a.Aviso.Especie).SequenceEqual(new[]{"Plusle"});
        MostrarApariciones(muestra,fin.AddMinutes(10));
        ok=ok&&EventosVisibles.Length==2&&!EventosVisibles.Any(EstaVigente);
        tipoAbierto=null;Hide();
        return ok;
    }
    internal bool ProbarSinApariciones(){return apariciones.Length==0;}
    internal bool ProbarFilasPlateado(bool hordas){
        if(encabezado!="Monte Plateado (Exterior)"||filas.Length==0||filas.Any(f=>f[1].EndsWith(" · -")||f[1].EndsWith(" · —")))return false;
        if(hordas)return filas.Any(f=>f[0]=="Poliwhirl"&&f[1]=="Surf ×5 · 5%")&&filas.Any(f=>f[0]=="Rapidash"&&f[1]=="Hierba ×5 · 3%");
        return filas.Any(f=>f[0]=="Sneasel"&&f[1]=="Hierba · 25%")&&
            filas.Any(f=>f[0]=="Poliwhirl"&&f[1]=="Surf · 95%")&&
            filas.Any(f=>f[0]=="Magikarp"&&f[1]=="Caña vieja · 85%")&&
            filas.Any(f=>f[0]=="Poliwag"&&f[1]=="Caña buena · 35%");
    }
    internal bool ProbarPestanasFijas(){
        var juego=new Rectangle(0,0,1000,920);
        var ahora=DateTime.UtcNow;
        var tabla=new[]{new[]{"Poké Ball","42%"}};
        Anclar(juego);
        ContextoEvs("Johto",7,"Invierno");
        DatosZona("Johto|28","Ruta 28","Johto",new string[0][],"",ahora);
        AbrirEvs();
        if(!evPorProbabilidad)return false;
        ElegirEspecieEv("Poliwhirl");
        if(listaEvs.Length<2)return false;
        indiceEvs=1;
        var primera=listaEvs[indiceEvs];
        for(int i=0;i<2;i++){
            Datos("Horda ×5","Rivales en pie",new string[0][],"",true);
            Datos("Poliwhirl","100% PS",tabla,"",true);
            Anclar(juego);
            if(!captura||!modoEvs||VistaElegidaVisible||filas.Length!=1||encabezado!="Poliwhirl"||especieEvs!="Poliwhirl"||!evPorProbabilidad||indiceEvs!=1||primera!=listaEvs[indiceEvs])return false;
            RestaurarVistaExploracion();
            if(captura||!VistaElegidaVisible||especieEvs!="Poliwhirl"||indiceEvs!=1)return false;
            ContextoEvs("Johto",7,"Invierno");
            DatosZona("Johto|28","Ruta 28","Johto",new string[0][],"",ahora.AddSeconds(i+1));
            if(captura||!VistaElegida||especieEvs!="Poliwhirl"||indiceEvs!=1)return false;
        }
        Anclar(juego);MomentoSafari();
        if(!modoEvs||!EstadoCompacto||VistaElegidaVisible||especieEvs!="Poliwhirl")return false;
        ContextoEvs("",-1,null);
        Reiniciando();
        if(!captura||VistaElegidaVisible||!modoEvs||regionEvs!="Johto"||especieEvs!="Poliwhirl"||indiceEvs!=1)return false;
        RestaurarVistaExploracion();
        ContextoEvs("Teselia",7,"Invierno");
        if(!modoEvs||especieEvs!="Poliwhirl"||opcionesEvs.Any(x=>x.Horda.Pokemon!="Poliwhirl"))return false;
        var aviso=new AvisoAparicion("Venusaur","Ruta 28","Johto","",false,new[]{"Derribo"});
        var manada=new AparicionActiva(aviso,ahora.AddMinutes(10),ahora);
        MostrarApariciones(new[]{manada},ahora);
        AbrirAviso(false);VerMovimientos(manada);
        MomentoPvP();Anclar(juego);
        if(tipoAbierto!=ClaseAviso.Swarm||detalleEvento!=manada||!EstadoCompacto||VistaElegidaVisible)return false;
        DatosZona("Johto|28","Ruta 28","Johto",new string[0][],"",ahora.AddSeconds(3));
        if(tipoAbierto!=ClaseAviso.Swarm||detalleEvento!=manada)return false;
        AbrirAviso(true);
        Datos("Poliwhirl","100% PS",tabla,"",true);Anclar(juego);
        if(tipoAbierto!=ClaseAviso.Alfa||modoEvs||!captura||VistaElegidaVisible)return false;
        RestaurarVistaExploracion();
        if(tipoAbierto!=ClaseAviso.Alfa||!VistaElegidaVisible)return false;
        DatosZona("Johto|28","Ruta 28","Johto",new string[0][],"",ahora.AddSeconds(4));
        var volver=BotonRutas;
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,volver.Left+4,volver.Top+4,0));
        bool ok=!VistaElegida&&!captura&&encabezado=="Ruta 28";
        Hide();
        return ok;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        Color muted=Tinta(tema), fg=Color.WhiteSmoke;
        if(EstadoCompacto){
            Texto(g,encabezado,letra,fg,new Rectangle(14,0,Width-50,AltoContenido-19));
            Texto(g,"↻",engranaje,fg,ControlReiniciar);
            DibujarFirma(g,muted);return;
        }
        DibujarApariciones(g,muted,fg);
        using(var tinta=new SolidBrush(Color.FromArgb(!captura&&modoEvs?72:24,muted)))g.FillRectangle(tinta,BotonEvs);
        Texto(g,"EVs",marca,!captura&&modoEvs?fg:muted,new Rectangle(BotonEvs.X+5,5,28,24));
        if(VistaElegidaVisible){
            var volver=BotonRutas;
            using(var tinta=new SolidBrush(Color.FromArgb(36,muted)))g.FillRectangle(tinta,volver);
            Texto(g,"‹ Rutas",marca,muted,new Rectangle(volver.X+3,volver.Y,Math.Max(1,volver.Width-5),volver.Height));
        }else{
            Bola(g,12,11,13,Color.IndianRed);
            Texto(g,captura?"CAPTURA":BotonAviso(false).Left<105?"ZONA":"ENCUENTROS",marca,muted,new Rectangle(28,5,Math.Max(0,BotonAviso(false).Left-30),25));
        }
        Texto(g,"↻",engranaje,fg,ControlReiniciar);
        Texto(g,"⚙",engranaje,fg,ControlTemas);
        Texto(g,compacto?"⌄":"^",letra,fg,new Rectangle(Width-27,4,23,25));
        if(!captura&&modoEvs){DibujarEvs(g,muted,fg);DibujarFirma(g,muted);return;}
        if(compacto||!captura&&tipoAbierto.HasValue){DibujarFirma(g,muted);return;}
        if(captura)DibujarSprite(g,iconos.Buscar(encabezado),new Rectangle(9,32,36,29));
        var cajaTitulo=CajaTitulo();
        var fuenteTitulo=TextRenderer.MeasureText(g,encabezado,titulo,Size.Empty,TextFormatFlags.NoPadding).Width<=cajaTitulo.Width
            ?titulo:tituloCorto;
        Texto(g,encabezado,fuenteTitulo,fg,cajaTitulo);
        if(!captura){
            DibujarSenuelo(g,muted);
            var control=ControlHordas;
            using(var b=new SolidBrush(Color.FromArgb(hordasPrimero?74:23,muted)))g.FillRectangle(b,control);
            if(hordasPrimero)
                using(var p=new Pen(muted))g.DrawRectangle(p,control.X,control.Y,control.Width-1,control.Height-1);
            var berry=iconosBalls.Buscar("Baya Zanama");
            if(berry!=null)DibujarSprite(g,berry,new Rectangle(control.X+3,control.Y+2,control.Width-6,control.Height-4));
            else{
                using(var b=new SolidBrush(Color.FromArgb(226,143,67)))g.FillEllipse(b,control.X+5,control.Y+7,13,13);
                using(var b=new SolidBrush(Color.FromArgb(146,197,101)))g.FillEllipse(b,control.X+11,control.Y+4,8,5);
            }
        }
        Texto(g,!captura&&rotuloCubierto&&tituloZonaGuardado!=null?UltimaZonaTapada:detalle,
            marca,muted,new Rectangle(12,61,Width-24,18));
        int y=81;
        foreach(var row in filas.Skip(indice).Take(filasPagina)){
            using(var b=new SolidBrush(Color.FromArgb(21,Color.White)))g.FillRectangle(b,10,y,Width-31,36);
            var sprite=captura?iconosBalls.Buscar(row[0]):iconos.Buscar(row[0]);
            if(sprite==null&&!captura)Bola(g,16,y+10,18,row[1].Contains("Surf")?Color.SteelBlue:row[1].Contains("Hierba")?Color.MediumSeaGreen:Color.IndianRed);
            if(captura)DibujarSprite(g,sprite,new Rectangle(10,y+1,34,34));
            else DibujarPokemonRuta(g,row[0],new Rectangle(11,y+2,34,31));
            int inicio=sprite==null&&captura?18:47;
            Texto(g,row[0],letra,fg,new Rectangle(inicio,y,Width/2-inicio+12,36));
            var cajaMetodo=new Rectangle(Width/2+1,y,Width/2-26,36);
            int separador=row[1].LastIndexOf(" · ",StringComparison.Ordinal);
            bool horda=!captura&&(row[1].Contains("×5")||row[1].Contains("×3"));
            if(horda&&separador>=0&&TextRenderer.MeasureText(g,row[1],marca,Size.Empty,TextFormatFlags.NoPadding).Width>cajaMetodo.Width){
                Texto(g,row[1].Substring(0,separador),marca,muted,new Rectangle(cajaMetodo.X,y+1,cajaMetodo.Width,18),true);
                Texto(g,row[1].Substring(separador+3),marca,muted,new Rectangle(cajaMetodo.X,y+17,cajaMetodo.Width,18),true);
            }else Texto(g,row[1],captura?letra:marca,muted,cajaMetodo,true);
            if(row[1]=="Señuelo")DibujarSprite(g,iconosBalls.Buscar("Señuelo Experto"),new Rectangle(Width-104,y+6,24,24));
            y+=AltoFila;
        }
        if(filas.Length==0)Texto(g,!captura&&rotuloCubierto?AvisoRotuloTapado:vacio,letra,fg,new Rectangle(12,y,Width-24,26));
        if(altoRiesgos>0)DibujarRiesgosCaptura(g);
        DibujarFirma(g,muted);
        if(Limite>0){
            var pista=Pista;
            using(var b=new SolidBrush(Color.FromArgb(28,Color.White)))g.FillRectangle(b,pista);
            int h=Math.Max(14,pista.Height*filasPagina/filas.Length);
            int yScroll=pista.Top+(pista.Height-h)*indice/Limite;
            using(var b=new SolidBrush(muted))g.FillRectangle(b,pista.X,yScroll,pista.Width,h);
        }
    }
    void DibujarFirma(Graphics g,Color muted){
        using(var tinta=new SolidBrush(BackColor))g.FillRectangle(tinta,5,Height-21,138,20);
        Bola(g,12,AltoContenido-17,11,Color.IndianRed);
        Texto(g,"Cafecito Chill",marca,muted,new Rectangle(29,AltoContenido-22,110,20));
    }
    void DibujarRiesgosCaptura(Graphics g){
        var caja=new Rectangle(10,AltoContenido-23-altoRiesgos,Width-31,altoRiesgos-3);
        using(var fondo=new SolidBrush(Color.FromArgb(44,ColourRiesgo)))g.FillRectangle(fondo,caja);
        using(var linea=new SolidBrush(ColourRiesgo))g.FillRectangle(linea,caja.Left,caja.Top,2,caja.Height);
        DibujarSprite(g,iconos.BuscarEvento(encabezado),new Rectangle(caja.Left+8,caja.Top+4,29,26));
        Texto(g,encabezado+" · Riesgo de debilitarse",marca,ColourRiesgo,new Rectangle(caja.Left+42,caja.Top+4,caja.Width-49,16));
        int visibles=Math.Max(0,(altoRiesgos-46)/17);
        string nota=visibles<riesgosCaptura.Length?"Posibles por nivel · +"+(riesgosCaptura.Length-visibles)+" más":"Posibles por nivel, no confirmados";
        Texto(g,nota,letra,Color.WhiteSmoke,new Rectangle(caja.Left+42,caja.Top+20,caja.Width-50,16));
        for(int i=0;i<visibles;i++){
            Texto(g,DescribirRiesgo(riesgosCaptura[i],encabezado),marca,ColourRiesgo,
                new Rectangle(caja.Left+11,caja.Top+38+i*17,caja.Width-16,17));
        }
    }
    static readonly Color ColourRiesgo=Color.FromArgb(255,202,137);
    void DibujarSenuelo(Graphics g,Color acento){
        var r=ControlSenuelo;
        using(var b=new SolidBrush(Color.FromArgb(senueloActivo?74:23,acento)))g.FillRectangle(b,r);
        if(senueloActivo)
            using(var p=new Pen(acento))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);
        var sprite=iconosBalls.Buscar("Señuelo Experto");
        if(sprite!=null){
            DibujarSprite(g,sprite,new Rectangle(r.X+3,r.Y+2,r.Width-6,r.Height-4));
            return;
        }
        using(var tinta=new SolidBrush(acento))
        using(var etiqueta=new SolidBrush(BackColor)){
            g.FillRectangle(tinta,r.X+9,r.Y+11,9,9);
            g.FillRectangle(tinta,r.X+10,r.Y+7,6,4);
            g.FillRectangle(tinta,r.X+7,r.Y+6,7,2);
            g.FillEllipse(tinta,r.X+3,r.Y+5,2,2);
            g.FillEllipse(tinta,r.X+4,r.Y+9,2,2);
            g.FillRectangle(etiqueta,r.X+10,r.Y+14,7,3);
        }
    }
    static void DibujarSprite(Graphics g,Image sprite,Rectangle caja){
        if(sprite==null)return;
        float escala=Math.Min(caja.Width/(float)sprite.Width,caja.Height/(float)sprite.Height);
        float ancho=sprite.Width*escala,alto=sprite.Height*escala;
        g.InterpolationMode=InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(sprite,caja.X+(caja.Width-ancho)/2,caja.Y+(caja.Height-alto)/2,ancho,alto);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(!captura&&tipoAbierto.HasValue&&MaxDesplazamiento>0&&e.Button==MouseButtons.Left&&PistaHistorial.Contains(e.Location)){
            arrastraHistorial=true;Capture=true;
            MoverHistorial((e.Y-PistaHistorial.Top)*MaxDesplazamiento/PistaHistorial.Height-IndiceDesplazamiento);
            return;
        }
        if(!VistaElegidaVisible&&!compacto&&Limite>0&&e.Button==MouseButtons.Left&&e.X>=Width-22&&e.Y>=Pista.Top&&e.Y<=Pista.Bottom){
            arrastraBarra=true;Capture=true;MoverBarra(e.Y);return;
        }
        if(e.Button==MouseButtons.Left&&e.Y<=32&&e.X<BotonAviso(false).Left&&!(VistaElegidaVisible&&BotonRutas.Contains(e.Location))){origen=Cursor.Position;inicio=Location;arrastrando=true;Capture=true;}
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(arrastraHistorial){MoverHistorial((e.Y-PistaHistorial.Top)*MaxDesplazamiento/PistaHistorial.Height-IndiceDesplazamiento);return;}
        if(arrastraBarra){MoverBarra(e.Y);return;}
        if(!arrastrando){
            bool enZona=!modoEvs&&!tipoAbierto.HasValue&&!captura&&!compacto;
            bool sobreHordas=enZona&&ControlHordas.Contains(e.Location);
            bool sobreSenuelo=enZona&&ControlSenuelo.Contains(e.Location);
            bool sobreTemas=!EstadoCompacto&&ControlTemas.Contains(e.Location);
            bool sobreRegionEv=!captura&&modoEvs&&regionEvs.Length==0&&
                Enumerable.Range(0,RegionesEv.Length).Any(i=>BotonRegionEv(i).Contains(e.Location));
            bool sobreReiniciar=ControlReiniciar.Contains(e.Location);
            Cursor=sobreReiniciar||sobreTemas||sobreRegionEv||!captura&&(BotonEvs.Contains(e.Location)||modoEvs&&(BotonRutas.Contains(e.Location)||especieEvs==null&&(BotonOrdenEv(false).Contains(e.Location)||BotonOrdenEv(true).Contains(e.Location)||FilaEvEnPunto(e.Location)>=0)||especieEvs!=null&&BotonVolverEspecies.Contains(e.Location)||BotonPaginaEv(true).Contains(e.Location)||BotonPaginaEv(false).Contains(e.Location)||Enumerable.Range(0,6).Any(i=>CeldaEv(i).Contains(e.Location)))||sobreHordas||sobreSenuelo||tipoAbierto.HasValue&&BotonRutas.Contains(e.Location)||EventoEnBoton(e.Location)!=null||detalleEvento!=null&&VolverMovimientos.Contains(e.Location)||SobreAviso(e.Location,false)||SobreAviso(e.Location,true))?Cursors.Hand:Cursors.Default;
        }
        if(!arrastrando)return;Point pos=Cursor.Position;int dx=pos.X-origen.X,dy=pos.Y-origen.Y;
        if(Math.Abs(dx)+Math.Abs(dy)<4)return;
        Location=new Point(Math.Max(marco.Left,Math.Min(marco.Right-Width,inicio.X+dx)),Math.Max(marco.Top,Math.Min(marco.Bottom-90,inicio.Y+dy)));
        fx=(Left-marco.Left)/(double)Math.Max(1,marco.Width);fy=(Top-marco.Top)/(double)Math.Max(1,marco.Height);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(Capture)return;
        bool movido=arrastrando;
        arrastrando=arrastraBarra=arrastraHistorial=false;
        if(movido&&!marco.IsEmpty&&Visible)Anclar(marco,zonasProtegidas);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(arrastraHistorial){arrastraHistorial=false;Capture=false;return;}
        if(arrastraBarra){arrastraBarra=false;Capture=false;return;}
        if(arrastrando){arrastrando=false;Capture=false;Anclar(marco,zonasProtegidas);return;}
        if(e.Button!=MouseButtons.Left)return;
        if(ControlReiniciar.Contains(e.Location)){if(Reiniciar!=null)Reiniciar();return;}
        if(EstadoCompacto)return;
        if(!EstadoCompacto&&ControlTemas.Contains(e.Location)){
            if(MenuTemas==null)return;
            MenuTemas.Show(this,new Point(ControlTemas.Left,ControlTemas.Bottom));
            return;
        }
        if(captura){if(e.Y<33&&e.X>=Width-30){compacto=!compacto;Anclar(marco,zonasProtegidas);Invalidate();}return;}
        if(SobreAviso(e.Location,false)){AbrirAviso(false);return;}
        if(SobreAviso(e.Location,true)){AbrirAviso(true);return;}
        if(BotonEvs.Contains(e.Location)){AbrirEvs();return;}
        if(modoEvs){
            if(BotonRutas.Contains(e.Location)||(e.Y<33&&e.X>=Width-30)){AbrirEvs();return;}
            if(regionEvs.Length==0)
                for(int i=0;i<RegionesEv.Length;i++)
                    if(BotonRegionEv(i).Contains(e.Location)){ElegirRegionEv(i);return;}
            if(especieEvs!=null&&BotonVolverEspecies.Contains(e.Location)){ElegirEspecieEv(null);return;}
            if(especieEvs==null&&regionEvs.Length>0){
                if(BotonOrdenEv(false).Contains(e.Location)){OrdenEvs(false);return;}
                if(BotonOrdenEv(true).Contains(e.Location)){OrdenEvs(true);return;}
            }
            if(BotonPaginaEv(false).Contains(e.Location)){MoverEvs(-CupoEvs);return;}
            if(BotonPaginaEv(true).Contains(e.Location)){MoverEvs(CupoEvs);return;}
            for(int i=0;i<6;i++)if(CeldaEv(i).Contains(e.Location)){estadisticaEv=i;especieEvs=null;ActualizarEvs();return;}
            int fila=FilaEvEnPunto(e.Location);
            if(especieEvs==null&&fila>=0)ElegirEspecieEv(opcionesEvs[fila].Horda.Pokemon);
            return;
        }
        if(tipoAbierto.HasValue){
            if(BotonRutas.Contains(e.Location)||e.Y<33&&e.X>=Width-30){AbrirClase(tipoAbierto.Value);return;}
            if(detalleEvento!=null&&VolverMovimientos.Contains(e.Location)){VerMovimientos(null);return;}
            var evento=EventoEnBoton(e.Location);
            if(evento!=null)VerMovimientos(evento);
            return;
        }
        if(!captura&&!compacto&&ControlSenuelo.Contains(e.Location)){
            senueloActivo=!senueloActivo;
            indice=0;
            if(senueloActivo&&HordasPrimero){
                HordasPrimero=false;
                if(CambiarHordas!=null)CambiarHordas(false);
                else if(CambiarSenuelo!=null)CambiarSenuelo();
            }else if(CambiarSenuelo!=null)CambiarSenuelo();
            Invalidate();
            Anclar(marco,zonasProtegidas);
            return;
        }
        if(!captura&&!compacto&&ControlHordas.Contains(e.Location)){
            senueloActivo=false;
            HordasPrimero=!HordasPrimero;
            if(CambiarHordas!=null)CambiarHordas(HordasPrimero);
            Anclar(marco,zonasProtegidas);
            return;
        }
        if(!EstadoCompacto&&e.Y<33&&e.X>=Width-30){
            compacto=!compacto;Anclar(marco,zonasProtegidas);Invalidate();
        }
    }
    protected override void Dispose(bool disposing){if(disposing){relojSprites.Stop();relojSprites.Dispose();iconos.Dispose();iconosBalls.Dispose();titulo.Dispose();letra.Dispose();marca.Dispose();engranaje.Dispose();tituloCorto.Dispose();nombreEvento.Dispose();}base.Dispose(disposing);}
}
