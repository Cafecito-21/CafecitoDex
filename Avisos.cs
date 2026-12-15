using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

internal enum ClaseAviso { Swarm, Alfa }

internal sealed class AvisoAparicion {
    internal readonly string Especie, Lugar, Region, Evento;
    internal readonly ClaseAviso Clase;
    internal bool Alfa { get {return Clase==ClaseAviso.Alfa;} }
    internal readonly string[] Ataques;
    internal string Tipo { get { return (Alfa?"Alfa":"Swarm")+(Evento.Length>0?" · "+Evento:""); } }
    internal string Clave { get { return string.Join("|",Alfa?"alfa":"enjambre",Region,Lugar,Especie); } }
    internal AvisoAparicion(string especie,string lugar,string region,string evento,bool alfa)
        :this(especie,lugar,region,evento,alfa,new string[0]){}
    internal AvisoAparicion(string especie,string lugar,string region,string evento,bool alfa,string[] ataques){
        Especie=especie;Lugar=lugar;Region=region;Evento=evento;Clase=alfa?ClaseAviso.Alfa:ClaseAviso.Swarm;Ataques=ataques;
    }
}

internal sealed class AparicionActiva {
    internal readonly AvisoAparicion Aviso;
    internal readonly DateTime Fin, Recibido, Inicio;
    internal readonly bool HoraPublicada;
    internal readonly int PrioridadFin;
    internal AparicionActiva(AvisoAparicion aviso,DateTime fin,DateTime recibido,DateTime? inicio=null)
        :this(aviso,fin,recibido,inicio,null){}
    internal AparicionActiva(AvisoAparicion aviso,DateTime fin,DateTime recibido,DateTime? inicio,DateTime? visto,int prioridadFin=0){
        Aviso=aviso;Fin=fin;Recibido=recibido;PrioridadFin=prioridadFin;
        HoraPublicada=inicio.HasValue;Inicio=inicio??visto??recibido;
    }
}

internal sealed partial class Dex {
    const string ReportesSwarms="https://www.pikammo.fr/Pokemmo/en/guide/alphas";
    readonly CheckBox avisosVisibles=new CheckBox{Text="Leer avisos visibles en PokéMMO",AutoSize=true};
    readonly Dictionary<string,AparicionActiva> aparicionesActivas=new Dictionary<string,AparicionActiva>();
    readonly Timer relojAvisos=new Timer{Interval=1000};
    DateTime proximaConsultaAvisos;
    bool consultandoAvisos,reportesInicializados;
    readonly object estadoRed=new object();
    HttpWebRequest solicitudActiva;
    bool redCerrada,redPermitida;
    void PermitirConsultaWeb(bool permitir){
        HttpWebRequest activa=null;
        lock(estadoRed){
            redPermitida=permitir;
            if(!permitir){activa=solicitudActiva;solicitudActiva=null;}
        }
        if(activa!=null)activa.Abort();
    }
    void RegistrarSolicitud(HttpWebRequest solicitud){
        lock(estadoRed){
            if(redCerrada||!redPermitida)throw new WebException("Consulta desactivada.");
            solicitudActiva=solicitud;
        }
    }
    void CerrarRed(){
        HttpWebRequest activa;
        lock(estadoRed){redCerrada=true;activa=solicitudActiva;solicitudActiva=null;}
        if(activa!=null)activa.Abort();
    }
    readonly CheckBox consultaWeb=new CheckBox{Text="Consultar avisos e iconos públicos por Internet",AutoSize=true};
    readonly CheckBox campanita=new CheckBox{Text="Campanita para nuevos avisos",AutoSize=true};
    int volumenCampanita=50,volumenCargado=50;
    System.Media.SoundPlayer sonidoAviso=PrepararCampanita(50);
    static System.Media.SoundPlayer PrepararCampanita(int volumen){
        const int hz=16000,muestras=6400;
        var memoria=new MemoryStream();
        var w=new BinaryWriter(memoria);
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+muestras*2);
        w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
        w.Write(hz);w.Write(hz*2);w.Write((short)2);w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(muestras*2);
        for(int i=0;i<muestras;i++){
            double t=i/(double)hz, local=t<.19?t:t-.19;
            double muestra=local>.15?0:Math.Sin(2*Math.PI*(t<.19?880:1174.7)*local)*Math.Min(1,local/.007)*Math.Exp(-local*30);
            w.Write((short)Math.Round(muestra*4510*(Math.Max(0,Math.Min(100,volumen))/50.0)));
        }
        memoria.Position=0;
        return new System.Media.SoundPlayer(memoria);
    }
    static bool AvisoReciente(AparicionActiva reporte,DateTime ahora,bool inicializado){
        return reporte.Inicio<=ahora&&reporte.Fin>ahora&&ahora-reporte.Inicio<=TimeSpan.FromSeconds(inicializado?180:75);
    }
    void SonarAviso(){if(campanita.Checked)ProbarCampanita();}
    void ProbarCampanita(){
        if(cerrandoDex||volumenCampanita==0)return;
        if(volumenCargado!=volumenCampanita){
            CerrarCampanita();
            sonidoAviso=PrepararCampanita(volumenCampanita);
            volumenCargado=volumenCampanita;
        }
        try{sonidoAviso.Play();}catch(InvalidOperationException){}catch(System.TimeoutException){}
    }
    void CerrarCampanita(){
        var archivo=sonidoAviso.Stream;
        sonidoAviso.Stop();sonidoAviso.Dispose();
        if(archivo!=null)archivo.Dispose();
    }
    readonly Dictionary<string,DateTime> vistosEnPantalla=new Dictionary<string,DateTime>();
    DateTime proximaLecturaAvisos;
    int bandaAvisos;
    static readonly Regex FilaMapa=new Regex(
        @"\b(?:(?:manada|enjambre|swarm)(?:\s+(?<alfa>alfa|alpha))?|(?<alfa>alpha|alfa)(?:\s+swarm)?)"
        +@"(?:\s+(?<evento>de halloween|halloween|de navidad|christmas|holiday))?"
        +@"(?:\s+(?:de|of))?\s+(?:(?<especie>[\p{L}\d.'’♀♂-](?:[\p{L}\d.'’♀♂ -]{0,29}?))\s+)?"
        +@"(?:(?<alfa>alfa|alpha)\s+)?(?:e\s*n|at|in|near)\s+(?<lugar>.+)$");
    static readonly Regex RutaEnMapa=new Regex(
        @"^(?:(?<region>kanto|johto|hoenn|sinnoh|teselia|unova)\s+)?(?:ruta|route)\s+(?<numero>[0-9il]{1,3})(?![\p{L}\d])");

    static readonly Regex[] PatronesAvisos={
        new Regex(@"\b(?:una?\s+)?(?:manada|enjambre|horda)\s*(?<tipo>alfa|alpha)?\s*(?<evento>de navidad|naviden[oa]|de halloween)?\s*(?:de\s+(?<especie>[\p{L}\d.'’♀♂ -]{1,32}?)\s+)?\s*ha\s+sido\s+(?:vist[oa]|descubiert[oa]|detectad[oa])\s+cerca\s+de\s+(?<lugar>[^!¡\r\n]{2,78})",RegexOptions.IgnoreCase),
        new Regex(@"\b(?:an?\s+)?(?<tipo>alpha)?\s*(?<evento>holiday|christmas|halloween)?\s*swarm\s*(?:of\s+(?<especie>[\p{L}\d.'’♀♂ -]{1,32}?)\s+)?\s*has\s+been\s+spotted\s+near\s+(?<lugar>[^!¡\r\n]{2,78})",RegexOptions.IgnoreCase),
        new Regex(@"\b(?:nuestros\s+(?<especie>[\p{L}.'’ -]{1,32})\s+ayudantes\s+han\s+escapado\s+y\s+se\s+encuentran\s+en\s+multitudes\s+alrededor\s+de\s*|our\s+helper\s+(?<especie>[\p{L}.'’ -]{1,32})\s+have\s+escaped\s+into\s+the\s+wild\s+and\s+are\s+swarming\s+around\s+)(?<lugar>[^!.¡\r\n]{2,78})",RegexOptions.IgnoreCase)
    };

    void PrepararAvisos(FlowLayoutPanel opciones){
        avisosVisibles.Checked=Convert.ToString(LeerPreferencia("AvisosVisibles16",1))=="1";
        avisosVisibles.CheckedChanged+=(s,e)=>GuardarPreferencia("AvisosVisibles16",avisosVisibles.Checked?1:0);
        Fila(opciones,avisosVisibles);
        campanita.Checked=Convert.ToString(LeerPreferencia("Campanita35",1))=="1";
        campanita.CheckedChanged+=(s,e)=>GuardarPreferencia("Campanita35",campanita.Checked?1:0);
        Fila(opciones,campanita,Boton("Probar campanita",ProbarCampanita));
        int guardado;
        if(int.TryParse(Convert.ToString(LeerPreferencia("VolumenCampanita",50)),out guardado))
            volumenCampanita=Math.Max(0,Math.Min(100,guardado));
        var regulador=new TrackBar{Minimum=0,Maximum=100,Value=volumenCampanita,TickFrequency=10,
            SmallChange=1,LargeChange=10,Width=172,Height=26,AutoSize=false,AccessibleName="Volumen de la campanita"};
        var porcentaje=Nota(volumenCampanita+" %");
        regulador.ValueChanged+=(s,e)=>{
            volumenCampanita=regulador.Value;porcentaje.Text=volumenCampanita+" %";
            if(volumenCampanita==0)sonidoAviso.Stop();
            GuardarPreferencia("VolumenCampanita",volumenCampanita);
        };
        Fila(opciones,Nota("Volumen de la campanita"),regulador,porcentaje);
        consultaWeb.Checked=Convert.ToString(LeerPreferencia("AvisosInternet35",1))=="1";
        PermitirConsultaWeb(consultaWeb.Checked);
        consultaWeb.CheckedChanged+=(s,e)=>{
            PermitirConsultaWeb(consultaWeb.Checked);
            GuardarPreferencia("AvisosInternet35",consultaWeb.Checked?1:0);
            if(consultaWeb.Checked){
                proximaConsultaAvisos=DateTime.MinValue;
                panel.CargarIconosEncuentros(true);
            }else panel.CancelarIconosWeb();
        };
        Fila(opciones,consultaWeb);
        if(Environment.GetCommandLineArgs().Any(arg=>arg.StartsWith("--",StringComparison.Ordinal)))return;
        relojAvisos.Tick+=async(s,e)=>{
            var ahora=DateTime.UtcNow;
            ActualizarApariciones(ahora);
            if(!consultaWeb.Checked||consultandoAvisos||ahora<proximaConsultaAvisos)return;
            consultandoAvisos=true;
            proximaConsultaAvisos=ahora.AddSeconds(45);
            try{
                var reportes=await Task.Run(()=>DescargarReportes());
                if(IsDisposed||!consultaWeb.Checked)return;
                ahora=DateTime.UtcNow;
                bool nuevo=false;
                foreach(var reporte in reportes){
                    bool reciente=AvisoReciente(reporte,ahora,reportesInicializados)
                        ||reportesInicializados&&reporte.Inicio<=ahora&&reporte.Fin>ahora;
                    if(RegistrarAviso(reporte.Aviso,reciente?ahora:ahora.AddSeconds(-13),reporte.Fin,reporte.HoraPublicada?(DateTime?)reporte.Inicio:null,reporte.PrioridadFin)&&reciente)nuevo=true;
                }
                if(reportes.Length>0)reportesInicializados=true;
                if(nuevo)SonarAviso();
                ActualizarApariciones(ahora);
            }catch(WebException){}catch(IOException){}
            finally{consultandoAvisos=false;}
        };
        Shown+=(s,e)=>relojAvisos.Start();
        FormClosed+=(s,e)=>{relojAvisos.Dispose();CerrarCampanita();};
    }
    AparicionActiva[] DescargarReportes(){
        var reportes=new List<AparicionActiva>();
        try{
            var principal=(HttpWebRequest)WebRequest.Create("https://mmobreeder.com/");
            principal.Timeout=6500;
            principal.CachePolicy=new RequestCachePolicy(RequestCacheLevel.BypassCache);
            principal.ReadWriteTimeout=6500;
            principal.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            RegistrarSolicitud(principal);
            using(var respuesta=(HttpWebResponse)principal.GetResponse())
            using(var lector=new StreamReader(respuesta.GetResponseStream())){
                var caracteres=new char[750*1024];
                int n=lector.ReadBlock(caracteres,0,caracteres.Length);
                var ventana=InterpretarResumen(new string(caracteres,0,n),DateTime.UtcNow);
                if(ventana!=null)reportes.AddRange(ventana);
            }
        }catch(WebException){}catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
        try{reportes.AddRange(DescargarReportesPika());}
        catch(WebException){}catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
        return reportes.OrderByDescending(r=>r.PrioridadFin).ToArray();
    }
    AparicionActiva[] InterpretarResumen(string html,DateTime ahora){
        var json=new JavaScriptSerializer();
        const string etiqueta="\"initial\":{\"alpha\":";
        var datos=new System.Text.StringBuilder();
        foreach(Match fragmento in Regex.Matches(html,@"self\.__next_f\.push\((\[1,""[^\r\n]*?""\])\)</script>")){
            var piezas=json.Deserialize<object[]>(fragmento.Groups[1].Value);
            if(piezas.Length==2)datos.Append(piezas[1] as string);
        }
        var texto=datos.ToString();
        int indice=texto.IndexOf(etiqueta,StringComparison.Ordinal);
        if(indice<0)return null;
        int inicio=indice+"\"initial\":".Length;
        int nivel=0,fin=inicio;
        bool comillas=false;
        for(;fin<texto.Length;fin++){
            char c=texto[fin];
            if(comillas&&c=='\\'){fin++;continue;}
            if(c=='"')comillas=!comillas;
            if(comillas)continue;
            if(c=='{')nivel++;
            else if(c=='}'&&--nivel==0)break;
        }
        if(fin>=texto.Length)return null;
        var resumen=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(texto.Substring(inicio,fin-inicio+1));
        object alfa,swarm;
        if(!resumen.TryGetValue("alpha",out alfa)||!resumen.TryGetValue("swarms",out swarm))return null;
        var reportes=new List<AparicionActiva>();
        var ultimo=LeerReporteResumen(alfa,true,ahora);
        if(ultimo!=null)reportes.Add(ultimo);
        var lista=swarm as System.Collections.IEnumerable;
        if(lista!=null)foreach(var registro in lista){
            var visto=LeerReporteResumen(registro,false,ahora);
            if(visto!=null)reportes.Add(visto);
        }
        return reportes.ToArray();
    }
    AparicionActiva LeerReporteResumen(object dato,bool alfa,DateTime ahora){
        var fila=dato as Dictionary<string,object>;
        if(fila==null)return null;
        Func<string,string> campo=clave=>{
            object valor;
            return fila.TryGetValue(clave,out valor)?Convert.ToString(valor,CultureInfo.InvariantCulture):"";
        };
        string especie,region=CapitalizarAviso(campo("region")),lugar=campo("location");
        if(region=="Unova")region="Teselia";
        if(!LugaresRegion.ContainsKey(region)||!NombrePublicado(campo("name"),out especie))return null;
        DateTime inicio;
        if(!DateTime.TryParse(campo("seenAt"),CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal,out inicio)||inicio>ahora.AddMinutes(2)||inicio<ahora.AddDays(-7))return null;
        DateTime fin;
        bool finPublicado=DateTime.TryParse(campo("despawnAt"),CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal,out fin)
            &&fin>inicio&&fin<=inicio.AddHours(2);
        if(!finPublicado)fin=inicio.AddMinutes(alfa?75:15);
        string numero=NumeroRuta(lugar);
        lugar=numero!=null?"Ruta "+numero:NombreZona(lugar)??lugar;
        if(lugar.Length==0)lugar="Ubicación sin confirmar";
        object movimientos;
        var publicados=fila.TryGetValue("moveset",out movimientos)?movimientos as System.Collections.IList:null;
        var ataques=publicados!=null&&publicados.Count>0&&publicados.Count<=4
            ?publicados.Cast<object>().OfType<string>().Select(m=>m.Trim()).Where(m=>m.Length>0&&m.Length<=48).ToArray()
            :new string[0];
        if(publicados!=null&&ataques.Length!=publicados.Count)ataques=new string[0];
        return new AparicionActiva(new AvisoAparicion(especie,lugar,region,"",alfa,ataques),fin,ahora,inicio,null,finPublicado?2:1);
    }
    AparicionActiva[] DescargarReportesPika(){
        var solicitud=(HttpWebRequest)WebRequest.Create(ReportesSwarms);
        solicitud.Timeout=6500;
        solicitud.ReadWriteTimeout=6500;
        solicitud.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        solicitud.CachePolicy=new RequestCachePolicy(RequestCacheLevel.BypassCache);
        RegistrarSolicitud(solicitud);
        using(var respuesta=(HttpWebResponse)solicitud.GetResponse())
        using(var lector=new StreamReader(respuesta.GetResponseStream())){
            var ahora=DateTime.UtcNow;
            DateTime fecha;
            int edad;
            int.TryParse(respuesta.Headers["Age"],out edad);
            if(!DateTime.TryParse(respuesta.Headers["Date"],CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal,out fecha))fecha=ahora;
            var publicada=ahora.AddSeconds(-Math.Max(0,edad));
            if(fecha<publicada)publicada=fecha;
            var html=new char[512*1024];
            int caracteres=lector.ReadBlock(html,0,html.Length);
            return InterpretarReportes(new string(html,0,caracteres),publicada,ahora).ToArray();
        }
    }
    bool NombrePublicado(string texto,out string especie){
        texto=texto.Trim();
        if(nombresCombate.TryGetValue(Normalizar(texto),out especie))return true;
        if(!Regex.IsMatch(texto,@"^\p{L}[\p{L}\d .:'’♂♀()\-]{0,47}$"))return false;
        especie=texto;
        return true;
    }
    static string CeldaReporte(string html){
        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html,"<[^>]+>"," ")),@"\s+"," ").Trim();
    }
    IEnumerable<AparicionActiva> InterpretarReportes(string html,DateTime publicada,DateTime ahora){
        var seccion=Regex.Match(html,@"Live reports\s*</h[1-6]>[\s\S]*?<table\b[^>]*>(?<filas>[\s\S]*?)</table>",RegexOptions.IgnoreCase);
        if(!seccion.Success)yield break;
        foreach(Match fila in Regex.Matches(seccion.Groups["filas"].Value,@"<tr\b[^>]*>([\s\S]*?)</tr>",RegexOptions.IgnoreCase)){
            var celdas=Regex.Matches(fila.Groups[1].Value,@"<td\b[^>]*>([\s\S]*?)</td>",RegexOptions.IgnoreCase)
                .Cast<Match>().Select(m=>CeldaReporte(m.Groups[1].Value)).ToArray();
            if(celdas.Length!=4)continue;
            string tipo=Normalizar(celdas[0]);
            bool alfa=Regex.IsMatch(tipo,@"\balpha\b");
            if(!alfa&&!Regex.IsMatch(tipo,@"\bswarm\b"))continue;
            string especie;
            if(!NombrePublicado(celdas[1],out especie))continue;
            var ubicacion=Regex.Match(celdas[2],@"^(.+?)\s*\((Kanto|Johto|Hoenn|Sinnoh|Unova|Teselia)\)$",RegexOptions.IgnoreCase);
            if(!ubicacion.Success)continue;
            string region=CapitalizarAviso(ubicacion.Groups[2].Value.ToLowerInvariant());
            if(region=="Unova")region="Teselia";
            string lugar=ubicacion.Groups[1].Value;
            string prefijo=ubicacion.Groups[2].Value+" ";
            string numero=NumeroRuta(lugar.StartsWith(prefijo,StringComparison.OrdinalIgnoreCase)?lugar.Substring(prefijo.Length):lugar);
            if(numero!=null)lugar="Ruta "+numero;
            else lugar=NombreZona(lugar)??lugar;
            string tiempo=Normalizar(celdas[3]);
            var edad=Regex.Match(tiempo,@"^(\d{1,4})\s+(min(?:ute)?s?|h|hrs?|hours?|sec(?:ond)?s?)\s+ago$");
            int cantidad=0;
            if(tiempo!="just now"&&(!edad.Success||!int.TryParse(edad.Groups[1].Value,out cantidad)))continue;
            string unidad=edad.Groups[2].Value;
            double minutos=unidad.StartsWith("h")?cantidad*60:unidad.StartsWith("s")?cantidad/60.0:cantidad;
            string evento=tipo.Contains("halloween")?"Halloween":tipo.Contains("christmas")||tipo.Contains("holiday")?"Navidad":"";
            var fin=publicada.AddMinutes((alfa?75:15)-minutos);
            if(fin<=ahora.AddDays(-7))continue;
            yield return new AparicionActiva(new AvisoAparicion(especie,lugar,region,evento,alfa),fin,ahora,publicada.AddMinutes(-minutos),null,1);
        }
    }
    IEnumerable<AvisoAparicion> InterpretarAvisos(string texto){
        string normal=Regex.Replace(Normalizar(texto),@"\s+"," ");
        for(int i=0;i<PatronesAvisos.Length;i++){
            foreach(Match m in PatronesAvisos[i].Matches(normal)){
                string lugar=m.Groups["lugar"].Value.Trim(' ','.',',','?');
                if(lugar.Length<2)continue;
                bool alfa=m.Groups["tipo"].Success;
                string especie=m.Groups["especie"].Value.Trim();
                string canonica;
                if(especie.Length>0&&nombresCombate.TryGetValue(especie,out canonica))especie=canonica;
                else if(especie.Length>0)especie=CapitalizarAviso(especie);
                if(!alfa&&especie.Length==0)continue;
                string evento=m.Groups["evento"].Value;
                evento=evento.Contains("halloween")?"Halloween":i==2||evento.Length>0?"Navidad":"";
                string regionIndicada="";
                var r=Regex.Match(lugar,@"(?:^|[(·,]\s*)(kanto|johto|hoenn|sinnoh|teselia|unova)\)?(?:\s*[·:-]\s*|\s+(?=(?:ruta|route)\b)|$)");
                if(r.Success){
                    regionIndicada=r.Groups[1].Value=="unova"?"Teselia":CapitalizarAviso(r.Groups[1].Value);
                    lugar=lugar.Remove(r.Index,r.Length).Trim();
                }
                if(lugar.Length<2)continue;
                string numero=NumeroRuta(lugar);
                if(numero!=null){
                    lugar="Ruta "+numero;
                    regionIndicada=RegionDeRuta(numero,regionIndicada)??"";
                }else{
                    var conocida=NombreZona(lugar);
                    if(conocida!=null){
                        lugar=conocida;
                        if(regionIndicada.Length==0)regionIndicada=RegionDelHud(lugar)??"";
                    }else lugar=CapitalizarAviso(lugar);
                }
                yield return new AvisoAparicion(especie,lugar,regionIndicada,evento,alfa);
            }
        }
    }
    IEnumerable<AvisoAparicion> InterpretarFilasMapa(string texto){
        foreach(string linea in texto.Split('\n')){
            string sinColor=Regex.Replace(Normalizar(linea),@"\[#?[0-9a-f]{6}\]"," ");
            string limpio=Regex.Replace(sinColor,@"[^\p{L}\d.'’♀♂ -]+"," ");
            limpio=Regex.Replace(limpio,@"\s+"," ").Trim();
            limpio=Regex.Replace(limpio,@"\b(?:man[an]da|enjambre)\s+de\s+alfa\s+va[cz][i1l][oa0][\d.]{0,2}\b","manada alfa");
            var fila=FilaMapa.Match(limpio);
            if(!fila.Success)continue;
            bool alfa=fila.Groups["alfa"].Success;
            string especieLeida=fila.Groups["especie"].Value;
            string especie="";
            if(especieLeida.Length>0&&!nombresCombate.TryGetValue(especieLeida,out especie))continue;
            if(!alfa&&especie.Length==0)continue;
            string lugar=fila.Groups["lugar"].Value;
            string regionMapa="";
            var rutaMapa=RutaEnMapa.Match(lugar);
            if(rutaMapa.Success){
                string numero=NumeroRuta("Ruta "+rutaMapa.Groups["numero"].Value);
                if(numero==null)continue;
                regionMapa=CapitalizarAviso(rutaMapa.Groups["region"].Value);
                if(regionMapa=="Unova")regionMapa="Teselia";
                regionMapa=RegionDeRuta(numero,regionMapa)??"";
                lugar="Ruta "+numero;
            }else{
                string cierta=NombreZona(lugar);
                if(cierta==null)cierta=ZonaConErrata(NormalizarZona(lugar));
                if(cierta==null)continue;
                lugar=cierta;
                regionMapa=RegionDelHud(lugar)??"";
            }
            string evento=fila.Groups["evento"].Value;
            evento=evento.Contains("halloween")?"Halloween":evento.Length>0?"Navidad":"";
            yield return new AvisoAparicion(especie,lugar,regionMapa,evento,alfa);
        }
    }
    static Rectangle FranjaMapaLimpia(Rectangle juego){return AreaRelativa(juego,.333,.826,.41,.035);}
    static Rectangle FranjaMapaCompacto(Rectangle juego){return AreaRelativa(juego,.400,.791,.247,.024);}
    static Rectangle FranjaMapa(Rectangle juego){return AreaRelativa(juego,.24,.807,.52,.065);}
    static async Task<string> LeerAlfaMapa(Bitmap imagen){
        using(var resaltada=new Bitmap(imagen.Width,imagen.Height)){
            int rojos=0;
            for(int y=0;y<imagen.Height;y++){
                for(int x=0;x<imagen.Width;x++){
                    var c=imagen.GetPixel(x,y);
                    bool rojo=c.R>=75&&c.R>=c.G+23&&c.R>=c.B+16;
                    if(rojo)rojos++;
                    resaltada.SetPixel(x,y,rojo?Color.Black:Color.White);
                }
            }
            return rojos>=40?await Lectura.Texto(resaltada,3):"";
        }
    }
    internal static DateTime InicioTurnoAlfa(DateTime ahora){
        return ahora.Date.AddHours(6*(ahora.Hour/6));
    }
    internal static DateTime AperturaAlfa(DateTime ahora,bool hayAlfa){
        var inicio=InicioTurnoAlfa(ahora);
        if(hayAlfa||ahora>=inicio.AddMinutes(285))inicio=inicio.AddHours(6);
        return inicio;
    }
    internal static string VentanaAlfa(DateTime ahora,bool hayAlfa){
        var inicio=AperturaAlfa(ahora,hayAlfa);
        string hasta=Hora12(inicio.AddMinutes(285));
        if(inicio<=ahora)return "Ventana abierta hasta "+hasta;
        var espera=inicio-ahora;
        string tramo=Hora12(inicio);
        return string.Format("Próxima ventana {0} · en {1} h {2:00} min",tramo,(int)espera.TotalHours,espera.Minutes);
    }
    internal static string Hora12(DateTime utc){
        var local=utc.ToLocalTime();
        return local.ToString("h:mm",CultureInfo.InvariantCulture)+(local.Hour<12?" a. m.":" p. m.");
    }
    static string CapitalizarAviso(string s){return s.Length==0?s:char.ToUpperInvariant(s[0])+s.Substring(1);}
    async Task LeerAvisosVisibles(Rectangle juego){
        var ahora=DateTime.UtcNow;
        if(!avisosVisibles.Checked||vinculando||juego.IsEmpty||
            ahora<proximaLecturaAvisos||ahora<reintentarLectura)return;
        proximaLecturaAvisos=ahora.AddMilliseconds(550);
        Rectangle area;
        {
            switch(bandaAvisos++%6){
                case 1: area=AreaRelativa(juego,.10,.04,.80,.19);break;
                case 3: area=FranjaMapaCompacto(juego);break;
                case 5: area=AreaRelativa(juego,.14,.49,.72,.21);break;
                default: area=FranjaMapa(juego);break;
            }
        }
        int version=revision;
        string texto;
        try{
            using(var imagen=CapturarArea(area)){
                var solape=Rectangle.Intersect(area,panel.Visible?panel.Bounds:Rectangle.Empty);
                if(!solape.IsEmpty)
                    using(var dibujo=Graphics.FromImage(imagen))
                        dibujo.FillRectangle(Brushes.Black,solape.X-area.X,solape.Y-area.Y,solape.Width,solape.Height);
                texto=area==FranjaMapa(juego)?await Lectura.TextoClaro(imagen,175):await Lectura.Texto(imagen,2,false);
            }
            if(area==FranjaMapa(juego)){
                if(!InterpretarFilasMapa(texto).Any()){
                    var limpia=FranjaMapaLimpia(juego);
                    if(!panel.Visible||!panel.Bounds.IntersectsWith(limpia)){
                        using(var imagen=CapturarArea(limpia))texto+="\n"+await Lectura.TextoClaro(imagen,145);
                    }
                }
                var bandaAlfa=AreaRelativa(juego,.275,.811,.49,.039);
                using(var imagen=CapturarArea(bandaAlfa))
                    texto+="\n"+await LeerAlfaMapa(imagen);
            }
        }catch(Lectura.OcrNoDisponible){return;}
         catch(System.ComponentModel.Win32Exception){return;}
         catch(System.Runtime.InteropServices.ExternalException){return;}
        if(!SigueEnJuego(juego,version)||!avisosVisibles.Checked)return;
        foreach(var anterior in vistosEnPantalla.Where(x=>x.Value.AddSeconds(25)<=ahora).Select(x=>x.Key).ToArray())
            vistosEnPantalla.Remove(anterior);
        foreach(var aviso in InterpretarFilasMapa(texto).Concat(InterpretarAvisos(texto))){
            bool repetido=vistosEnPantalla.ContainsKey(aviso.Clave);
            vistosEnPantalla[aviso.Clave]=ahora;
            if(!repetido&&RegistrarAviso(aviso,ahora,ahora.AddMinutes(aviso.Alfa?75:15)))SonarAviso();
        }
        ActualizarApariciones(DateTime.UtcNow);
    }
    void ActualizarApariciones(DateTime ahora){
        foreach(var clave in aparicionesActivas.Where(x=>x.Value.Inicio.AddDays(7)<=ahora).Select(x=>x.Key).ToArray())
            aparicionesActivas.Remove(clave);
        var orden=aparicionesActivas.Values.OrderByDescending(x=>x.Inicio).ToArray();
        panel.MostrarApariciones(orden.Take(80).ToArray(),ahora);
    }
    bool RegistrarAviso(AvisoAparicion aviso,DateTime ahora,DateTime fin,DateTime? inicio=null,int prioridadFin=0){
        if(fin<=ahora.AddDays(-7))return false;
        var anterior=aparicionesActivas.Values.FirstOrDefault(x=>(inicio.HasValue
            ? Math.Abs((x.Inicio-inicio.Value).TotalMinutes)<5
                ||!x.HoraPublicada&&inicio.Value<=x.Inicio&&fin.AddMinutes(2)>x.Inicio
            : x.Fin.AddMinutes(5)>ahora)
            &&x.Aviso.Clase==aviso.Clase&&Normalizar(x.Aviso.Lugar)==Normalizar(aviso.Lugar)
            &&(x.Aviso.Region.Length==0||aviso.Region.Length==0||x.Aviso.Region==aviso.Region)
            &&(x.Aviso.Especie.Length==0||aviso.Especie.Length==0||x.Aviso.Especie==aviso.Especie));
        if(anterior!=null){
            bool actualizarFin=inicio.HasValue&&(prioridadFin>anterior.PrioridadFin||!anterior.HoraPublicada
                ||(prioridadFin==2&&anterior.PrioridadFin==2&&inicio.Value==anterior.Inicio&&fin!=anterior.Fin));
            if(actualizarFin||(aviso.Especie.Length>anterior.Aviso.Especie.Length
                ||aviso.Region.Length>anterior.Aviso.Region.Length||aviso.Evento.Length>anterior.Aviso.Evento.Length
                ||aviso.Ataques.Length>anterior.Aviso.Ataques.Length)){
                var completo=new AvisoAparicion(anterior.Aviso.Especie.Length==0?aviso.Especie:anterior.Aviso.Especie,
                    anterior.Aviso.Lugar,anterior.Aviso.Region.Length==0?aviso.Region:anterior.Aviso.Region,
                    anterior.Aviso.Evento.Length==0?aviso.Evento:anterior.Aviso.Evento,aviso.Alfa,
                    aviso.Ataques.Length>anterior.Aviso.Ataques.Length?aviso.Ataques:anterior.Aviso.Ataques);
                aparicionesActivas.Remove(ClaveReporte(anterior));
                var actualizado=new AparicionActiva(completo,actualizarFin?fin:anterior.Fin,anterior.Recibido,
                    actualizarFin?inicio:(anterior.HoraPublicada?(DateTime?)anterior.Inicio:null),anterior.Inicio,
                    actualizarFin?prioridadFin:anterior.PrioridadFin);
                aparicionesActivas[ClaveReporte(actualizado)]=actualizado;
            }
            return false;
        }
        var entrante=new AparicionActiva(aviso,fin,ahora,inicio,null,prioridadFin);
        aparicionesActivas[ClaveReporte(entrante)]=entrante;
        return true;
    }
    static string ClaveReporte(AparicionActiva reporte){
        return reporte.Aviso.Clave+"|"+reporte.Inicio.Ticks.ToString(CultureInfo.InvariantCulture);
    }
    static int PicoCampanita(int nivel){
        using(var reproductor=PrepararCampanita(nivel))
        using(var contenido=reproductor.Stream)
        using(var lector=new BinaryReader(contenido)){
            contenido.Position=44;
            int pico=0;
            while(contenido.Position<contenido.Length)pico=Math.Max(pico,Math.Abs((int)lector.ReadInt16()));
            return pico;
        }
    }
    int ProbarAvisos(string capturaMapa=null){
        reloj.Stop();
        const string muestra="¡Una manada de Snorlax ha sido vista cerca de Cueva Celeste!\n"
            +"¡Una manada Alfa ha sido descubierta cerca de Ruta 218!\n"
            +"A Holiday Swarm of Delibird has been spotted near\nJohto Route 45!\n"
            +"A Halloween Swarm of Murkrow has been spotted near Unova Route 16!\n"
            +"Nuestros Starmie ayudantes han escapado y se encuentran en multitudes alrededor deCiudad Carmín.";
        var detectados=InterpretarAvisos(muestra).ToArray();
        if(detectados.Length!=5||
            !detectados.Any(a=>a.Especie=="Snorlax"&&a.Region=="Kanto"&&a.Evento=="")||
            !detectados.Any(a=>a.Alfa&&a.Especie==""&&a.Region=="Sinnoh")||
            !detectados.Any(a=>a.Especie=="Delibird"&&a.Region=="Johto"&&a.Evento=="Navidad")||
            !detectados.Any(a=>a.Especie=="Murkrow"&&a.Region=="Teselia"&&a.Evento=="Halloween")||
            !detectados.Any(a=>a.Especie=="Starmie"&&a.Lugar=="Ciudad Carmín"&&a.Evento=="Navidad"))return 41;
        if(InterpretarAvisos("Horda · Hierba ×5 / Capturado").Any())return 42;
        var alfaVacio=InterpretarFilasMapa("Mannda de Alfa vazi04 EN Mante Pírico").SingleOrDefault();
        if(alfaVacio==null||!alfaVacio.Alfa||alfaVacio.Especie.Length!=0||alfaVacio.Lugar!="Monte Pírico"
            ||alfaVacio.Region!="Hoenn")return 50;
        var muestraUtc=new DateTime(2026,12,8,17,1,0,DateTimeKind.Utc);
        if(InicioTurnoAlfa(muestraUtc).Hour!=12||!VentanaAlfa(muestraUtc,false).Contains("0 h 59 min")
            ||!VentanaAlfa(muestraUtc.AddHours(2),false).StartsWith("Ventana abierta"))return 51;
        const string mapaCombusken="[#E6B422]▶Manada de Combusken ◀ EN ▶ Ruta 114 ◀";
        var mapa=InterpretarFilasMapa(mapaCombusken+"\nAlpha Swarm of Tauros IN Route 39").ToArray();
        if(mapa.Length!=2||mapa[0].Especie!="Combusken"||mapa[0].Lugar!="Ruta 114"||mapa[0].Region!="Hoenn"
            ||!mapa[1].Alfa||mapa[1].Especie!="Tauros"||mapa[1].Region!="Johto"
            ||InterpretarFilasMapa("Horda de Combusken en Ruta 114").Any())return 48;
        string[] islas={"Isla Hierro","One Island","Two Island","Three Island","Four Island","Five Island","Six Island","Seven Island","Whirl Islands","Seafoam Islands"};
        for(int i=0;i<islas.Length;i++){
            var textoMapa="[#E6B422]▶Manada de Lucario ◀ EN ▶ "+islas[i]+" ◀";
            var leida=InterpretarFilasMapa(textoMapa).SingleOrDefault();
            if(leida==null||leida.Especie!="Lucario"||leida.Alfa||leida.Region!=(i==0?"Sinnoh":i==8?"Johto":"Kanto"))return 58;
        }
        var regionesMapa=InterpretarFilasMapa("Manada de Lucario EN Ruta 114\nManada de Lucario EN Johto Route 39\nManada de Lucario EN Unova Route 16").Select(a=>a.Region);
        if(!regionesMapa.SequenceEqual(new[]{"Hoenn","Johto","Teselia"}))return 59;
        if(capturaMapa!=null){
            using(var pantalla=new Bitmap(capturaMapa)){
                var juego=new Rectangle(0,29,pantalla.Width,pantalla.Height-89);
                bool encontrado=false;
                foreach(var banda in new[]{FranjaMapa(juego),FranjaMapaLimpia(juego),FranjaMapaCompacto(juego)}){
                    using(var recorte=pantalla.Clone(banda,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
                        var lectura=banda==FranjaMapa(juego)?Lectura.TextoClaro(recorte,175):banda==FranjaMapaLimpia(juego)?Lectura.TextoClaro(recorte,145):Lectura.Texto(recorte,2);
                        var limite=DateTime.UtcNow.AddSeconds(10);
                        while(!lectura.IsCompleted&&DateTime.UtcNow<limite){
                            Application.DoEvents();System.Threading.Thread.Sleep(10);
                        }
                        if(!lectura.IsCompleted)return 49;
                        string leido=lectura.GetAwaiter().GetResult();
                        encontrado=InterpretarFilasMapa(leido).Any(a=>
                            a.Especie=="Combusken"&&a.Lugar=="Ruta 114"&&a.Region=="Hoenn"
                            ||a.Especie=="Venusaur"&&a.Lugar=="Bosque Baya"&&a.Region=="Kanto"
                            ||!a.Alfa&&a.Especie=="Lucario"&&a.Lugar=="Isla Hierro"&&a.Region=="Sinnoh");
                    }
                    if(encontrado)break;
                }
                if(!encontrado)return 49;
            }
        }
        var ahora=DateTime.UtcNow;
        if(!RegistrarAviso(detectados[0],ahora,ahora.AddMinutes(15))||
            RegistrarAviso(detectados[0],ahora.AddMinutes(1),ahora.AddMinutes(16))||
            aparicionesActivas.Values.Single().Fin!=ahora.AddMinutes(15)||
            !RegistrarAviso(detectados[0],ahora.AddMinutes(22),ahora.AddMinutes(37)))return 43;
        const string html="<h2><i></i> Live reports</h2><div><table class=\"data-table\"><tbody>"
            +"<tr><td>Swarm</td><td>Duskull</td><td><a>Unova Route 14</a> (Unova)</td><td>2 min ago</td></tr>"
            +"<tr><td>Alpha</td><td>Tauros</td><td>Route 39 (Johto)</td><td>1 h ago</td></tr>"
            +"<tr><td>Halloween Swarm</td><td>Murkrow</td><td>Route 16 (Kanto)</td><td>just now</td></tr>"
            +"<tr><td>Swarm</td><td>Snorlax</td><td>Route 16 (Kanto)</td><td>25 min ago</td></tr>"
            +"<tr><td>Swarm</td><td>Lucario</td><td>Iron Island (Sinnoh)</td><td>2 min ago</td></tr>"
            +"</tbody></table>";
        var reportes=InterpretarReportes(html,ahora.AddMinutes(-1),ahora).ToArray();
        if(reportes.Length!=5||reportes[4].Aviso.Alfa||reportes[4].Aviso.Especie!="Lucario"||reportes[4].Aviso.Lugar!="Isla Hierro"||reportes[4].Aviso.Region!="Sinnoh"||reportes[0].Aviso.Region!="Teselia"||reportes[0].Aviso.Lugar!="Ruta 14"
            ||reportes[0].Fin!=ahora.AddMinutes(12)||reportes[1].Fin!=ahora.AddMinutes(14)
            ||reportes[2].Aviso.Evento!="Halloween"||InterpretarReportes(html,ahora.AddDays(-8),ahora).Any())return 45;
        var inicioMonferno=new DateTime(2026,12,15,6,12,2,DateTimeKind.Utc);
        var finMonferno=inicioMonferno.AddMinutes(15);
        var captura=inicioMonferno.AddMinutes(22);
        var monferno=LeerReporteResumen(new Dictionary<string,object>{
            {"name","Monferno"},{"region","Sinnoh"},{"location","Route 211"},
            {"seenAt",inicioMonferno.ToString("o")},{"despawnAt",finMonferno.ToString("o")}
        },false,captura);
        if(monferno==null||monferno.Fin!=finMonferno||monferno.PrioridadFin!=2)return 52;
        if(!AvisoReciente(monferno,inicioMonferno.AddSeconds(30),false)||
            AvisoReciente(monferno,inicioMonferno.AddMinutes(2),false)||
            !AvisoReciente(monferno,inicioMonferno.AddMinutes(2),true)||
            AvisoReciente(monferno,finMonferno,true)||AvisoReciente(monferno,inicioMonferno.AddSeconds(-1),true))return 56;
        sonidoAviso.Load();
        if(sonidoAviso.Stream==null||sonidoAviso.Stream.Length<=44||
            PicoCampanita(0)!=0||PicoCampanita(25)<=0||PicoCampanita(100)<3*PicoCampanita(25))return 57;
        aparicionesActivas.Clear();
        RegistrarAviso(monferno.Aviso,finMonferno.AddMinutes(-1),finMonferno,monferno.Inicio,2);
        var otro=new AvisoAparicion("Plusle","Ruta 5","Teselia","",false);
        RegistrarAviso(otro,finMonferno.AddMinutes(-1),finMonferno.AddMinutes(9),inicioMonferno.AddMinutes(9),2);
        RegistrarAviso(monferno.Aviso,finMonferno,finMonferno.AddMinutes(1),monferno.Inicio.AddMinutes(1),1);
        if(aparicionesActivas.Values.Single(a=>a.Aviso.Especie=="Monferno").Fin!=finMonferno)return 53;
        if(!panel.ProbarCaducidad(aparicionesActivas.Values.ToArray(),finMonferno))return 54;
        RegistrarAviso(monferno.Aviso,finMonferno,finMonferno.AddMinutes(2),monferno.Inicio,2);
        if(aparicionesActivas.Values.Single(a=>a.Aviso.Especie=="Monferno").Fin!=finMonferno.AddMinutes(2))return 55;
        aparicionesActivas.Clear();
        panel.MomentoPvP();
        panel.MostrarApariciones(reportes,ahora);
        if(!panel.ProbarApariciones())return 46;
        panel.MostrarApariciones(new AparicionActiva[0],ahora.AddMinutes(80));
        if(!panel.ProbarSinApariciones())return 47;
        using(var imagen=new Bitmap(760,95)){
            using(var dibujo=Graphics.FromImage(imagen))
            using(var fuente=new Font("Segoe UI",19)){
                dibujo.Clear(Color.White);
                dibujo.DrawString("An alpha swarm has been spotted near Route 218!",fuente,Brushes.Black,10,22);
            }
            var lectura=Lectura.Texto(imagen);
            var limite=DateTime.UtcNow.AddSeconds(10);
            while(!lectura.IsCompleted&&DateTime.UtcNow<limite){
                Application.DoEvents();System.Threading.Thread.Sleep(10);
            }
            if(!lectura.IsCompleted||!InterpretarAvisos(lectura.GetAwaiter().GetResult()).Any(a=>a.Alfa&&a.Lugar=="Ruta 218"))return 44;
        }
        return 0;
    }
}
