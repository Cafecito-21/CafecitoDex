using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;

internal sealed class IconosPokemon : IDisposable {
    readonly Dictionary<string,int> numeros=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Bitmap> iconos=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly Bitmap atlas;
    readonly Dictionary<string,Bitmap[]> animacion=new Dictionary<string,Bitmap[]>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Bitmap> iconosEvento=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
    const int Ancho=40, Alto=30, Columnas=12;

    internal IconosPokemon(bool usarMods=true){
        string baseAplicacion=AppDomain.CurrentDomain.BaseDirectory;
        string catalogo=Path.Combine(baseAplicacion,"iconos.tsv");
        if(File.Exists(catalogo)){
            foreach(string linea in File.ReadLines(catalogo)){
                var campos=linea.Split('\t');
                int id;
                if(campos.Length==2&&int.TryParse(campos[1],out id)&&id>0)numeros[Clave(campos[0])]=id;
            }
        }
        string sprites=Path.Combine(baseAplicacion,"sprites-pokemon.png");
        if(File.Exists(sprites)){
            try{atlas=new Bitmap(sprites);}
            catch(IOException){}
            catch(ArgumentException){}
            catch(System.Runtime.InteropServices.ExternalException){}
        }
        if(!usarMods)return;
        var carpeta=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PokeMMO","data","mods");
        foreach(var archivo in new[]{"Pokemon Icon Expansion.mod","[PokeIcons] Shuffle Style 1.0.zip"}){
            string ruta=Path.Combine(carpeta,archivo);
            if(!File.Exists(ruta))continue;
            try{Cargar(ruta);}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            catch(InvalidDataException){}
        }
    }
    static string Clave(string nombre){return nombre.Replace('’','\'');}
    void Cargar(string ruta){
        using(var archivo=ZipFile.OpenRead(ruta)){
            foreach(var pokemon in numeros){
                if(animacion.ContainsKey(pokemon.Key))continue;
                var cuadros=new List<Bitmap>();
                foreach(string carpeta in new[]{"sprites/monstericons/"})
                foreach(string id in new[]{pokemon.Value.ToString("000"),pokemon.Value.ToString()})
                foreach(string sufijo in new[]{"","-m","-f"}){
                    if(cuadros.Count>0)continue;
                    for(int frame=0;frame<4;frame++){
                        var imagen=LeerCuadro(archivo.GetEntry(carpeta+id+"-"+frame+sufijo+".png"));
                        if(imagen==null)break;
                        cuadros.Add(imagen);
                    }
                }
                if(cuadros.Count==0)continue;
                if(!iconos.ContainsKey(pokemon.Key))iconos.Add(pokemon.Key,new Bitmap(cuadros[0]));
                if(cuadros.Count>1&&cuadros.TrueForAll(x=>x.Size==cuadros[0].Size)){
                    var rect=Rectangle.Empty;
                    foreach(var cuadro in cuadros){
                        var limite=LimiteAlpha(cuadro);
                        if(!limite.IsEmpty)rect=rect.IsEmpty?limite:Rectangle.Union(rect,limite);
                    }
                    if(!rect.IsEmpty){
                        var recortados=new Bitmap[cuadros.Count];
                        for(int i=0;i<cuadros.Count;i++)recortados[i]=cuadros[i].Clone(rect,PixelFormat.Format32bppArgb);
                        animacion[pokemon.Key]=recortados;
                    }
                }
                foreach(var cuadro in cuadros)cuadro.Dispose();
            }
        }
    }
    static Bitmap LeerCuadro(ZipArchiveEntry entrada){
        if(entrada==null||entrada.Length<=0||entrada.Length>65536)return null;
        try{
            using(var flujo=entrada.Open())
            using(var imagen=Image.FromStream(flujo,true,true)){
                if(imagen.Width>128||imagen.Height>128)return null;
                return new Bitmap(imagen);
            }
        }catch(ArgumentException){return null;}catch(InvalidDataException){return null;}
    }
    static Rectangle LimiteAlpha(Bitmap fuente){
        int x0=fuente.Width,y0=fuente.Height,x1=-1,y1=-1;
        for(int y=0;y<fuente.Height;y++)for(int x=0;x<fuente.Width;x++)
            if(fuente.GetPixel(x,y).A>=32){x0=Math.Min(x,x0);y0=Math.Min(y,y0);x1=Math.Max(x,x1);y1=Math.Max(y,y1);}
        return x0>x1||y0>y1?Rectangle.Empty:Rectangle.FromLTRB(x0,y0,x1+1,y1+1);
    }
    internal Image CuadroRuta(string nombre,int cuadro,out bool tieneCuadros){
        Bitmap[] lista;
        tieneCuadros=animacion.TryGetValue(Clave(nombre),out lista);
        if(!tieneCuadros)return BuscarEvento(nombre);
        int total=(lista.Length-1)*2;
        int paso=cuadro%total;
        return lista[paso<lista.Length?paso:total-paso];
    }
    internal int CantidadAnimados {get{return animacion.Count;}}
    internal Image Buscar(string nombre){
        string clave=Clave(nombre);
        Bitmap icono;
        if(iconos.TryGetValue(clave,out icono))return icono;
        int id;
        if(atlas==null||!numeros.TryGetValue(clave,out id))return null;
        var recorte=new Rectangle(Ancho*(id%Columnas),Alto*(id/Columnas),Ancho,Alto);
        if(recorte.Right>atlas.Width||recorte.Bottom>atlas.Height)return null;
        icono=atlas.Clone(recorte,PixelFormat.Format32bppArgb);
        iconos.Add(clave,icono);
        return icono;
    }
    internal Image BuscarEvento(string nombre){
        Bitmap limpio;
        if(iconosEvento.TryGetValue(nombre,out limpio))return limpio;
        var fuente=Buscar(nombre) as Bitmap;
        if(fuente==null)return null;
        int x0=fuente.Width,y0=fuente.Height,x1=0,y1=0;
        for(int y=0;y<fuente.Height;y++)for(int x=0;x<fuente.Width;x++)
            if(fuente.GetPixel(x,y).A>=32){x0=Math.Min(x,x0);y0=Math.Min(y,y0);x1=Math.Max(x,x1);y1=Math.Max(y,y1);}
        if(x0>x1||y0>y1)return null;
        limpio=fuente.Clone(Rectangle.FromLTRB(x0,y0,x1+1,y1+1),PixelFormat.Format32bppArgb);
        iconosEvento[nombre]=limpio;
        return limpio;
    }
    public void Dispose(){
        foreach(var lista in animacion.Values)foreach(var cuadro in lista)cuadro.Dispose();
        animacion.Clear();
        foreach(var imagen in iconosEvento.Values)imagen.Dispose();
        iconosEvento.Clear();
        foreach(var imagen in iconos.Values)imagen.Dispose();
        iconos.Clear();
        if(atlas!=null)atlas.Dispose();
    }
}
