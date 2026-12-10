using System.Linq;
using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

internal sealed partial class Dex {
    bool safariCombate;
    string regionSafari="", zonaSafari="", accionSafari="Roca";
    DateTime proximoSafari;

    void ReiniciarSafari(){
        safariCombate=false;regionSafari=zonaSafari="";accionSafari="Roca";proximoSafari=DateTime.MinValue;
    }
    static bool InteriorSafari(string ciudad){
        if(ciudad==null)return false;
        return Regex.IsMatch(NormalizarZona(ciudad),@"^(?:zona safari|safari zone|gran pantano|great marsh)(?:$| (?:zona|area|central|north|south|east|west|norte|sur|este|oeste|[1-6])\b)");
    }
    static bool MenuSafari(string menu,out string accion){
        string limpio=Normalizar(menu??"");
        accion=Regex.IsMatch(limpio,@"\b(?:barro|mud)\b")?"Barro":"Roca";
        return Regex.IsMatch(limpio,@"\b(?:ball|bola)\b")&&Regex.IsMatch(limpio,@"\b(?:cebo|bait)\b")&&
            Regex.IsMatch(limpio,@"\b(?:roca|rock|barro|mud)\b");
    }
    async Task LeerSafari(Rectangle juego,int version){
        string zona=lecturaZona.Pendiente(DateTime.UtcNow)?null:lecturaZona.Ciudad;
        string regionVista=region.Text;
        var area=AreaRelativa(juego,.15,.624,.30,.119);
        string menu=await LeerArea(area,juego,2);
        if(!SigueEnJuego(juego,version))return;
        string accion;
        bool botones=MenuSafari(menu,out accion);
        // The latest zone is only a hint; prefer the current header/steps for a new fight.
        if(botones||InteriorSafari(zona)||!lecturaZona.TieneZona||rivalActivo==null){
            var hud=AreaRelativa(juego,0,0,.265,.119);
            string texto=await LeerArea(hud,juego,2);
            if(!SigueEnJuego(juego,version))return;
            var actual=NombreZona(texto);
            if(actual!=null)zona=actual;
            bool pasos=Regex.IsMatch(Normalizar(texto),@"\b(?:paso\s*\(?s?\)?\s+de\s+safari|safari\s+steps?)\b");
            if(InteriorSafari(actual)||(pasos&&InteriorSafari(zona))||botones){
                if(InteriorSafari(zona)){
                    var normal=NormalizarZona(zona);
                    if(normal.StartsWith("gran pantano")||normal.StartsWith("great marsh"))regionVista="Sinnoh";
                    else if(Regex.IsMatch(normal,@"\b(?:zona|area) (?:central|este|oeste|east|west)\b"))regionVista="Kanto";
                }
                // Do not use previously read region alone to infer Kanto from an unnamed Safari map.
                if(regionVista!="Kanto"&&regionVista!="Johto"&&regionVista!="Hoenn"&&regionVista!="Sinnoh")regionVista="";
                if(regionVista=="Sinnoh"&&!botones)accion="Barro / Roca";
                safariCombate=true;regionSafari=regionVista;zonaSafari=zona??"";accionSafari=accion;
            }
        }
    }
    async Task<string> LeerNombreSafari(Rectangle juego){
        var r=AreaRelativa(juego,.169,.138,.141,.025);
        if(panel.Visible&&panel.Bounds.IntersectsWith(r))return null;
        using(var imagen=CapturarArea(r)){
            string nombre=RivalVisible(await Lectura.Texto(imagen,3),true);
            if(nombre!=null)return nombre;
            string claro=await Lectura.TextoClaro(imagen,184);
            return RivalVisible(claro,true)??ResolverNombreSafari(claro);
        }
    }
    string ResolverNombreSafari(string texto){
        if(regionSafari==""||!InteriorSafari(zonaSafari))return null;
        var m=Regex.Match(Normalizar(UnirNivelOcr(texto)),@"^\s*(.+?)\s*(?:n\s*v|niv|l\s*v|nivel)[\s\p{P}\p{S}]{0,8}(\d{1,3})\b");
        int nivel;
        if(!m.Success||!int.TryParse(m.Groups[2].Value,out nivel))return null;
        string leido=Regex.Replace(m.Groups[1].Value,@"[^a-z]","");
        if(leido.Length<7)return null;
        string zona=ResolverSubzona(regionSafari,zonaSafari);
        var filas=catalogoPorZona.FirstOrDefault(k=>string.Equals(k.Key,regionSafari+"|"+zona,StringComparison.OrdinalIgnoreCase)).Value;
        if(filas==null)return null;
        var nombres=filas.Where(f=>{
            var nums=Regex.Matches(f[4],@"\d+").Cast<Match>().Select(x=>int.Parse(x.Value)).ToArray();
            return nums.Length>0&&nivel>=nums.Min()&&nivel<=nums.Max();
        }).Select(f=>f[2]).Distinct().Where(n=>{
            string clave=Regex.Replace(Normalizar(n),@"[^a-z]","");
            return clave.Length==leido.Length&&clave.StartsWith(leido.Substring(0,3),StringComparison.Ordinal)&&
                clave.Where((c,i)=>c!=leido[i]).Count()<=2;
        }).Take(2).ToArray();
        return nombres.Length==1?nombres[0]:null;
    }
    void MostrarSafari(){
        panel.MomentoSafari();
    }
}