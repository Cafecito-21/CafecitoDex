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
                if(iconos.ContainsKey(pokemon.Key))continue;
                const string prefijo="sprites/monstericons/";
                var entrada=archivo.GetEntry(prefijo+pokemon.Value.ToString("000")+"-0.png")
                    ??archivo.GetEntry(prefijo+pokemon.Value+"-0.png");
                if(entrada==null||entrada.Length>65536)continue;
                try{
                    using(var flujo=entrada.Open())
                    using(var imagen=Image.FromStream(flujo,true,true)){
                        if(imagen.Width>128||imagen.Height>128)continue;
                        iconos.Add(pokemon.Key,new Bitmap(imagen));
                    }
                }catch(ArgumentException){}catch(InvalidDataException){}
            }
        }
    }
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
        foreach(var imagen in iconosEvento.Values)imagen.Dispose();
        iconosEvento.Clear();
        foreach(var imagen in iconos.Values)imagen.Dispose();
        iconos.Clear();
        if(atlas!=null)atlas.Dispose();
    }
}
