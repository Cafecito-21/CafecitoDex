using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed class LecturaZona {
    internal string Ciudad { get; private set; }
    internal string Numero { get; private set; }
    internal int Hora { get; private set; }
    internal string Estacion { get; private set; }
    string region, candidata;
    DateTime vista, vistaCandidata;
    static readonly TimeSpan VentanaConfirmacion=TimeSpan.FromSeconds(3);
    internal LecturaZona(){Hora=-1;}
    internal void Reiniciar(){
        Ciudad=null;Numero=null;Hora=-1;Estacion=null;region=null;candidata=null;
    }
    internal void Pausar(){candidata=null;}
    internal bool TieneZona { get { return Ciudad!=null||Numero!=null; } }
    internal bool Pendiente(DateTime ahora){return TieneZona&&ahora-vista>=TimeSpan.FromSeconds(4);}
    internal void MantenerEnCombate(DateTime ahora){if(TieneZona&&!Pendiente(ahora))vista=ahora;}

    internal void Actualizar(string nuevaRegion,string ciudad,string numero,int hora,string estacion,DateTime ahora,bool manual=false){
        if(region!=nuevaRegion){
            region=nuevaRegion;Ciudad=null;Numero=null;Hora=-1;Estacion=null;candidata=null;
        }
        if(hora>=0)Hora=hora;
        if(estacion!=null)Estacion=estacion;
        string zona=numero??ciudad;
        if(zona==null)return;

        bool mismaZona=Numero==numero&&Ciudad==ciudad;
        if(!mismaZona&&TieneZona&&!manual&&(candidata!=zona||ahora-vistaCandidata>VentanaConfirmacion)){
            candidata=zona;vistaCandidata=ahora;
            return;
        }
        Ciudad=ciudad;Numero=numero;vista=ahora;candidata=null;
    }
}

internal sealed partial class Dex {
    readonly LecturaZona lecturaZona=new LecturaZona();
    string metodo="Todos",zonaAnterior="";
    static bool EsPesca(string nombre){return nombre=="Caña vieja"||nombre=="Caña buena"||nombre=="Supercaña";}
    static string Normalizar(string texto){
        return string.Concat(texto.Normalize(NormalizationForm.FormD)
            .Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)).ToLowerInvariant();
    }
    static readonly string[][] Ubicaciones=CargarUbicaciones();
    static string[][] CargarUbicaciones(){
        string ruta=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ubicaciones.tsv");
        if(!File.Exists(ruta))return new string[0][];
        return File.ReadLines(ruta,Encoding.UTF8).Select(l=>l.Split('\t')).Where(f=>f.Length==3)
            .OrderByDescending(f=>f[2].Length).ToArray();
    }
    static readonly Regex TipoZona=new Regex(@"\s+(?:SUBTERR[ÁA]NE[O0]|SUBTERRANEAN|UNDERGROUND|SUBMARINO|UNDERWATER|CAVE|VILLA|CIUDAD|CITY|TOWN|EXTERIOR|OUTDOOR|INDOOR|INTERIOR|ADENTRO|BOSQUE|FOREST|MONTAÑA|MOUNTAIN|EDIFICIO|BUILDING|ISLA|ISLAND|LAGO|LAKE|MAR|SEA|DUNGEON)(?=\s*[·•|:.-]?\s*(?:(?:CH|CANAL|CHANNEL)\b|$))",RegexOptions.IgnoreCase);
    static string PrimeraLinea(string texto){
        return texto.Split('\n').Select(l=>l.Trim()).FirstOrDefault(l=>l.Length>2)??"";
    }
    static string NormalizarZona(string zona){
        return Regex.Replace(Normalizar(zona).Replace('’','\''),@"[^\p{L}\d]+"," ").Trim();
    }
    static bool UnaLetraDistinta(string izquierda,string derecha){
        if(izquierda.Length!=derecha.Length)return false;
        int distintas=0;
        for(int i=0;i<izquierda.Length;i++){
            if(izquierda[i]!=derecha[i]&&++distintas>1)return false;
        }
        return distintas==1;
    }
    static string ZonaConErrata(string clave){
        string compacto=clave.Replace(" ","");
        if(compacto.Length<10)return null;
        var parecidas=Ubicaciones.Where(f=>{
            string candidata=f[2].Replace(" ","");
            return candidata==compacto||UnaLetraDistinta(candidata,compacto);
        }).Select(f=>f[1]).Distinct().Take(2).ToArray();
        return parecidas.Length==1?parecidas[0]:null;
    }
    static readonly string[][] Subzonas=CargarSubzonas();
    static string[][] CargarSubzonas(){
        string archivo=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"subzonas.tsv");
        return File.Exists(archivo)
            ?File.ReadLines(archivo,Encoding.UTF8).Select(l=>l.Split('\t')).Where(f=>f.Length==4).ToArray()
            :new string[0][];
    }
    static string SubzonaNormalizada(string texto){
        string clave=NormalizarZona(texto);
        var piso=Regex.Match(clave,@"^(?:(ss|[b8s])\s*)?([1-9][0-9]?|[il])\s*[fp](?:\s+(.*))?$");
        if(!piso.Success)return clave;
        string numero=piso.Groups[2].Value;
        string direccion=piso.Groups[3].Value;
        return (piso.Groups[1].Success?"b":"")+(numero=="i"||numero=="l"?"1":numero)+"f"
            +(direccion.Length==0?"":" "+direccion);
    }
    static string ResolverSubzona(string region,string zona){
        int parentesis=zona.IndexOf('(');
        if(parentesis<0)return zona;
        string nombre=zona.Substring(0,parentesis).Trim();
        string piso=SubzonaNormalizada(zona.Substring(parentesis));
        var coincidencia=Subzonas.FirstOrDefault(f=>f[0]==region&&f[1]==nombre&&f[2]==piso);
        return coincidencia==null?zona:coincidencia[3];
    }
    static string NombreZona(string texto){
        string primera=PrimeraLinea(texto);
        if(primera.Length==0||NumeroRuta(primera)!=null)return null;
        var submarina=Regex.Match(NormalizarZona(primera),@"^(?:bajo e[il] agua|underwater)\s+(?:ruta|route)\s+([1il][0-3][0-9])\b");
        if(submarina.Success)return "Bajo el agua (Ruta "+NumeroRuta("Ruta "+submarina.Groups[1].Value)+")";
        var rutaConNombre=Regex.Match(primera,@"^(.+?)\s+(?:ruta|route)\s*[^\p{L}\d]*(?:(?:ch|canal|channel)\s*\d+)?$",RegexOptions.IgnoreCase);
        if(rutaConNombre.Success){
            var nombreRuta=Ubicaciones.FirstOrDefault(f=>f[2]==NormalizarZona(rutaConNombre.Groups[1].Value));
            if(nombreRuta!=null)return nombreRuta[1];
        }
        var tipo=TipoZona.Match(primera);
        string rotulo=tipo.Success?primera.Substring(0,tipo.Index):primera;
        string exteriorPlateado=NormalizarZona(rotulo);
        if(Regex.IsMatch(exteriorPlateado,@"^(?:monte platead[o0]|mt silver)\s+(?:(?:zona|area)\s+(?:extern[ao]|exterior)|outside|exterior|outer area)(?:\s+(?:ch|canal|channel)\s*\d+)?$"))
            return "Monte Plateado (Exterior)";
        var sufijoExplicito=Regex.Match(rotulo,@"\s+((?:ss|[b8s])?\s*(?:[1-9][0-9]?|[il])\s*[fp](?:\s+(?:norte|sur|este|oeste|north|south|east|west))?)\s*$",RegexOptions.IgnoreCase);
        if(rotulo.IndexOf('(')<0&&sufijoExplicito.Success)
            rotulo=rotulo.Substring(0,sufijoExplicito.Index)+" ("+sufijoExplicito.Groups[1].Value+")";
        if(rotulo.IndexOf('(')<0){
            var parcial=Regex.Match(rotulo,@"^(.+?)\s+[fbp]\s*$",RegexOptions.IgnoreCase);
            if(parcial.Success&&Ubicaciones.Any(f=>f[2]==NormalizarZona(parcial.Groups[1].Value)))
                rotulo=parcial.Groups[1].Value+" (F)";
        }
        int parentesis=rotulo.IndexOf('(');
        string baseNombre=parentesis<0?rotulo:rotulo.Substring(0,parentesis);
        string clave=NormalizarZona(baseNombre);
        var conocida=Ubicaciones.FirstOrDefault(f=>f[2]==clave);
        if(conocida==null&&tipo.Success){
            var completa=Regex.Replace(primera,@"\s*[·•|]?\s*(?:CH|CANAL|CHANNEL)\s*\d+.*$","",RegexOptions.IgnoreCase);
            conocida=Ubicaciones.FirstOrDefault(f=>f[2]==NormalizarZona(completa));
        }
        if(conocida==null&&tipo.Success){
            string corregida=ZonaConErrata(clave);
            if(corregida!=null)conocida=Ubicaciones.First(f=>f[1]==corregida);
        }
        if(conocida==null&&parentesis<0&&!tipo.Success){
            var sinCanal=Regex.Replace(rotulo,@"\s*[·•|]?\s*(?:CH|CANAL|CHANNEL)\s*\d+.*$","",RegexOptions.IgnoreCase);
            conocida=Ubicaciones.FirstOrDefault(f=>f[2]==NormalizarZona(sinCanal));
        }
        if(conocida==null&&!tipo.Success)return null;
        if(clave.Length<3||!char.IsLetter(clave[0]))return null;
        string nombre=conocida==null?baseNombre.Trim():conocida[1];
        if(parentesis<0)return nombre;
        string sufijo=rotulo.Substring(parentesis);
        var subzona=Regex.Match(sufijo,@"^\(\s*([^()]{1,45}?)\s*\)");
        if(!subzona.Success)return nombre;
        string sub=subzona.Groups[1].Value.Trim();
        string claveSub=SubzonaNormalizada(sub);
        var piso=Regex.Match(claveSub,@"^(b?[1-9][0-9]?f)(?: (.*))?$");
        if(piso.Success){
            string direccion=piso.Groups[2].Value;
            if(direccion=="north")direccion="norte";else if(direccion=="south")direccion="sur";
            if(direccion=="east")direccion="este";else if(direccion=="west")direccion="oeste";
            sub=piso.Groups[1].Value.ToUpperInvariant()+(direccion.Length==0?"":" "+char.ToUpperInvariant(direccion[0])+direccion.Substring(1));
        }
        return nombre+" ("+sub+")";
    }
    static bool EsSubterraneo(string zona){
        return zona!=null&&Regex.IsMatch(Normalizar(zona),@"\b(?:cueva|caverna|gruta|tunel|cave|cavern|tunnel)\b");
    }
    static int ColumnaHora(string texto){
        var hora=Regex.Match(texto,@"\b([01]?[0-9]|2[0-3])\s*[:.]\s*[0-5][0-9]\b");
        if(!hora.Success)return -1;
        int h=int.Parse(hora.Groups[1].Value);
        return h>=21||h<4?7:h<11?5:6;
    }
    static string Estacion(string texto){
        var estaciones=new[]{"Primavera","Verano","Otoño","Invierno"};
        var m=Regex.Match(Normalizar(texto),@"\b(primavera|verano|otono|invierno|spring|summer|autumn|winter)\b");
        if(!m.Success)return null;
        return estaciones[Array.IndexOf(new[]{"primavera","verano","otono","invierno","spring","summer","autumn","winter"},m.Value)%4];
    }
    static string DetectarCana(string texto){
        string normal=Normalizar(texto);
        if(!Regex.IsMatch(normal,@"\b(?:pescando|fishing|has usado|used|lanza(?:ste)? la)\b"))return null;
        if(Regex.IsMatch(normal,@"\b(?:cana vieja|old rod)\b"))return "Caña vieja";
        if(Regex.IsMatch(normal,@"\b(?:cana buena|good rod)\b"))return "Caña buena";
        if(Regex.IsMatch(normal,@"\b(?:super\s*cana|super rod)\b"))return "Supercaña";
        return null;
    }
    static bool CoincideMetodo(string[] fila,string metodo){
        bool esSenuelo=fila[5]=="Señuelo"||fila[6]=="Señuelo"||fila[7]=="Señuelo";
        bool especial=fila[3]=="Sombra"||esSenuelo||fila[3]=="Golpe Roca";
        if(metodo=="Señuelo")return esSenuelo;
        if(metodo=="Todos")return true;
        if(metodo=="Especiales")return especial;
        if(metodo=="Hordas")return TamanoHorda(fila[3])>0;
        return !especial&&fila[3]==metodo;
    }
    static bool RutaCompatible(string numero,string region){
        int n=int.Parse(numero);
        switch(region){
            case "Kanto": return n>=1&&n<=25;
            case "Teselia": return n>=1&&n<=18;
            case "Johto": return n>=26&&n<=48;
            case "Hoenn": return n>=101&&n<=134;
            case "Sinnoh": return n>=201&&n<=230;
            default: return false;
        }
    }
    static readonly Dictionary<string,string> LugaresRegion=new Dictionary<string,string>{
        {"Kanto","pueblo paleta|ciudad verde|ciudad plateada|ciudad celeste|ciudad carmin|ciudad azulona|ciudad fucsia|ciudad azafran|isla canela|pueblo lavanda|pallet town|viridian city|pewter city|cerulean city|vermilion city|celadon city|fuchsia city|saffron city|cinnabar island|lavender town"},
        {"Johto","pueblo primavera|ciudad cerezo|ciudad malva|pueblo azalea|ciudad trigal|ciudad iris|ciudad olivo|ciudad orquidea|pueblo caoba|ciudad endrino|new bark town|cherrygrove city|violet city|azalea town|goldenrod city|ecruteak city|olivine city|cianwood city|mahogany town|blackthorn city"},
        {"Hoenn","villa raiz|pueblo escaso|ciudad petalia|ciudad ferrica|ciudad portual|ciudad malvalona|pueblo verdegal|pueblo pardal|ciudad arborada|ciudad calagua|ciudad algaria|ciudad arrecipolis|pueblo oromar|ciudad colosalia|littleroot town|oldale town|petalburg city|rustboro city|slateport city|mauville city|verdanturf town|fallarbor town|fortree city|lilycove city|mossdeep city|sootopolis city|pacifidlog town|ever grande city"},
        {"Sinnoh","pueblo hojaverde|pueblo arena|ciudad jubileo|ciudad pirita|pueblo aromaflor|ciudad vetusta|ciudad corazon|pueblo sosiego|ciudad rocavelo|ciudad pradera|ciudad canal|ciudad puntaneva|ciudad marina|twinleaf town|sandgem town|jubilife city|oreburgh city|floaroma town|eterna city|hearthome city|solaceon town|veilstone city|pastoria city|canalave city|snowpoint city|sunyshore city"},
        {"Teselia","pueblo arcilla|pueblo terracota|ciudad gres|ciudad esmalte|ciudad porcelana|ciudad mayolica|ciudad fayenza|ciudad loza|ciudad teja|ciudad caolin|pueblo ladrillo|pueblo arenisca|nuvema town|accumula town|striaton city|nacrene city|castelia city|nimbasa city|driftveil city|mistralton city|icirrus city|opelucid city|lacunosa town|undella town"}
    };
    static readonly Regex RotuloRegion=new Regex(
        @"^(?:(?:region(?: actual)?|regiao)\s*(?:[:•-]\s*|\s+)|(?:mapa de|town map of)\s+)?(?<region>kanto|johto|hoenn|sinnoh|teselia|unova)(?:$|\s*$|\s*[-–—•:|]\s*.*$|\s+(?:ruta|route)\s+\d+\b.*$)");
    static string RegionExplicita(string texto){
        var leida=RotuloRegion.Match(Normalizar(PrimeraLinea(texto)));
        if(!leida.Success)return null;
        string valor=leida.Groups["region"].Value;
        return valor=="unova"?"Teselia":char.ToUpperInvariant(valor[0])+valor.Substring(1);
    }
    static string RegionDelHud(string texto){
        return RegionExplicita(texto)??RegionDeLugar(NombreZona(texto));
    }
    static readonly Dictionary<string,string[]> RegionesPorLugar=Ubicaciones
        .SelectMany(f=>new[]{new{Clave=f[2],Region=f[0]},new{Clave=NormalizarZona(f[1]),Region=f[0]}})
        .GroupBy(f=>f.Clave).ToDictionary(g=>g.Key,g=>g.Select(f=>f.Region).Distinct().ToArray());
    static string RegionDeLugar(string nombre){
        if(nombre==null)return null;
        string clave=NormalizarZona(nombre.Split('(')[0]);
        string[] posibles;
        if(RegionesPorLugar.TryGetValue(clave,out posibles))return posibles.Length==1?posibles[0]:null;
        return LugaresRegion.Where(p=>p.Value.Split('|').Any(l=>l==clave)).Select(p=>p.Key).FirstOrDefault();
    }
    static string RegionDeRuta(string numero,string actual){
        if(numero==null)return actual;
        var regiones=LugaresRegion.Keys.Where(r=>RutaCompatible(numero,r)).ToArray();
        if(regiones.Length==1)return regiones[0];
        return regiones.Contains(actual)?actual:null;
    }
    void RegionPorRival(string rival,int nivel){
        if(region.SelectedIndex>=0||ultimaRutaLegible==null||rival==null||nivel<=0)return;
        var regiones=LugaresRegion.Keys.Where(r=>{
            string[][] zona;
            return catalogoPorZona.TryGetValue(r+"|"+ultimaRutaLegible,out zona)&&zona.Any(f=>{
                if(!string.Equals(f[2],rival,StringComparison.OrdinalIgnoreCase))return false;
                var rango=Regex.Matches(f[4],@"\d+").Cast<Match>().Select(m=>int.Parse(m.Value)).ToArray();
                return rango.Length>0&&nivel>=rango[0]&&nivel<=rango[rango.Length-1];
            });
        }).ToArray();
        if(regiones.Length==1)ConfirmarRegion(regiones[0]);
    }
    string ultimaRutaLegible;
    void ConfirmarRegion(string valor){
        if(!string.IsNullOrEmpty(valor)&&valor!=region.Text){
            region.SelectedItem=valor;
        }
    }
    string ResolverRuta(string lectura,string alternativa){
        if(lectura!=null&&RutaCompatible(lectura,region.Text))return lectura;
        if(alternativa!=null&&RutaCompatible(alternativa,region.Text))return alternativa;
        if(lectura==null)return alternativa;
        var candidatas=Enumerable.Range(1,lectura.Length-1)
            .Where(i=>lectura[i]==lectura[i-1])
            .Select(i=>lectura.Remove(i,1))
            .Distinct()
            .Where(n=>RutaCompatible(n,region.Text)&&ruta.Items.Contains(n))
            .ToArray();
        return candidatas.Length==1?candidatas[0]:lectura;
    }
    static int TamanoHorda(string metodo){
        if(!metodo.StartsWith("Horda",StringComparison.Ordinal))return 0;
        if(metodo.Contains("×5"))return 5;
        return metodo.Contains("×3")?3:0;
    }
    static bool PorcentajeDisponible(string valor){
        if(string.IsNullOrWhiteSpace(valor))return false;
        switch(valor.Trim()){
            case "-":case "—":case "–":case "0%":case "0":return false;
            default:return true;
        }
    }
    static string[][] Filtrar(string[][] filas,string metodo,int hora,string estacion){
        return filas.Where(f=>CoincideMetodo(f,metodo)
            && (estacion==null||f[8]=="Todo el año"||f[8].Split(',').Any(x=>x.Trim()==estacion))
            && (hora<0||(metodo=="Señuelo"?f[hora]=="Señuelo":PorcentajeDisponible(f[hora]))))
            .OrderByDescending(f=>metodo=="Hordas"?TamanoHorda(f[3]):0)
            .Select(f=>new[]{f[2], f[3], metodo=="Señuelo"?"Señuelo":hora<0?"":f[hora]})
            .GroupBy(f=>new{Nombre=f[0],Metodo=f[1],Señuelo=f[2]=="Señuelo"})
            .Select(g=>new[]{g.Key.Nombre,
                (metodo=="Señuelo"?g.Key.Metodo+" · ":(metodo=="Hordas"||metodo=="Todos")&&!g.Key.Señuelo?
                    (metodo=="Hordas"?g.Key.Metodo.Replace("Horda · ","").Replace("Horda con ",""):g.Key.Metodo)+" · ":"")+
                string.Join(" / ",g.Select(f=>f[2]).Where(x=>x.Length>0).Distinct())})
            .ToArray();
    }
    static string BaseZona(string zona){
        return zona==null?null:zona.Split('(')[0].Trim();
    }
    static bool DesglosaPisos(string nombre,string region){
        return nombre!=null&&Subzonas.Any(f=>(string.IsNullOrEmpty(region)||f[0]==region)&&f[1]==nombre);
    }
    static bool PisoCatalogado(string leido,string region){
        if(leido==null||leido.IndexOf('(')<0)return false;
        string nombre=BaseZona(leido), piso=SubzonaNormalizada(leido.Substring(leido.IndexOf('(')));
        return Subzonas.Any(f=>(string.IsNullOrEmpty(region)||f[0]==region)&&f[1]==nombre&&f[2]==piso);
    }
    static bool PuedeSerPisoDudoso(string leido,string confirmado,string region){
        string nuevo=BaseZona(leido), anterior=BaseZona(confirmado);
        if(DesglosaPisos(nuevo,region))return !PisoCatalogado(leido,region);
        if(!DesglosaPisos(anterior,region))return false;
        if(leido==null)return true;
        return !Ubicaciones.Any(f=>f[1]==nuevo);
    }
    string ConservarPiso(string leido,string confirmado,string region){
        if(PuedeSerPisoDudoso(leido,confirmado,region)){
            if(confirmado!=null&&PisoCatalogado(confirmado,region))return null;
            if(DesglosaPisos(BaseZona(leido),region))return BaseZona(leido);
        }
        if(leido==null)return null;
        string nombre=BaseZona(leido);
        bool incompleto=Regex.IsMatch(leido,@"\(\s*[fbp]+\s*\)$",RegexOptions.IgnoreCase);
        if(incompleto)leido=nombre;
        if(leido==nombre&&BaseZona(confirmado)==nombre&&confirmado!=nombre&&
            (incompleto||!catalogoPorZona.ContainsKey(region+"|"+nombre)))return null;
        return leido;
    }
    static string InferirRegion(string explicita,string ciudad,string numero,string anterior,
                               string ciudadAnterior,string numeroAnterior,bool vencida){
        if(explicita!=null)return explicita;
        if(ciudad!=null){
            string nombre=BaseZona(ciudad);
            if(nombre==BaseZona(ciudadAnterior))return anterior;
            var candidatas=Ubicaciones.Where(f=>f[1]==nombre).Select(f=>f[0]).Distinct().ToArray();
            return candidatas.Length==1?candidatas[0]:!vencida&&candidatas.Contains(anterior)?anterior:null;
        }
        if(numero!=null)return RegionDeRuta(numero,anterior);
        return anterior;
    }
    void PintarZona(string nombre,string numero,int hora,string estacion,string mensajePesca,bool pendiente){
        panel.ContextoEvs(region.Text,hora,estacion);
        string zona=numero??nombre;
        if(zona==null){
            panel.DatosZona(null,"Encuentros","",new string[0][],"Actualizando ubicación.",DateTime.UtcNow);
            return;
        }
        if(ruta.Items.Contains(zona)&&ruta.Text!=zona)ruta.SelectedItem=zona;
        string zonaCatalogo=numero==null?ResolverSubzona(region.Text,zona):zona;
        var clave=region.Text+"|"+zonaCatalogo;
        if(zonaAnterior!=clave&&zonaAnterior.Length>0){metodo="Todos";ultimaPesca=DateTime.MinValue;}
        zonaAnterior=clave;
        var cana=DetectarCana(mensajePesca);
        if(cana!=null)ultimaPesca=DateTime.UtcNow;
        string elegido=panel.SenueloActivo?"Señuelo":panel.HordasPrimero?"Hordas":cana??metodo;
        string periodo=hora==5?"Mañana":hora==6?"Día":hora==7?"Noche":"";
        string titulo=numero==null?zonaCatalogo:"Ruta "+numero;
        if(string.IsNullOrEmpty(region.Text)){
            panel.DatosZona(null,"Encuentros","",new string[0][],"Actualizando ubicación.",DateTime.UtcNow);
            return;
        }
        string[][] deZona;
        if(!catalogoPorZona.TryGetValue(clave,out deZona)){
            if(numero==null&&zona.IndexOf('(')<0&&Subzonas.Any(f=>f[0]==region.Text&&f[1]==zona)){
                panel.DatosZona(null,titulo,region.Text,new string[0][],"Esperando el piso o la sección.",DateTime.UtcNow);
                return;
            }
            if(nombre=="Caverna Agudeza"||nombre=="Zona Sobrevivir"){
                panel.DatosZona(clave,titulo,region.Text,new string[0][],"Sin encuentros registrados aquí.",DateTime.UtcNow);
                return;
            }
            if(nombre!=null&&nombre.StartsWith("Bajo el agua (",StringComparison.Ordinal)){
                panel.DatosZona(clave,titulo,region.Text,new string[0][],"Sin datos confirmados de buceo.",DateTime.UtcNow);
                return;
            }
            bool pendienteCatalogo=numero!=null||nombre!=null&&(EsSubterraneo(nombre)||
                Ubicaciones.Any(f=>f[0]==region.Text&&f[1]==nombre.Split('(')[0].Trim()));
            if(pendienteCatalogo){
                panel.DatosZona(clave,titulo,region.Text,new string[0][],"Tabla de encuentros no disponible",DateTime.UtcNow);
                return;
            }
            panel.DatosZona(clave,titulo,region.Text,new string[0][],"Sin encuentros",DateTime.UtcNow);
            return;
        }
        bool hayMetodo=deZona.Any(f=>CoincideMetodo(f,elegido));
        var etiquetas=EsPesca(elegido)&&hayMetodo
            ?new[]{"Pescando",elegido,periodo,estacion}
            :new[]{region.Text,periodo,estacion,hayMetodo?elegido:null};
        string detalle=string.Join(" · ",etiquetas.Where(v=>!string.IsNullOrEmpty(v)));
        if(pendiente)detalle="Última ubicación · "+detalle;
        if(hayMetodo&&(hora<0||estacion==null)&&elegido!="Señuelo"){
            panel.DatosZona(null,titulo,detalle,new string[0][],"Leyendo hora y estación…",DateTime.UtcNow);
            return;
        }
        if(faltan.Checked){
            using(var marcas=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ClavePerfil)){
                if(marcas!=null)deZona=deZona.Where(f=>marcas.GetValue(f[2])==null).ToArray();
            }
        }
        var filas=Filtrar(deZona,elegido,hora,estacion);
        panel.DatosZona(clave,titulo,detalle,filas,elegido=="Hordas"?"Sin hordas para este horario.":
            elegido=="Señuelo"?"No hay encuentros con señuelo.":"Sin encuentros",DateTime.UtcNow);
    }
}
