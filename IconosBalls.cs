using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading.Tasks;

internal sealed class IconosBalls : IDisposable {
    static readonly Dictionary<string,int> Ids=new Dictionary<string,int> {
        {"Ultra Ball",2},{"Super Ball",3},{"Poké Ball",4},{"Safari Ball",5},
        {"Malla Ball",6},{"Buceo Ball",7},{"Nido Ball",8},{"Acopio Ball",9},{"Turno Ball",10},
        {"Lujo Ball",11},{"Honor Ball",12},{"Ocaso Ball",13},{"Sana Ball",14},{"Veloz Ball",15},
        {"Gloria Ball",16},{"Rapid Ball",492},{"Nivel Ball",493},{"Cebo Ball",494},{"Peso Ball",495},
        {"Amor Ball",496},{"Amiga Ball",497},{"Luna Ball",498},{"Ensueño Ball",576}
    };
    static readonly Dictionary<string,int> Objetos=new Dictionary<string,int>{{"Señuelo Experto",1043},{"Baya Zanama",5154}};
    readonly Dictionary<string,Bitmap> sprites=new Dictionary<string,Bitmap>();
    bool cerrado;
    readonly HashSet<WebClient> descargasActivas=new HashSet<WebClient>();
    int revisionDescargas;
    internal void CancelarDescargas(){
        revisionDescargas++;
        foreach(var cliente in new List<WebClient>(descargasActivas))cliente.CancelAsync();
    }
    internal async Task CargarObjetos(bool web){
        int revision=revisionDescargas;
        string programas=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string carpeta=Path.Combine(programas,"PokeMMO","data","mods");
        string mod=Path.Combine(carpeta,"WhiteOutline 1.6.0.mod");
        var pendientes=new List<KeyValuePair<string,int>>();
        foreach(var objeto in Objetos)
            if(!sprites.ContainsKey(objeto.Key))pendientes.Add(objeto);
        if(File.Exists(mod)){
            try{
                using(var zip=ZipFile.OpenRead(mod))
                    foreach(var objeto in Objetos){
                        if(sprites.ContainsKey(objeto.Key))continue;
                        var entrada=zip.GetEntry("sprites/itemicons/"+objeto.Value+".png");
                        if(entrada==null||entrada.Length>65536)continue;
                        using(var flujo=entrada.Open())GuardarImagen(objeto.Key,flujo);
                    }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        if(!web)return;
        foreach(var objeto in pendientes){
            if(sprites.ContainsKey(objeto.Key))continue;
            try{
                using(var cliente=new WebClient()){
                    if(cerrado||revision!=revisionDescargas)return;
                    descargasActivas.Add(cliente);
                    try{
                    var descarga=cliente.DownloadDataTaskAsync(new Uri("https://mmobreeder.com/icons/items/gtl-"+objeto.Value+".png"));
                    if(await Task.WhenAny(descarga,Task.Delay(5000))!=descarga){cliente.CancelAsync();continue;}
                    var bytes=await descarga;
                    if(cerrado||revision!=revisionDescargas)return;
                    if(bytes.Length<=65536)
                        using(var flujo=new MemoryStream(bytes))GuardarImagen(objeto.Key,flujo);
                    }finally{descargasActivas.Remove(cliente);}
                }
            }catch(WebException){}catch(ArgumentException){}catch(InvalidOperationException){}
        }
    }
    void GuardarImagen(string nombre,Stream datos){
        using(var imagen=Image.FromStream(datos)){
            if(imagen.Width>256||imagen.Height>256)return;
            Bitmap anterior;
            if(sprites.TryGetValue(nombre,out anterior))anterior.Dispose();
            sprites[nombre]=new Bitmap(imagen);
        }
    }
    internal int CargarRom(string ruta){
        var originales=SpritesRom.Leer(ruta);
        int cantidad=originales.Count;
        foreach(var item in Ids){
            Bitmap imagen;
            if(!originales.TryGetValue(item.Value,out imagen))continue;
            Bitmap anterior;
            if(sprites.TryGetValue(item.Key,out anterior))anterior.Dispose();
            sprites[item.Key]=imagen;
            originales.Remove(item.Value);
        }
        foreach(var sobrante in originales.Values)sobrante.Dispose();
        return cantidad;
    }
    internal int BuscarRomLocal(string preferida){
        if(!string.IsNullOrWhiteSpace(preferida)&&Path.GetExtension(preferida).Equals(".nds",StringComparison.OrdinalIgnoreCase)&&File.Exists(preferida)){
            int recuperados=CargarRom(preferida);
            if(recuperados==Ids.Count)return recuperados;
        }
        string programas=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string usuario=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach(string carpeta in new[]{Path.Combine(programas,"PokeMMO","roms"),Path.Combine(usuario,"Downloads","ROMS POKEMMO")}){
            if(!Directory.Exists(carpeta))continue;
            try{
                foreach(var archivo in Directory.EnumerateFiles(carpeta,"*.nds"))
                    {
                    int recuperados=CargarRom(archivo);
                    if(recuperados==Ids.Count)return recuperados;
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return ProbarSpritesOriginales();
    }

    internal int ProbarSpritesOriginales(){
        return Ids.Values.Count==23?System.Linq.Enumerable.Count(Ids.Keys,nombre=>{
            var imagen=Buscar(nombre) as Bitmap;
            return imagen!=null&&imagen.Width==32&&imagen.Height==32;
        }):0;
    }
    internal int Cargar(string raiz){
        var encontrados=new Dictionary<string,Bitmap>();
        foreach(var entrada in System.Linq.Enumerable.Concat(Ids,Objetos)){
            string archivo=entrada.Value+".png";
            foreach(string carpeta in new[]{"sprites\\itemicons","itemicons",""}){
                string ruta=Path.Combine(raiz,carpeta,archivo);
                if(!File.Exists(ruta))continue;
                try{
                    using(var imagen=Image.FromFile(ruta)){
                        if(imagen.Width>256||imagen.Height>256)continue;
                        encontrados.Add(entrada.Key,new Bitmap(imagen));
                    }
                    break;
                }catch(ArgumentException){}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        if(encontrados.Count==0)return 0;
        foreach(var par in encontrados){
            Bitmap anterior;
            if(sprites.TryGetValue(par.Key,out anterior))anterior.Dispose();
            sprites[par.Key]=par.Value;
        }
        return encontrados.Count;
    }
    internal Image Buscar(string nombre){Bitmap imagen;return sprites.TryGetValue(nombre,out imagen)?imagen:null;}
    public void Dispose(){cerrado=true;foreach(var cliente in new List<WebClient>(descargasActivas))cliente.CancelAsync();foreach(var imagen in sprites.Values)imagen.Dispose();sprites.Clear();}
}
